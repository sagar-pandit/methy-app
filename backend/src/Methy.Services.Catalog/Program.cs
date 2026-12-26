using Methy.Messaging;
using Methy.Services.Catalog.Administration;
using Methy.Services.Catalog.Data;
using Methy.Services.Catalog.Publishing;
using Methy.Services.Catalog.Restaurants;
using Methy.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddValidation();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<CatalogDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sqlServer => sqlServer.EnableRetryOnFailure()));
builder.AddMethyMessaging<CatalogDbContext>();
builder.AddMethyAuthentication();
builder.Services.AddAdministration();

var app = builder.Build();

// Queued in the outbox only. The running service sends it.
if (args.Contains(MenuSnapshots.Argument))
{
    await using var scope = app.Services.CreateAsyncScope();
    var count = await scope.ServiceProvider.GetRequiredService<CatalogDbContext>()
        .RepublishAsync(app.Lifetime.ApplicationStopping);
    app.Logger.LogInformation("Queued {Count} restaurants and their menus", count);
    return;
}

app.UseServiceDefaults();
// Added here, after the error handlers, so that a refusal is answered with Problem Details.
app.UseAuthentication();
app.UseAuthorization();
app.MapReadinessCheck();
app.MapListRestaurants();
app.MapGetRestaurant();
app.MapAdministration();

await app.RunAsync();
