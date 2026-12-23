using Methy.Shared;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservability();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseObservability();

app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync($"{{\"status\":\"{report.Status}\"}}");
    }
});

await app.RunAsync();
