using Methi.Messaging;
using Methi.Services.Payment.Data;
using Methi.Services.Payment.Payments;
using Methi.Shared;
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
