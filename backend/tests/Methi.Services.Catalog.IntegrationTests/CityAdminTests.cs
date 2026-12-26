using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Methi.Services.Catalog.Data;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Methi.Services.Catalog.IntegrationTests;

/// <summary>Each test removes the cities it added: other tests read the same data.</summary>
public class CityAdminTests(CatalogFixture catalog) : IAsyncLifetime
{
    private const string Admin = "/api/v1/admin/cities";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private List<Guid> _sample = [];

    public async ValueTask InitializeAsync() =>
        _sample = [.. (await AllAsync()).Select(city => city.Id)];

    public async ValueTask DisposeAsync()
    {
        await using var scope = catalog.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        var added = await database.Cities.Where(city => !_sample.Contains(city.Id)).ToListAsync();
        database.RemoveRange(added);
        await database.SaveChangesAsync();
    }

    [Fact]
    public async Task A_city_can_be_added_turned_off_and_turned_on_again()
    {
        using var client = CreateClient("admin");

        using var response = await client.PostAsJsonAsync(
            Admin, new { name = "  Surat ", alternativeNames = new[] { "Suryapur" } }, Cancel);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var city = (await response.Content.ReadFromJsonAsync<City>(Cancel))!;
        Assert.Equal(("Surat", true), (city.Name, city.IsActive));
        Assert.Equal(["Suryapur"], city.AlternativeNames);
        Assert.Contains("Surat", await PublicNamesAsync());

        await ChangeAsync(client, city.Id, isActive: false);
        await ChangeAsync(client, city.Id, isActive: false);
        Assert.DoesNotContain("Surat", await PublicNamesAsync());
        Assert.False((await AllAsync()).Single(row => row.Id == city.Id).IsActive);

        await ChangeAsync(client, city.Id, isActive: true);
        Assert.Contains("Surat", await PublicNamesAsync());
    }

    [Theory]
    [InlineData("pune")]
    [InlineData(" BOMBAY ")]
    public async Task A_name_that_is_taken_is_refused(string name)
    {
        using var client = CreateClient("admin");

        using var response = await client.PostAsJsonAsync(Admin, new { name }, Cancel);
        using var alternative = await client.PostAsJsonAsync(
            Admin, new { name = "Nowhere", alternativeNames = new[] { name } }, Cancel);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, alternative.StatusCode);
        Assert.DoesNotContain("Nowhere", await PublicNamesAsync());
    }

    [Fact]
    public async Task Two_adding_the_same_city_at_once_make_one()
    {
        using var client = CreateClient("admin");

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => client.PostAsJsonAsync(Admin, new { name = "Indore" }, Cancel)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.All(
            responses.Where(response => response.StatusCode != HttpStatusCode.Created),
            response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"name":"   "}""")]
    [InlineData("""{"name":"A","alternativeNames":[""]}""")]
    [InlineData("""{"name":"A","alternativeNames":["a "]}""")]
    [InlineData("""{"name":"A","alternativeNames":["b","c","d","e","f","g"]}""")]
    [InlineData("""{"name":"01234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890"}""")]
    public async Task A_wrong_city_is_refused(string body)
    {
        using var client = CreateClient("admin");

        using var response = await client.PostAsync(
            Admin, new StringContent(body, System.Text.Encoding.UTF8, "application/json"), Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_city_with_active_restaurants_stays_on()
    {
        using var client = CreateClient("admin");
        var pune = (await AllAsync()).Single(city => city.Name == "Pune");

        using var response = await client.PatchAsJsonAsync($"{Admin}/{pune.Id}", new { isActive = false }, Cancel);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Pune", await PublicNamesAsync());
    }

    [Fact]
    public async Task A_change_needs_a_known_city_and_a_value()
    {
        using var client = CreateClient("admin");

        using var unknown = await client.PatchAsJsonAsync($"{Admin}/{Guid.NewGuid()}", new { isActive = true }, Cancel);
        using var empty = await client.PatchAsJsonAsync($"{Admin}/{_sample[0]}", new { }, Cancel);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [Theory]
    [InlineData("customer", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_administrators_manage_cities(string? role, HttpStatusCode expected)
    {
        using var client = CreateClient(role);

        using var list = await client.GetAsync(Admin, Cancel);
        using var add = await client.PostAsJsonAsync(Admin, new { name = "Surat" }, Cancel);
        using var change = await client.PatchAsJsonAsync($"{Admin}/{_sample[0]}", new { isActive = false }, Cancel);

        Assert.All([list, add, change], response => Assert.Equal(expected, response.StatusCode));
    }

    private static async Task ChangeAsync(HttpClient client, Guid id, bool isActive)
    {
        using var response = await client.PatchAsJsonAsync($"{Admin}/{id}", new { isActive }, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(isActive, (await response.Content.ReadFromJsonAsync<City>(Cancel))!.IsActive);
    }

    private async Task<List<City>> AllAsync()
    {
        using var client = CreateClient("admin");
        return (await client.GetFromJsonAsync<Cities>(Admin, Cancel))!.Items;
    }

    private async Task<List<string>> PublicNamesAsync()
    {
        using var client = catalog.CreateClient();
        var cities = (await client.GetFromJsonAsync<Cities>("/api/v1/cities", Cancel))!;
        return [.. cities.Items.Select(city => city.Name)];
    }

    private HttpClient CreateClient(string? role)
    {
        var client = catalog.CreateClient();
        if (role is not null)
        {
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", TestTokens.Create(roles: [role]));
        }

        return client;
    }

    private sealed record City(Guid Id, string Name, List<string> AlternativeNames, bool IsActive);

    private sealed record Cities(List<City> Items);
}
