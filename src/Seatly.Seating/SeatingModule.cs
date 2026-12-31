using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Seatly.Seating.Data;

namespace Seatly.Seating;

public static class SeatingModule
{
    public static IServiceCollection AddSeatingModule(this IServiceCollection services)
    {
        services.AddOptions<HoldOptions>()
            .Validate(options => options.Duration > TimeSpan.Zero, "Holds:Duration must be longer than zero.")
            .ValidateOnStart();

        services.AddScoped<SeatHolds>();

        return services.AddDbContext<SeatingDbContext>((provider, options) => options
            .UseNpgsql(
                provider.GetRequiredService<NpgsqlConnection>(),
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", SeatingDbContext.Schema))
            .UseSnakeCaseNamingConvention());
    }

    public static Task MigrateSeatingAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        return services.GetRequiredService<SeatingDbContext>().Database.MigrateAsync(cancellationToken);
    }
}