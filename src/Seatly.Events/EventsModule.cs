using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Seatly.Events.Data;

namespace Seatly.Events;

public static class EventsModule
{
    /// <summary>The policy for every organizer page. Pages name what they need, and only this module knows the roles.</summary>
    public const string CanManageEvents = "can-manage-events";

    public static IServiceCollection AddEventsModule(this IServiceCollection services)
    {
        services.AddDbContext<EventsDbContext>((provider, options) => options
            .UseNpgsql(
                provider.GetRequiredService<NpgsqlConnection>(),
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", EventsDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        // Created by hand, because the container only finds public constructors and these take internal types.
        services.AddScoped(provider => new EventPublisher(provider.GetRequiredService<EventsDbContext>()));
        services.AddScoped(provider => new PublishedEvents(
            provider.GetRequiredService<EventsDbContext>(),
            provider.GetRequiredService<IAuthorizationService>()));
        services.AddScoped(provider => new EventEditor(
            provider.GetRequiredService<EventsDbContext>(),
            provider.GetRequiredService<PublishedEvents>()));
        services.AddScoped(provider => new UserAccounts(
            provider.GetRequiredService<EventsDbContext>(),
            provider.GetRequiredService<UserManager<UserRecord>>(),
            provider.GetRequiredService<SignInManager<UserRecord>>()));

        AddIdentity(services);

        services.AddSingleton<IAuthorizationHandler, EventOwnerHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(CanManageEvents, policy => policy.RequireRole(nameof(UserRole.Organizer), nameof(UserRole.Admin)));

        return services;
    }

    public static Task MigrateEventsAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        return services.GetRequiredService<EventsDbContext>().Database.MigrateAsync(cancellationToken);
    }

    private static void AddIdentity(IServiceCollection services)
    {
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddApplicationCookie();

        services
            .AddIdentityCore<UserRecord>(options =>
            {
                options.User.RequireUniqueEmail = true;

                // Length protects better than required kinds of characters.
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<EventsDbContext>()
            .AddSignInManager();

        // OWASP's advice for PBKDF2 with SHA-512. Identity's default is 100,000.
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 220_000);

        // Reads the user and roles on every request, so that a new password or a removed role applies at once.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
    }
}