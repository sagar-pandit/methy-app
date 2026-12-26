using System.Net;

namespace Methi.Services.Catalog.IntegrationTests;

public class ReadinessTests(CatalogFixture catalog)
{
    [Fact]
    public async Task Readiness_passes_when_the_database_answers()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = catalog.CreateClient();

        using var response = await client.GetAsync("/health/ready", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("{\"status\":\"Healthy\"}", await response.Content.ReadAsStringAsync(cancellationToken));
    }
}
