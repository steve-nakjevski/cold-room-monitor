using System.Security.Claims;
using ColdRoom.Api.Live;
using ColdRoom.Application.Alarms;
using ColdRoom.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ColdRoom.Api.Alarms;

public sealed record ConfirmAlarmRequest(string? Note);

public static class AlarmEndpoints
{
    public static void MapAlarms(this IEndpointRouteBuilder api)
    {
        var alarms = api.MapGroup("/alarms");
        alarms.MapGet("", ListAsync);
        alarms.MapPost("/{id:int}/confirm", ConfirmAsync);
    }

    private static async Task<Ok<IReadOnlyList<AlarmResponse>>> ListAsync(
        bool? closed, ListAlarmsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(closed ?? false, cancellationToken));

    private static async Task<Results<Ok<AlarmResponse>, NotFound, ProblemHttpResult>> ConfirmAsync(
        int id,
        ConfirmAlarmRequest request,
        ClaimsPrincipal user,
        ConfirmAlarmHandler handler,
        LiveUpdates live,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, user.Identity!.Name!, request.Note ?? "", cancellationToken);
        if (result is null)
        {
            return TypedResults.NotFound();
        }

        if (result.Error is not { } error)
        {
            await live.AlarmChangedAsync(id, cancellationToken);
            return TypedResults.Ok(result.Value);
        }

        return TypedResults.Problem(
            statusCode: error == Errors.AlarmAlreadyConfirmed
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status400BadRequest,
            title: error.Message,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}
