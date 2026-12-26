using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Methi.Messaging.Store;
using Methi.Services.Ordering.Orders;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.IntegrationTests;

/// <summary>What a customer does in the app: fills the basket and places the order.</summary>
public static class Shopper
{
    public static CheckoutRequest DosaTwice(decimal price = 120m, string token = "tok_approve") => new(
        SampleMenu.SpiceRoute,
        [new CheckoutItem(SampleMenu.Dosa, 2, price)],
        new DeliveryRequest("12 FC Road", "Pune", "411004", "9876543210"),
        token);

    public static async Task FillBasketAsync(this HttpClient client, int dosas = 2)
    {
        using var response = await client.PutAsJsonAsync(
            $"/api/v1/basket/items/{SampleMenu.Dosa}", new { quantity = dosas }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public static async Task<HttpResponseMessage> CheckOutAsync(
        this HttpClient client, CheckoutRequest request, Guid? key = null)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders")
        {
            Content = JsonContent.Create(request),
        };
        message.Headers.Add("Idempotency-Key", (key ?? Guid.NewGuid()).ToString());
        return await client.SendAsync(message, TestContext.Current.CancellationToken);
    }

    /// <summary>Fills the basket, checks out and returns the new order's id.</summary>
    public static async Task<Guid> PlaceOrderAsync(this HttpClient client)
    {
        await client.FillBasketAsync();
        using var response = await client.CheckOutAsync(DosaTwice());
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AcceptedOrder>(TestContext.Current.CancellationToken))!.Id;
    }

    public static async Task<string?> CodeAsync(this HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return problem.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    /// <summary>The bodies of the queued messages of one kind, oldest first.</summary>
    public static Task<List<T>> QueuedAsync<T>(this OrderingApp app) => app.QueryAsync(async database =>
        (await database.Set<OutboxMessage>().AsNoTracking()
            .Where(row => row.Type == typeof(T).Name)
            .OrderBy(row => row.Sequence)
            .ToListAsync())
        .Select(row => JsonSerializer.Deserialize<T>(row.Payload, Messaging.Contracts.MessageJson.Options)!)
        .ToList());
}
