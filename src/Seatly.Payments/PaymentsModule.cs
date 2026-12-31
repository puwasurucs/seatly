using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Seatly.Payments.Data;

namespace Seatly.Payments;

public static class PaymentsModule
{
    public static IServiceCollection AddPaymentsModule(this IServiceCollection services)
    {
        return services.AddDbContext<PaymentsDbContext>((provider, options) => options
            .UseNpgsql(
                provider.GetRequiredService<NpgsqlConnection>(),
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", PaymentsDbContext.Schema))
            .UseSnakeCaseNamingConvention());
    }

    public static Task MigratePaymentsAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        return services.GetRequiredService<PaymentsDbContext>().Database.MigrateAsync(cancellationToken);
    }
}