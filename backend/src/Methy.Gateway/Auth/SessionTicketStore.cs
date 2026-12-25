using System.Buffers.Text;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace Methy.Gateway.Auth;

/// <summary>
/// Keeps each session on the server, with its claims and tokens, so that the browser holds only the
/// session's key (research.md, R2).
/// </summary>
public sealed class SessionTicketStore(IDistributedCache cache, IOptions<SignInOptions> options) : ITicketStore
{
    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = "session:" + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        await RenewAsync(key, ticket);
        return key;
    }

    // Reading an entry also restarts its idle time.
    public Task RenewAsync(string key, AuthenticationTicket ticket) =>
        cache.SetAsync(
            key,
            TicketSerializer.Default.Serialize(ticket),
            new DistributedCacheEntryOptions { SlidingExpiration = options.Value.IdleTimeout });

    public async Task<AuthenticationTicket?> RetrieveAsync(string key) =>
        await cache.GetAsync(key) is { } session ? TicketSerializer.Default.Deserialize(session) : null;

    // The overload the cookie handler calls. A session that cannot be read is not one that has ended,
    // so the browser keeps its cookie.
    public async Task<AuthenticationTicket?> RetrieveAsync(
        string key, HttpContext httpContext, CancellationToken cancellationToken)
    {
        try
        {
            var ticket = await RetrieveAsync(key);
            if (ticket is null)
            {
                Forget(httpContext);
            }

            return ticket;
        }
        catch (Exception exception) when (SignInUnavailable.IsConnectionProblem(exception))
        {
            SignInEvents.SessionsUnreachable(httpContext, exception);
            SignInUnavailable.SessionsCannotBeRead(httpContext);
            return null;
        }
    }

    public Task RemoveAsync(string key) => cache.RemoveAsync(key);

    // The cookie points at nothing: the session ran out idle, or was ended from another browser.
    private static void Forget(HttpContext context)
    {
        SignInEvents.SessionEnded(context, userId: null, "no longer stored");
        context.Response.Cookies.Delete(
            SignInSetup.SessionCookie, new CookieOptions { Secure = true, HttpOnly = true });
    }
}
