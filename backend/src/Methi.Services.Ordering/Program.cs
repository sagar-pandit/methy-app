using Methi.Messaging;
using Methi.Messaging.Contracts;
using Methi.Messaging.Rabbit;
using Methi.Services.Ordering.Accounts;
using Methi.Services.Ordering.Baskets;
using Methi.Services.Ordering.Customers;
using Methi.Services.Ordering.Data;
using Methi.Services.Ordering.MenuCopy;
using Methi.Services.Ordering.Orders;
using Methi.Services.Ordering.StaffOrders;
using Methi.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<OrderingDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sqlServer => sqlServer.EnableRetryOnFailure()));
builder.AddMethiMessaging<OrderingDbContext>()
    .Consume(Topology.Ordering)
    .Handle<RestaurantChanged, RestaurantChangedHandler>()
    .Handle<MenuChanged, MenuChangedHandler>()
    .Handle<PaymentAuthorised, PaymentAuthorisedHandler>()
    .Handle<PaymentDeclined, PaymentDeclinedHandler>()
    .Handle<PaymentVoided, PaymentVoidedHandler>()
    .Handle<PaymentCaptured, PaymentCapturedHandler>()
    .Handle<CaptureFailed, CaptureFailedHandler>()
    .Handle<StaffChanged, StaffChangedHandler>();
builder.AddMethiAuthentication();
builder.Services.AddCustomerPolicy();
builder.Services.AddValidation();
builder.Services.AddScoped<BasketChanges>();
builder.AddOrders();
builder.AddStaffOrders();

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
app.MapStaffOrders();

await app.RunAsync();
