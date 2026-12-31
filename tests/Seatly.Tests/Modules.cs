using System.Reflection;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Seatly.Tests;

/// <summary>The modules and the only dependencies that ADR 6 allows between them.</summary>
public static class Modules
{
    public static readonly IReadOnlyDictionary<string, string[]> AllowedDependencies = new Dictionary<string, string[]>
    {
        ["Events"] = ["Seating"],
        ["Seating"] = [],
        ["Bookings"] = ["Seating", "Payments"],
        ["Payments"] = [],
    };

    public static TheoryData<string> Names => [.. AllowedDependencies.Keys];

    public static Assembly GetAssembly(string module)
    {
        return Assembly.Load($"Seatly.{module}");
    }

    public static IEnumerable<string> GetSeatlyReferences(Assembly assembly)
    {
        return assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name.StartsWith("Seatly.", StringComparison.Ordinal))
            .Select(name => name["Seatly.".Length..]);
    }

    public static DbContext GetDbContext(string module, IServiceProvider services)
    {
        Type type = Assert.Single(GetAssembly(module).GetTypes(), type => type.IsSubclassOf(typeof(DbContext)));

        return (DbContext)services.GetRequiredService(type);
    }
}