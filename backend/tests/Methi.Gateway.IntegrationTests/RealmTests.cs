namespace Methi.Gateway.IntegrationTests;

public class RealmTests(SignInStackFixture stack)
{
    private static readonly string[] MethiRoles = ["customer", "restaurant-staff", "driver", "admin"];

    [Theory]
    [InlineData("customer@methi.local", "customer")]
    [InlineData("staff@methi.local", "restaurant-staff")]
    [InlineData("driver@methi.local", "driver")]
    [InlineData("admin@methi.local", "admin")]
    [InlineData("multi@methi.local", "customer", "driver")]
    public async Task Each_sample_account_has_exactly_its_roles(string email, params string[] expected)
    {
        var roles = await stack.Admin.GetRolesAsync(email);

        Assert.Equal(expected.Order(), roles.Intersect(MethiRoles).Order());
    }

    [Theory]
    [InlineData("bruteForceProtected", "true")]
    [InlineData("permanentLockout", "false")]
    [InlineData("failureFactor", "5")]
    [InlineData("bruteForceStrategy", "MULTIPLE")]
    [InlineData("waitIncrementSeconds", "60")]
    [InlineData("maxFailureWaitSeconds", "900")]
    [InlineData("maxDeltaTimeSeconds", "43200")]
    [InlineData("quickLoginCheckMilliSeconds", "0")]
    public async Task The_lockout_settings_match_the_contract(string setting, string expected)
    {
        var realm = await stack.Admin.GetRealmAsync();

        Assert.Equal(expected, realm.GetProperty(setting).ToString(), ignoreCase: true);
    }
}
