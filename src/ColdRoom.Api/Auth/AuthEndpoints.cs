using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace ColdRoom.Api.Auth;

public sealed record LoginRequest(string? Email, string? Password);

public sealed record SessionResponse(string? Email);

public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth");
        auth.MapGet("/session", Session).AllowAnonymous();
        auth.MapPost("/login", LogInAsync).AllowAnonymous();
        auth.MapPost("/logout", LogOutAsync);
    }

    private static Ok<SessionResponse> Session(HttpContext context)
    {
        AntiforgeryToken.Issue(context);
        return TypedResults.Ok(new SessionResponse(context.User.Identity?.Name));
    }

    private static async Task<Results<Ok<SessionResponse>, ProblemHttpResult>> LogInAsync(
        LoginRequest request, HttpContext context, SignInManager<IdentityUser> signIn)
    {
        var result = await signIn.PasswordSignInAsync(
            request.Email ?? "", request.Password ?? "", isPersistent: false, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            // One answer for a wrong email, a wrong password and a locked account, so nobody learns which emails exist.
            return TypedResults.Problem(
                statusCode: StatusCodes.Status401Unauthorized, title: "The email or password is wrong.");
        }

        AntiforgeryToken.Issue(context);
        return TypedResults.Ok(new SessionResponse(context.User.Identity?.Name));
    }

    private static async Task<NoContent> LogOutAsync(HttpContext context, SignInManager<IdentityUser> signIn)
    {
        await signIn.SignOutAsync();
        context.User = new ClaimsPrincipal(new ClaimsIdentity());
        AntiforgeryToken.Issue(context);
        return TypedResults.NoContent();
    }
}
