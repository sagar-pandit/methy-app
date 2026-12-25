namespace Methy.Gateway.Auth;

/// <summary>After signing in, users are only sent to pages inside Methy, whatever a link says.</summary>
public static class ReturnUrl
{
    private const int MaxLength = 2000;

    public static string InApp(string? url) => IsInApp(url) ? url! : "/";

    // "//host" and "/\host" lead to another site. Browsers drop tabs and line breaks, which could
    // turn an address into one of those, and a response header can only hold printable ASCII.
    private static bool IsInApp(string? url) =>
        url is { Length: > 0 and <= MaxLength }
        && url[0] == '/'
        && (url.Length == 1 || url[1] is not ('/' or '\\'))
        && url.All(character => character is > ' ' and <= '~');
}
