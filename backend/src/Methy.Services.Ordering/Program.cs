using Methy.Messaging;
using Methy.Messaging.Contracts;
using Methy.Messaging.Rabbit;
using Methy.Services.Ordering.Accounts;
using Methy.Services.Ordering.Baskets;
using Methy.Services.Ordering.Customers;
using Methy.Services.Ordering.Data;
using Methy.Services.Ordering.MenuCopy;
using Methy.Services.Ordering.Orders;
using Methy.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<OrderingDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sqlServer => sqlServer.EnableRetryOnFailure()));
builder.AddMethyMessaging<OrderingDbContext>()
    .Consume(Topology.Ordering)
    .Handle<RestaurantChanged, RestaurantChangedHandler>()
    .Handle<MenuChanged, MenuChangedHandler>()
    .Handle<PaymentAuthorised, PaymentAuthorisedHandler>()
    .Handle<PaymentDeclined, PaymentDeclinedHandler>()
    .Handle<PaymentVoided, PaymentVoidedHandler>();
builder.AddMethyAuthentication();
builder.Services.AddCustomerPolicy();
builder.Services.AddValidation();
builder.Services.AddScoped<BasketChanges>();
builder.AddOrders();

var app = builder.Build();
if (args.Contains(DeadLetterReplay.Argument))
{
    await app.ReplayDeadLettersAsync();
    return;
}

app.UseServiceDefaults();
// Added here, after the error handlers, so that a refusal is answered with Problem Details.
app.UseAuthentication();
app.UseAuthorization();
app.MapReadinessCheck();
app.MapGetMyAccount();
app.MapBasket();
app.MapOrders();

await app.RunAsync();
