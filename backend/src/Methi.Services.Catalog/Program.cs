using Methi.Messaging;
using Methi.Services.Catalog.Administration;
using Methi.Services.Catalog.Cities;
using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Publishing;
using Methi.Services.Catalog.Restaurants;
using Methi.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddValidation();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<CatalogDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sqlServer => sqlServer.EnableRetryOnFailure()));
builder.AddMethiMessaging<CatalogDbContext>();
builder.AddMethiAuthentication();
builder.Services.AddAdministration();

var app = builder.Build();

// Queued in the outbox only. The running service sends it.
if (args.Contains(MenuSnapshots.Argument))
{
    await using var scope = app.Services.CreateAsyncScope();
    var (restaurants, staff) = await scope.ServiceProvider.GetRequiredService<CatalogDbContext>()
        .RepublishAsync(app.Lifetime.ApplicationStopping);
    app.Logger.LogInformation(
        "Queued {Restaurants} restaurants and their menus, and {Staff} staff links", restaurants, staff);
    return;
}

app.UseServiceDefaults();
// Added here, after the error handlers, so that a refusal is answered with Problem Details.
app.UseAuthentication();
app.UseAuthorization();
app.MapReadinessCheck();
app.MapListRestaurants();
app.MapGetRestaurant();
app.MapListCities();
app.MapAdministration();

await app.RunAsync();
