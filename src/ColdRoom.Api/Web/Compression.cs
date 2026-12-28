using Microsoft.AspNetCore.ResponseCompression;

namespace ColdRoom.Api.Web;

/// <summary>
/// Compresses the files of the web app and the endpoints that ask for it. No other answer, because the
/// size of a compressed one can give away a secret that stands next to text somebody else typed.
/// </summary>
public static class Compression
{
    private static readonly object Compressed = new();

    public static IServiceCollection AddCompression(this IServiceCollection services) =>
        services.AddResponseCompression(options => options.EnableForHttps = true);

    public static void UseCompression(this IApplicationBuilder app) =>
        app.UseWhen(MayBeCompressed, compressed => compressed.UseResponseCompression());

    public static RouteHandlerBuilder AllowCompression(this RouteHandlerBuilder endpoint) =>
        endpoint.WithMetadata(Compressed);

    private static bool MayBeCompressed(HttpContext context) =>
        context.GetEndpoint()?.Metadata.Contains(Compressed) == true
        || !(context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/hubs"));
}
