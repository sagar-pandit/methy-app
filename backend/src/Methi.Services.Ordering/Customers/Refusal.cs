using Microsoft.AspNetCore.Http.HttpResults;

namespace Methi.Services.Ordering.Customers;

/// <summary>Problem Details with a <c>code</c> that the app can act on.</summary>
public static class Refusal
{
    public static ProblemHttpResult Because(
        string code, string title, int statusCode = StatusCodes.Status409Conflict, object? items = null,
        string? city = null)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = code };
        if (items is not null)
        {
            extensions["items"] = items;
        }

        if (city is not null)
        {
            extensions["city"] = city;
        }

        return TypedResults.Problem(statusCode: statusCode, title: title, extensions: extensions);
    }
}
