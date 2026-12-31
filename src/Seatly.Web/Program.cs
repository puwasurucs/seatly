using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

using Npgsql;

using Seatly.Bookings;
using Seatly.Events;
using Seatly.Payments;
using Seatly.Seating;
using Seatly.Web;
using Seatly.Web.Components;
using Seatly.Web.Data;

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

builder.Services.AddDbContext<WebDbContext>((provider, options) => options
    .UseNpgsql(
        provider.GetRequiredService<NpgsqlConnection>(),
        npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", WebDbContext.Schema))
    .UseSnakeCaseNamingConvention());

// The name must be the same in every copy. By default it is the folder that the app runs from.
builder.Services.AddDataProtection()
    .SetApplicationName("Seatly")
    .PersistKeysToDbContext<WebDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "seatly-organizer";
    options.Cookie.Path = "/organizer";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.LoginPath = "/organizer/sign-in";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = false;

    // A plain 403 instead of a redirect. The status page then explains it.
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

builder.Services.AddSingleton<EventSeal>();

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
    await scope.ServiceProvider.GetRequiredService<WebDbContext>().Database.MigrateAsync();

    // Creates the first key. Otherwise two copies that start together could each create their own.
    scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector("first key").Protect("");
    return 0;
}

if (args is [SetUserCommand.Name, ..])
{
    await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
    return await SetUserCommand.RunAsync(args, scope.ServiceProvider.GetRequiredService<UserAccounts>());
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);

    // Reading the account of a signed-in organizer fails while the database is down. The error page must not try again.
    app.Use((context, next) =>
    {
        if (context.Features.Get<IExceptionHandlerFeature>() is not null)
        {
            context.Request.Headers.Remove("Cookie");
        }

        return next(context);
    });
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/status/{0}", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

// The pages are in English for everyone, whatever language the server or the browser uses.
app.UseRequestLocalization("en-GB");

// By default these run first, and a refused request would then never reach the status page.
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapHealthChecks("/health");
app.MapGet("/version", () => AppVersion.Current);
app.MapHoldEndpoints();
app.MapSignOutEndpoint();
app.MapCountryEndpoint();
app.MapRazorComponents<App>();

app.Logger.LogInformation("Seatly {Version}, commit {Commit}", AppVersion.Current.Version, AppVersion.Current.Commit);

app.Run();
return 0;