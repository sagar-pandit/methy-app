using System.Globalization;
using Microsoft.AspNetCore.Authentication;

namespace Methy.Gateway.Auth;

/// <summary>
/// The absolute limit on a session (research.md, R3). The idle limit is the store's sliding expiry.
/// The cookie's own expiry cannot do this job, because renewing the tokens restarts it.
/// </summary>
public static class SessionLifetime
{
    private const string SignedInAt = "signed_in_at";

    public static void Start(AuthenticationProperties properties, DateTimeOffset now) =>
        properties.Items[SignedInAt] = now.ToString("o", CultureInfo.InvariantCulture);

    /// <summary>A session that does not say when it began counts as over.</summary>
    public static bool IsOver(AuthenticationProperties properties, TimeSpan lifetime, DateTimeOffset now) =>
        !properties.Items.TryGetValue(SignedInAt, out var text)
        || !DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var start)
        || now - start >= lifetime;
}
