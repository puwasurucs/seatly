using Npgsql;

using Seatly.Bookings;
using Seatly.Events;
using Seatly.Payments;
using Seatly.Seating;
using Seatly.Web;
using Seatly.Web.Components;

var builder = WebApplication.CreateBuilder(args);

string connectionString = builder.Configuration.GetConnectionString("Seatly")
    ?? throw new InvalidOperationException("The connection string 'Seatly' is not configured.");

builder.Services.AddSingleton(provider => new NpgsqlDataSourceBuilder(connectionString)
    .UseLoggerFactory(provider.GetRequiredService<ILoggerFactory>())
    .Build());

// All modules in a request share this connection, so that they can take part in one transaction (ADR 6).
builder.Services.AddScoped(provider => provider.GetRequiredService<NpgsqlDataSource>().CreateConnection());

builder.Services
    .AddEventsModule()
    .AddSeatingModule()
    .AddBookingsModule()
    .AddPaymentsModule();

builder.Services.Configure<HoldOptions>(builder.Configuration.GetSection("Holds"));

builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("postgresql", timeout: TimeSpan.FromSeconds(5));

builder.Services.AddRazorComponents();

var app = builder.Build();

if (args.Contains("migrate"))
{
    await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.MigrateEventsAsync();
    await scope.ServiceProvider.MigrateSeatingAsync();
    await scope.ServiceProvider.MigrateBookingsAsync();
    await scope.ServiceProvider.MigratePaymentsAsync();
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.MapStaticAssets();
app.MapHealthChecks("/health");
app.MapGet("/version", () => AppVersion.Current);
app.MapHoldEndpoints();
app.MapRazorComponents<App>();

app.Logger.LogInformation("Seatly {Version}, commit {Commit}", AppVersion.Current.Version, AppVersion.Current.Commit);

app.Run();