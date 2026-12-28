using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace ColdRoom.Api.Auth;

public static class LoginSetup
{
    public static IServiceCollection AddLogin(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddApplicationCookie()
            .Configure<IHostEnvironment>((options, environment) =>
            {
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = SecurePolicy(environment);

                // The web app gets a status code. A redirect to a login page would be followed by its request.
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
            });

        services
            .AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.AddAntiforgery();
        services.AddOptions<AntiforgeryOptions>().Configure<IHostEnvironment>((options, environment) =>
        {
            options.HeaderName = AntiforgeryToken.Header;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = SecurePolicy(environment);
        });

        // The keys that protect the cookies. In a container they need a volume, or a restart logs everybody out.
        if (configuration["Login:KeysPath"] is { Length: > 0 } path)
        {
            services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(path));
        }

        return services;
    }

    // Development and Demo run on plain http on this machine. Everywhere else the cookies need https.
    private static CookieSecurePolicy SecurePolicy(IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment("Demo")
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
}
