using Methy.Services.Ordering.Accounts;
using Methy.Shared;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddMethyAuthentication();

var app = builder.Build();
app.UseServiceDefaults();
// Added here, after the error handlers, so that a refusal is answered with Problem Details.
app.UseAuthentication();
app.UseAuthorization();
app.MapGetMyAccount();

await app.RunAsync();
