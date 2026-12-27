using Microsoft.AspNetCore.Antiforgery;

namespace ColdRoom.Api.Auth;

/// <summary>
/// The token that proves a request comes from the web app. The server puts it in a cookie the
/// web app can read, and the web app sends it back in a header with every request that changes something.
/// </summary>
internal static class AntiforgeryToken
{
    public const string Cookie = "XSRF-TOKEN";
    public const string Header = "X-XSRF-TOKEN";

    /// <summary>The token belongs to the user of the request, so a login and a logout issue a new one.</summary>
    public static void Issue(HttpContext context)
    {
        var tokens = context.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(context);
        context.Response.Cookies.Append(
            Cookie,
            tokens.RequestToken!,
            new CookieOptions { HttpOnly = false, SameSite = SameSiteMode.Strict, Secure = context.Request.IsHttps });
    }
}

internal sealed class AntiforgeryFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        // Requests that only read are valid without a token.
        if (!await antiforgery.IsRequestValidAsync(context.HttpContext))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest, title: "The antiforgery token is missing or wrong.");
        }

        return await next(context);
    }
}
