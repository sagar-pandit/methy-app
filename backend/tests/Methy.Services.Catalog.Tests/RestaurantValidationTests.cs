using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Methy.Services.Catalog.Tests;

public class RestaurantValidationTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("page=10001", "page")]
    [InlineData("page=abc", "page")]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=51", "pageSize")]
    public async Task Invalid_paging_gives_400_naming_the_parameter(string query, string parameter)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = CreateClientWithoutDatabase();

        using var response = await client.GetAsync($"/api/v1/restaurants?{query}", cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty(parameter, out _));
    }

    [Fact]
    public async Task A_malformed_restaurant_id_gives_400_naming_it()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = CreateClientWithoutDatabase();

        using var response = await client.GetAsync("/api/v1/restaurants/not-a-guid", cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("restaurantId", out _));
    }

    // Nothing listens on port 1, so a request that got past validation would fail.
    private HttpClient CreateClientWithoutDatabase() =>
        factory.WithWebHostBuilder(builder => builder.UseSetting(
                "ConnectionStrings:Default", "Server=127.0.0.1,1;Database=none;User Id=none;Password=none"))
            .CreateClient();
}
