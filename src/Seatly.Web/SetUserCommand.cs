using System.Text;

using Seatly.Events;

namespace Seatly.Web;

/// <summary>Creates an account or replaces its password and role. There is no public sign-up.</summary>
internal static class SetUserCommand
{
    public const string Name = "set-user";

    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(string[] args, UserAccounts accounts)
    {
        if (args is not [Name, var email, "--role", var roleName, ..]
            || !Enum.TryParse(roleName, ignoreCase: true, out UserRole role)
            || !Enum.IsDefined(role))
        {
            Console.Error.WriteLine($"Usage: {Name} <email> --role organizer|admin");
            return 1;
        }

        // Never an argument, because those end up in the shell history and the process list.
        string password = ReadPassword("Password: ");
        if (!Console.IsInputRedirected && ReadPassword("Repeat the password: ") != password)
        {
            Console.Error.WriteLine("The passwords are different. Nothing was changed.");
            return 1;
        }

        IReadOnlyList<string> problems = await accounts.SetAsync(email, password, role);
        foreach (string problem in problems)
        {
            Console.Error.WriteLine(problem);
        }

        if (problems.Count > 0)
        {
            return 1;
        }

        Console.WriteLine($"{email} can now sign in as {role}.");
        return 0;
    }

    private static string ReadPassword(string prompt)
    {
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? "";
        }

        Console.Write(prompt);
        StringBuilder password = new();
        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } key)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                password.Length = Math.Max(0, password.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                password.Append(key.KeyChar);
            }
        }

        Console.WriteLine();
        return password.ToString();
    }
}