using System.Reflection;

namespace Seatly.Web;

internal sealed record AppVersion(string Version, string? Commit)
{
    public static AppVersion Current { get; } = Read();

    private static AppVersion Read()
    {
        // The build writes "<version from the Git tag>+<commit>".
        string[] parts = typeof(AppVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion
            .Split('+', 2);

        return new AppVersion(parts[0], parts.ElementAtOrDefault(1));
    }
}