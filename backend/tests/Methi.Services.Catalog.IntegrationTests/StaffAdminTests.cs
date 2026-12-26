using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Methi.Messaging.Contracts;
using Methi.Messaging.Store;
using Methi.Services.Catalog.Data;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Methi.Services.Catalog.IntegrationTests;

/// <summary>Every test uses an account id of its own, and removes it afterwards.</summary>
public sealed class StaffAdminTests(CatalogFixture catalog) : IAsyncLifetime
{
    private static readonly Guid Restaurant = new("10000000-0000-0000-0000-000000000001");
    private static readonly Guid Other = new("10000000-0000-0000-0000-000000000003");

    private readonly string _userId = $"test-{Guid.NewGuid()}";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await using var scope = catalog.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        await database.Staff.Where(staff => staff.UserId == _userId).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task A_person_is_added_removed_and_added_elsewhere_with_each_change_published()
    {
        using var client = CreateClient("admin");

        using var added = await client.PostAsJsonAsync(
            Path(Restaurant), new { userId = _userId, name = "  Meera " }, Cancel);
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        Assert.Contains(new Member(_userId, "Meera"), await ListAsync(client, Restaurant));

        using var removed = await client.DeleteAsync($"{Path(Restaurant)}/{_userId}", Cancel);
        using var again = await client.DeleteAsync($"{Path(Restaurant)}/{_userId}", Cancel);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.DoesNotContain(await ListAsync(client, Restaurant), member => member.UserId == _userId);

        using var moved = await client.PostAsJsonAsync(
            Path(Other), new { userId = _userId, name = "Meera" }, Cancel);
        using var old = await client.DeleteAsync($"{Path(Restaurant)}/{_userId}", Cancel);
        Assert.Equal(HttpStatusCode.Created, moved.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, old.StatusCode);

        Assert.Equal(
            [
                new StaffChanged(_userId, Restaurant, 1, true),
                new StaffChanged(_userId, Restaurant, 2, false),
                new StaffChanged(_userId, Other, 3, true),
            ],
            await PublishedAsync());
    }

    [Fact]
    public async Task A_person_who_is_staff_cannot_be_added_again()
    {
        using var client = CreateClient("admin");
        using var first = await client.PostAsJsonAsync(Path(Restaurant), new { userId = _userId, name = "A" }, Cancel);

        using var same = await client.PostAsJsonAsync(Path(Restaurant), new { userId = _userId, name = "A" }, Cancel);
        using var elsewhere = await client.PostAsJsonAsync(Path(Other), new { userId = _userId, name = "A" }, Cancel);

        Assert.Equal(HttpStatusCode.Conflict, same.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, elsewhere.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Of_several_adds_at_once_one_wins(bool hasLeft)
    {
        using var client = CreateClient("admin");
        if (hasLeft)
        {
            using var add = await client.PostAsJsonAsync(Path(Restaurant), new { userId = _userId, name = "A" }, Cancel);
            using var remove = await client.DeleteAsync($"{Path(Restaurant)}/{_userId}", Cancel);
        }

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(number => client.PostAsJsonAsync(
            Path(number % 2 == 0 ? Restaurant : Other), new { userId = _userId, name = "A" }, Cancel)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.All(
            responses.Where(response => response.StatusCode != HttpStatusCode.Created),
            response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"userId":"a","name":"  "}""")]
    [InlineData("""{"userId":" ","name":"A"}""")]
    [InlineData("""{"userId":"a","name":"01234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890"}""")]
    public async Task A_wrong_person_is_refused(string body)
    {
        using var client = CreateClient("admin");

        using var response = await client.PostAsync(
            Path(Restaurant), new StringContent(body, System.Text.Encoding.UTF8, "application/json"), Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_restaurant_or_person_is_not_found()
    {
        using var client = CreateClient("admin");
        var unknown = Guid.NewGuid();

        using var list = await client.GetAsync(Path(unknown), Cancel);
        using var add = await client.PostAsJsonAsync(Path(unknown), new { userId = _userId, name = "A" }, Cancel);
        using var remove = await client.DeleteAsync($"{Path(Restaurant)}/{_userId}", Cancel);

        Assert.All([list, add, remove], response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
    }

    [Theory]
    [InlineData("restaurant-staff", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_administrators_manage_staff(string? role, HttpStatusCode expected)
    {
        using var client = CreateClient(role);

        using var list = await client.GetAsync(Path(Restaurant), Cancel);
        using var add = await client.PostAsJsonAsync(Path(Restaurant), new { userId = _userId, name = "A" }, Cancel);
        using var remove = await client.DeleteAsync($"{Path(Restaurant)}/{_userId}", Cancel);

        Assert.All([list, add, remove], response => Assert.Equal(expected, response.StatusCode));
    }

    private static string Path(Guid restaurant) => $"/api/v1/admin/restaurants/{restaurant}/staff";

    private static async Task<List<Member>> ListAsync(HttpClient client, Guid restaurant) =>
        (await client.GetFromJsonAsync<Members>(Path(restaurant), Cancel))!.Items;

    private async Task<List<StaffChanged>> PublishedAsync()
    {
        await using var scope = catalog.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        var rows = await database.Set<OutboxMessage>().AsNoTracking()
            .Where(row => row.Type == nameof(StaffChanged))
            .OrderBy(row => row.Sequence)
            .ToListAsync(Cancel);
        return [.. rows
            .Select(row => JsonSerializer.Deserialize<StaffChanged>(row.Payload, MessageJson.Options)!)
            .Where(message => message.UserId == _userId)];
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

    private sealed record Member(string UserId, string Name);

    private sealed record Members(List<Member> Items);
}
