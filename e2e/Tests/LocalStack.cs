using Microsoft.Playwright;

namespace Methy.E2E.Tests;

/// <summary>
/// Where the local stack is. Start it with a raised request limit, because every test comes from one
/// address: set RateLimit__PermitLimit to 1000000 in the shell before docker compose up.
/// </summary>
public static class LocalStack
{
    public const string Gateway = "https://localhost:5001";
    public const string DevServer = "https://localhost:4200";
    public const string Keycloak = "https://localhost:8443";

    /// <summary>From the environment, or else from the file that scripts/setup-sign-in.ps1 writes.</summary>
    public static string SamplePassword => ReadSetting("SAMPLE_USER_PASSWORD");

    // The certificate is this machine's own development certificate, which a test browser does not know.
    public static Task<IPage> OpenPageAsync(IBrowser browser) =>
        browser.NewPageAsync(new() { IgnoreHTTPSErrors = true });

    private static string ReadSetting(string name) =>
        Environment.GetEnvironmentVariable(name)
        ?? File.ReadLines(FindEnvFile())
            .Where(line => line.StartsWith($"{name}=", StringComparison.Ordinal))
            .Select(line => line[(name.Length + 1)..].Trim())
            .FirstOrDefault()
        ?? throw new InvalidOperationException($"{name} is not set. Run scripts/setup-sign-in.ps1.");

    private static string FindEnvFile()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var file = Path.Combine(folder.FullName, "infra", "docker", ".env");
            if (File.Exists(file))
            {
                return file;
            }
        }

        throw new InvalidOperationException("infra/docker/.env is missing. Run scripts/setup-sign-in.ps1.");
    }
}
