using System.Net;

namespace Methy.Gateway.IntegrationTests;

public class LockoutTests(SignInStackFixture stack)
{
    [Fact]
    public async Task After_five_wrong_passwords_even_the_right_one_is_refused_with_the_same_answer()
    {
        var email = $"locked-{Guid.NewGuid():N}@methy.local";
        await stack.Admin.CreateAccountAsync(email, "customer");
        await using var gateway = stack.CreateGateway();
        using var browser = new KeycloakForms(gateway);
        var page = await browser.StartSignInAsync();
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            using var wrong = await browser.PostSignInAsync(page, email, "Not-The-Password-1");
            page = new KeycloakPage(await wrong.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        await WaitUntilLockedAsync(email);
        using var right = await browser.PostSignInAsync(page, email, SignInStackFixture.SamplePassword);

        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
        Assert.Contains(
            "Invalid username or password.",
            await right.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    // Keycloak counts failures in the background.
    private async Task WaitUntilLockedAsync(string email)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (await stack.Admin.IsLockedAsync(email))
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        }

        Assert.Fail("The account was never locked.");
    }
}
