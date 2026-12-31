using System.Reflection;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Seatly.Bookings;
using Seatly.Events;
using Seatly.Payments;
using Seatly.Seating;

namespace Seatly.Tests;

/// <summary>
/// The module rules from ADR 6. They cannot see handwritten SQL that touches another module's schema.
/// </summary>
public sealed class ModuleRuleTests : IDisposable
{
    private readonly ServiceProvider _services = new ServiceCollection()
        .AddScoped(_ => new NpgsqlConnection())
        .AddEventsModule()
        .AddSeatingModule()
        .AddBookingsModule()
        .AddPaymentsModule()
        .BuildServiceProvider();

    public void Dispose()
    {
        _services.Dispose();
    }

    [Fact]
    public void EveryModuleIsCovered()
    {
        Assert.Equal(
            Modules.AllowedDependencies.Keys.Order(),
            Modules.GetSeatlyReferences(typeof(Program).Assembly).Order());
    }

    [Theory]
    [MemberData(nameof(Modules.Names), MemberType = typeof(Modules))]
    public void ModuleUsesOnlyAllowedModules(string module)
    {
        IEnumerable<string> forbidden = Modules.GetSeatlyReferences(Modules.GetAssembly(module))
            .Except(Modules.AllowedDependencies[module]);

        Assert.Empty(forbidden);
    }

    [Theory]
    [MemberData(nameof(Modules.Names), MemberType = typeof(Modules))]
    public void ModuleHidesItsInternals(string module)
    {
        // Migrations are generated as public classes, but they only change the module's own schema.
        IEnumerable<string?> exposed = Modules.GetAssembly(module).GetExportedTypes()
            .Where(type => !type.IsSubclassOf(typeof(Migration)))
            .Where(type => type.Namespace != $"Seatly.{module}" || type.IsSubclassOf(typeof(DbContext)))
            .Select(type => type.FullName);

        Assert.Empty(exposed);
    }

    [Theory]
    [MemberData(nameof(Modules.Names), MemberType = typeof(Modules))]
    public void ModuleMapsOnlyItsOwnSchema(string module)
    {
        using IServiceScope scope = _services.CreateScope();
        IModel model = Modules.GetDbContext(module, scope.ServiceProvider).Model;
        string schema = module.ToLowerInvariant();

        IEnumerable<string> foreign = model.GetEntityTypes()
            .Where(entity => (entity.GetSchema() ?? entity.GetViewSchema()) != schema)
            .Select(entity => entity.DisplayName());

        Assert.Equal(schema, model.GetDefaultSchema());
        Assert.Empty(foreign);
    }

    [Theory]
    [MemberData(nameof(Modules.Names), MemberType = typeof(Modules))]
    public void ModuleHasAMigrationForEveryModelChange(string module)
    {
        using IServiceScope scope = _services.CreateScope();

        Assert.False(Modules.GetDbContext(module, scope.ServiceProvider).Database.HasPendingModelChanges());
    }
}