using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

using Testcontainers.PostgreSql;

namespace Seatly.Tests;

/// <summary>Tests that share one app and one database. Module rule tests stay outside, so they need no Docker.</summary>
[CollectionDefinition(Name)]
public class SeatlyAppCollection : ICollectionFixture<SeatlyApp>
{
    public const string Name = "Seatly app";
}

/// <summary>The real app, running against its own temporary PostgreSQL container.</summary>
public sealed class SeatlyApp : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    // PostgreSQL accepts 100 connections by default, and some tests run two copies of the app.
    public string ConnectionString => $"{_postgres.GetConnectionString()};Maximum Pool Size=20";

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        await RunMigrateCommandAsync();
    }

    /// <summary>Runs the app's entry point, as "dotnet run -- migrate" does.</summary>
    public Task RunMigrateCommandAsync()
    {
        string[] args = ["migrate", $"--ConnectionStrings:Seatly={ConnectionString}"];

        return Task.Run(() => typeof(Program).Assembly.EntryPoint!.Invoke(null, [args]));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Seatly", ConnectionString);
    }
}