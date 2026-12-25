using Methy.Services.Catalog.Data;
using Methy.Services.Catalog.Restaurants;
using Methy.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddValidation();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<CatalogDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sqlServer => sqlServer.EnableRetryOnFailure()));

builder.Services.AddHealthChecks().AddDbContextCheck<CatalogDbContext>(tags: [ServiceDefaultsExtensions.ReadyTag]);
// Without a limit, the retries would keep a probe waiting long after it has given up.
builder.Services.Configure<HealthCheckServiceOptions>(options =>
{
    foreach (var check in options.Registrations)
    {
        check.Timeout = TimeSpan.FromSeconds(3);
    }
});

var app = builder.Build();
app.UseServiceDefaults();
app.MapReadinessCheck();
app.MapListRestaurants();
app.MapGetRestaurant();

await app.RunAsync();
