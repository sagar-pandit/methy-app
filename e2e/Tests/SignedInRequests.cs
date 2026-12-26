using System.Text.Json;
using Microsoft.Playwright;

namespace Methy.E2E.Tests;

public record Answer(int Status, JsonElement Body);

/// <summary>Requests made from inside a signed-in page, the way the app itself makes them.</summary>
public static class SignedInRequests
{
    // The cookie goes by itself. The token in the header proves the request is the app's own.
    private const string Script = """
        async ({ method, path, body, key }) => {
          const headers = { 'Content-Type': 'application/json' };
          const token = document.cookie.match(/XSRF-TOKEN=([^;]+)/)?.[1];
          if (token) headers['X-XSRF-TOKEN'] = decodeURIComponent(token);
          if (key) headers['Idempotency-Key'] = key;
          const response = await fetch(path, { method, headers, body: body ?? undefined });
          const text = await response.text();
          return { status: response.status, body: text ? JSON.parse(text) : null };
        }
        """;

    public static async Task<Answer> CallAsync(
        this IPage page, string method, string path, object? body = null, string? key = null)
    {
        var json = body is null ? null : JsonSerializer.Serialize(body, JsonSerializerOptions.Web);
        var answer = await page.EvaluateAsync<JsonElement>(Script, new { method, path, body = json, key });
        return new Answer(answer.GetProperty("status").GetInt32(), answer.GetProperty("body"));
    }
}
