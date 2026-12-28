using System.Text.RegularExpressions;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace ColdRoom.Api.Web;

/// <summary>Serves the built web app. Its files hold no data, so they are open without a login.</summary>
public static partial class WebApp
{
    /// <summary>Unknown addresses of the server keep their 401 or 404 and never get the start page.</summary>
    public const string Pages = "{*path:nonfile:regex(^(?!(api|hubs)(/|$)))}";

    private static readonly StaticFileOptions Files = new() { OnPrepareResponse = SetCaching };

    public static void UseWebAppFiles(this IApplicationBuilder app)
    {
        app.UseDefaultFiles();
        app.UseStaticFiles(Files);
    }

    /// <summary>The app knows its pages itself, so each of their addresses gets the start page.</summary>
    public static void MapWebAppPages(this IEndpointRouteBuilder app) =>
        app.MapFallbackToFile(Pages, "index.html", Files).AllowAnonymous();

    // A file with a hash gets a new name when it changes. Everything else is checked each time.
    private static void SetCaching(StaticFileResponseContext context) =>
        context.Context.Response.Headers[HeaderNames.CacheControl] =
            HashedName().IsMatch(context.File.Name) ? "public, max-age=31536000, immutable" : "no-cache";

    [GeneratedRegex(@"-[\w-]{8}\.\w+$")]
    private static partial Regex HashedName();
}
