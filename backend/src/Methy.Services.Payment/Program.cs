using Methy.Messaging;
using Methy.Services.Payment.Data;
using Methy.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<PaymentDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sqlServer => sqlServer.EnableRetryOnFailure()));
builder.AddMethyMessaging<PaymentDbContext>();

var app = builder.Build();
app.UseServiceDefaults();
app.MapReadinessCheck();

await app.RunAsync();
