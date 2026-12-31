using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Seatly.Bookings.Data;

namespace Seatly.Bookings;

public static class BookingsModule
{
    public static IServiceCollection AddBookingsModule(this IServiceCollection services)
    {
        return services.AddDbContext<BookingsDbContext>((provider, options) => options
            .UseNpgsql(
                provider.GetRequiredService<NpgsqlConnection>(),
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", BookingsDbContext.Schema))
            .UseSnakeCaseNamingConvention());
    }

    public static Task MigrateBookingsAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        return services.GetRequiredService<BookingsDbContext>().Database.MigrateAsync(cancellationToken);
    }
}