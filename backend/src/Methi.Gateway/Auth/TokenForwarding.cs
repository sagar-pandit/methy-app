using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Yarp.ReverseProxy.Transforms;

namespace Methi.Gateway.Auth;

/// <summary>
/// What a service receives in place of the browser's credentials: the session's access token on
/// protected routes, and nothing on public ones.
/// </summary>
public static class TokenForwarding
{
    // Cookies and the token against forged requests are for the gateway alone, and an Authorization
    // header from outside is never passed on.
    private static readonly string[] ForTheGatewayOnly = ["Authorization", "Cookie", "X-XSRF-TOKEN"];

    public static IReverseProxyBuilder AddTokenForwarding(this IReverseProxyBuilder proxy) =>
        proxy.AddTransforms(transforms =>
        {
            var isProtected = !string.IsNullOrEmpty(transforms.Route.AuthorizationPolicy);
            transforms.AddRequestTransform(context => ReplaceCredentialsAsync(context, isProtected));
        });

    private static async ValueTask ReplaceCredentialsAsync(RequestTransformContext context, bool isProtected)
    {
        foreach (var header in ForTheGatewayOnly)
        {
            context.ProxyRequest.Headers.Remove(header);
        }

        if (isProtected)
        {
            var token = await context.HttpContext.GetTokenAsync("access_token");
            context.ProxyRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }
}
