using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Methi.Gateway.IntegrationTests;

/// <summary>Creating an account on Keycloak's registration page (spec.md, Story 2).</summary>
public class RegistrationTests(SignInStackFixture stack)
{
    private const string Password = "A-Long-Enough-Password-1";

    [Fact]
    public async Task A_new_visitor_is_signed_in_as_a_customer_and_returns_to_their_page()
    {
        var email = NewEmail();
        await using var gateway = stack.CreateGateway();
        using var browser = new KeycloakForms(gateway);

        using var answer = await browser.PostRegistrationAsync(
            await browser.StartRegistrationAsync("/restaurants?page=2"), email, Password);
        using var landed = await browser.ReturnToGatewayAsync(answer);

        Assert.Equal("/restaurants?page=2", landed.Headers.Location!.OriginalString);
        var session = await browser.Gateway.GetFromJsonAsync<JsonElement>(
            "/api/v1/session", TestContext.Current.CancellationToken);
        Assert.Equal("New Visitor", session.GetProperty("name").GetString());
        Assert.Equal("customer", session.GetProperty("roles").EnumerateArray().Single().GetString());
    }

    [Fact]
    public async Task An_email_address_that_has_an_account_creates_no_second_one()
    {
        var email = NewEmail();
        await stack.Admin.CreateAccountAsync(email, "customer");
        var accountId = await stack.Admin.FindAccountIdAsync(email);

        var page = await RegisterAndBeRefusedAsync(email, Password);

        Assert.Contains("This email is already associated with an existing account.", page);
        // The way on: back to the sign-in page.
        Assert.Contains("Back to Login", page);
        // Fails unless exactly one account has the address.
        Assert.Equal(accountId, await stack.Admin.FindAccountIdAsync(email));
    }

    [Theory]
    [InlineData("Short-pw-1", "Invalid password: minimum length 12.")]
    [InlineData(null, "Invalid password: must not be equal to the email.")]
    public async Task A_password_that_breaks_a_rule_is_refused_and_the_rule_is_named(string? password, string rule)
    {
        var email = NewEmail();

        var page = await RegisterAndBeRefusedAsync(email, password ?? email);

        Assert.Contains(rule, page);
        Assert.False(await stack.Admin.AccountExistsAsync(email));
    }

    private static string NewEmail() => $"new-{Guid.NewGuid():N}@methi.local";

    // Keycloak answers a refused registration with the form again.
    private async Task<string> RegisterAndBeRefusedAsync(string email, string password)
    {
        await using var gateway = stack.CreateGateway();
        using var browser = new KeycloakForms(gateway);

        using var answer = await browser.PostRegistrationAsync(
            await browser.StartRegistrationAsync(), email, password);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }
}
