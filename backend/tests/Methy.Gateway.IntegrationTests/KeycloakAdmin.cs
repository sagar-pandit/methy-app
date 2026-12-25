using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Methy.Gateway.IntegrationTests;

/// <summary>Reads and changes accounts through Keycloak's admin API, as an administrator would.</summary>
public sealed class KeycloakAdmin(Uri keycloak)
{
    public Task<JsonElement> GetRealmAsync() => GetAsync("");

    public async Task<string> FindAccountIdAsync(string email)
    {
        var users = await GetAsync($"/users?exact=true&email={Uri.EscapeDataString(email)}");
        return users.EnumerateArray().Single().GetProperty("id").GetString()!;
    }

    public async Task<bool> AccountExistsAsync(string email) =>
        (await GetAsync($"/users?exact=true&email={Uri.EscapeDataString(email)}")).GetArrayLength() > 0;

    public async Task<string[]> GetRolesAsync(string email)
    {
        var id = await FindAccountIdAsync(email);
        var roles = await GetAsync($"/users/{id}/role-mappings/realm/composite");
        return [.. roles.EnumerateArray().Select(role => role.GetProperty("name").GetString()!)];
    }

    /// <summary>Gives a test an account of its own, so that it may lock or change it.</summary>
    public async Task CreateAccountAsync(string email, params string[] roles)
    {
        await SendAsync(HttpMethod.Post, "/users", new
        {
            username = email,
            email,
            firstName = "Test",
            lastName = "Account",
            enabled = true,
            credentials = new[] { new { type = "password", value = SignInStackFixture.SamplePassword } },
        });
        var id = await FindAccountIdAsync(email);
        await SendAsync(HttpMethod.Post, $"/users/{id}/role-mappings/realm", await FindRolesAsync(roles));
    }

    /// <summary>Whether too many wrong passwords have blocked the account for now.</summary>
    public async Task<bool> IsLockedAsync(string email)
    {
        var id = await FindAccountIdAsync(email);
        return (await GetAsync($"/attack-detection/brute-force/users/{id}")).GetProperty("disabled").GetBoolean();
    }

    public async Task DisableAccountAsync(string email) =>
        await SendAsync(HttpMethod.Put, $"/users/{await FindAccountIdAsync(email)}", new { enabled = false, email });

    public async Task RemoveRoleAsync(string email, string role) =>
        await SendAsync(
            HttpMethod.Delete,
            $"/users/{await FindAccountIdAsync(email)}/role-mappings/realm",
            await FindRolesAsync([role]));

    public async Task EndSessionsAsync(string email) =>
        await SendAsync(HttpMethod.Post, $"/users/{await FindAccountIdAsync(email)}/logout", body: null);

    private async Task<JsonElement[]> FindRolesAsync(string[] names) =>
        await Task.WhenAll(names.Select(name => GetAsync($"/roles/{name}")));

    private async Task<JsonElement> GetAsync(string path)
    {
        using var response = await SendAsync(HttpMethod.Get, path, body: null);
        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body)
    {
        using var client = new HttpClient { BaseAddress = keycloak };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await SignInAsync(client));
        using var request = new HttpRequestMessage(method, $"admin/realms/methy{path}");
        request.Content = body is null ? null : JsonContent.Create(body);
        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return response.EnsureSuccessStatusCode();
    }

    // The account and password that the Keycloak container starts with.
    private static async Task<string> SignInAsync(HttpClient client)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = "admin-cli",
            ["grant_type"] = "password",
            ["username"] = "admin",
            ["password"] = "admin",
        });
        using var response = await client.PostAsync(
            "realms/master/protocol/openid-connect/token", form, TestContext.Current.CancellationToken);
        var token = await response.EnsureSuccessStatusCode().Content
            .ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        return token.GetProperty("access_token").GetString()!;
    }
}
