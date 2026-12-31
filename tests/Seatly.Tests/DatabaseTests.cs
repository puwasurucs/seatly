using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Seatly.Bookings.Data;
using Seatly.Seating.Data;

namespace Seatly.Tests;

[Collection(SeatlyAppCollection.Name)]
public class DatabaseTests(SeatlyApp app)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MigratingTwiceIsHarmless()
    {
        await app.RunMigrateCommandAsync();
    }

    [Theory]
    [MemberData(nameof(Modules.Names), MemberType = typeof(Modules))]
    public async Task EachModuleIsMigratedInItsOwnSchema(string module)
    {
        using IServiceScope scope = app.Services.CreateScope();
        DbContext context = Modules.GetDbContext(module, scope.ServiceProvider);

        Assert.NotEmpty(await context.Database.GetAppliedMigrationsAsync(Cancellation));
        Assert.Empty(await context.Database.GetPendingMigrationsAsync(Cancellation));

        await using NpgsqlDataSource dataSource = NpgsqlDataSource.Create(app.ConnectionString);
        await using NpgsqlCommand command = dataSource.CreateCommand(
            "SELECT count(*) FROM information_schema.tables WHERE table_schema = $1 AND table_name = '__ef_migrations_history'");
        command.Parameters.Add(new() { Value = module.ToLowerInvariant() });
        Assert.Equal(1L, await command.ExecuteScalarAsync(Cancellation));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ModulesShareOneTransaction(bool commit)
    {
        int id = commit ? 1 : 2;
        await using NpgsqlDataSource otherConnections = NpgsqlDataSource.Create(app.ConnectionString);
        await using (NpgsqlCommand create = otherConnections.CreateCommand(
            """
            CREATE TABLE IF NOT EXISTS seating.shared_transaction (id int);
            CREATE TABLE IF NOT EXISTS bookings.shared_transaction (id int);
            """))
        {
            await create.ExecuteNonQueryAsync(Cancellation);
        }

        async Task<long> CountRowsAsync()
        {
            await using NpgsqlCommand count = otherConnections.CreateCommand(
                """
                SELECT (SELECT count(*) FROM seating.shared_transaction WHERE id = $1)
                     + (SELECT count(*) FROM bookings.shared_transaction WHERE id = $1)
                """);
            count.Parameters.Add(new() { Value = id });
            return (long)(await count.ExecuteScalarAsync(Cancellation))!;
        }

        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        BookingsDbContext bookings = scope.ServiceProvider.GetRequiredService<BookingsDbContext>();
        SeatingDbContext seating = scope.ServiceProvider.GetRequiredService<SeatingDbContext>();

        await using (IDbContextTransaction transaction = await bookings.Database.BeginTransactionAsync(Cancellation))
        {
            await seating.Database.UseTransactionAsync(transaction.GetDbTransaction(), Cancellation);
            await bookings.Database.ExecuteSqlAsync(
                $"INSERT INTO bookings.shared_transaction VALUES ({id})", Cancellation);
            await seating.Database.ExecuteSqlAsync(
                $"INSERT INTO seating.shared_transaction VALUES ({id})", Cancellation);

            Assert.Equal(0, await CountRowsAsync());

            if (commit)
            {
                await transaction.CommitAsync(Cancellation);
            }
        }

        Assert.Equal(commit ? 2 : 0, await CountRowsAsync());
    }
}