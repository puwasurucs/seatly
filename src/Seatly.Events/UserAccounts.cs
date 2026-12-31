using System.Security.Claims;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Storage;

using Seatly.Events.Data;

namespace Seatly.Events;

/// <summary>The accounts of organizers and admins. Buyers have none.</summary>
public sealed class UserAccounts
{
    public const int MaxPasswordLength = 128;

    private readonly EventsDbContext _context;
    private readonly UserManager<UserRecord> _users;
    private readonly SignInManager<UserRecord> _signIn;

    internal UserAccounts(EventsDbContext context, UserManager<UserRecord> users, SignInManager<UserRecord> signIn)
    {
        _context = context;
        _users = users;
        _signIn = signIn;
    }

    public static Guid GetId(ClaimsPrincipal user)
    {
        return Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    }

    /// <summary>
    /// Creates the account, or replaces the password and role of an existing one. That also ends its sessions and any
    /// lockout.
    /// </summary>
    /// <returns>The reasons why it was refused. Empty when the account is saved.</returns>
    public async Task<IReadOnlyList<string>> SetAsync(
        string email, string password, UserRole role, CancellationToken cancellationToken = default)
    {
        if (password.Length > MaxPasswordLength)
        {
            return [$"Passwords must be at most {MaxPasswordLength} characters."];
        }

        // Identity saves after every call, and half of a change must not remain.
        await using IDbContextTransaction transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        IdentityResult result = await _users.FindByEmailAsync(email) is { } user
            ? await ReplaceAsync(user, password, role)
            : await CreateAsync(email, password, role);
        if (!result.Succeeded)
        {
            return [.. result.Errors.Select(error => error.Description)];
        }

        await transaction.CommitAsync(cancellationToken);

        return [];
    }

    /// <summary>
    /// Signs in for this browser. The answer is the same for an unknown email, a wrong password and a locked account,
    /// so that nobody can find out who has an account.
    /// </summary>
    public async Task<bool> SignInAsync(string email, string password)
    {
        UserRecord? user = await _users.FindByEmailAsync(email);
        if (user is null || await _users.IsLockedOutAsync(user))
        {
            // Identity skips the slow hashing here, and the faster answer would tell the cases apart.
            _users.PasswordHasher.HashPassword(new UserRecord(), password);
            return false;
        }

        SignInResult result =
            await _signIn.PasswordSignInAsync(user, password, isPersistent: false, lockoutOnFailure: true);

        return result.Succeeded;
    }

    public Task SignOutAsync()
    {
        return _signIn.SignOutAsync();
    }

    private async Task<IdentityResult> CreateAsync(string email, string password, UserRole role)
    {
        UserRecord user = new() { UserName = email, Email = email };
        IdentityResult created = await _users.CreateAsync(user, password);

        return created.Succeeded ? await _users.AddToRoleAsync(user, role.ToString()) : created;
    }

    private async Task<IdentityResult> ReplaceAsync(UserRecord user, string password, UserRole role)
    {
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;

        // Both calls also replace the security stamp, which ends the sessions.
        IdentityResult removed = await _users.RemovePasswordAsync(user);
        IdentityResult added = removed.Succeeded ? await _users.AddPasswordAsync(user, password) : removed;
        if (!added.Succeeded)
        {
            return added;
        }

        IdentityResult cleared = await _users.RemoveFromRolesAsync(user, await _users.GetRolesAsync(user));

        return cleared.Succeeded ? await _users.AddToRoleAsync(user, role.ToString()) : cleared;
    }
}