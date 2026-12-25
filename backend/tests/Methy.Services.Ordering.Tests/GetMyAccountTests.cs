using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Methy.Tests;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Methy.Services.Ordering.Tests;

public class GetMyAccountTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task The_callers_own_details_come_from_the_token()
    {
        using var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", TestTokens.Create(roles: ["customer", "driver"]));

        using var response = await client.GetAsync("/api/v1/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var account = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("Asha Rao", account.RootElement.GetProperty("name").GetString());
        Assert.Equal("customer@methy.local", account.RootElement.GetProperty("email").GetString());
        Assert.Equal(
            ["customer", "driver"],
            account.RootElement.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
    }

    [Fact]
    public async Task Without_a_token_the_request_is_refused()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync("/api/v1/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private HttpClient CreateClient() =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RabbitMQ:Host", "");
            builder.UseSetting("Jwt:Issuer", TestTokens.Issuer);
            builder.ConfigureTestServices(services => services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme, TestTokens.Trust));
        }).CreateClient();
}
