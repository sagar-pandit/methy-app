using Methy.Messaging;
using Methy.Services.Payment.Data;
using Methy.Services.Payment.Payments;
using Methy.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<PaymentDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sqlServer => sqlServer.EnableRetryOnFailure()));
builder.AddPayments();

var app = builder.Build();
if (args.Contains(DeadLetterReplay.Argument))
{
    await app.ReplayDeadLettersAsync();
    return;
}

app.UseServiceDefaults();
app.MapReadinessCheck();

await app.RunAsync();
