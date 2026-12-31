using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Seatly.Events.Data;

namespace Seatly.Events;

public static class EventsModule
{
    public static IServiceCollection AddEventsModule(this IServiceCollection services)
    {
        return services.AddDbContext<EventsDbContext>((provider, options) => options
            .UseNpgsql(
                provider.GetRequiredService<NpgsqlConnection>(),
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", EventsDbContext.Schema))
            .UseSnakeCaseNamingConvention());
    }

    public static Task MigrateEventsAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        return services.GetRequiredService<EventsDbContext>().Database.MigrateAsync(cancellationToken);
    }
}