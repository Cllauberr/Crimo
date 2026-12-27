using System.Diagnostics;
using System.Security.Claims;
using Crimo.Api.Auth;
using Crimo.Application.Contacts;
using Crimo.Domain.Contacts;

namespace Crimo.Api.Contacts;

public static class NextActionEndpoints
{
    public static void MapNextActionEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/contacts/{contactId:guid}/next-actions", CreateAsync);
        routes.MapPatch("/api/next-actions/{actionId:guid}", UpdateAsync);
    }

    private static async Task<IResult> CreateAsync(
        Guid contactId,
        NextActionCreateRequest request,
        ClaimsPrincipal user,
        NextActionService service,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (!NextAction.IsValidDueDate(request.DueAt!.Value, clock.GetUtcNow()))
        {
            return InvalidDueDate();
        }

        var result = await service.CreateAsync(
            user.GetBrokerId(), contactId, request.Type!.Value, request.DueAt.Value, request.Note, cancellationToken);

        return ToResponse(result, action => TypedResults.Created((string?)null, action));
    }

    private static async Task<IResult> UpdateAsync(
        Guid actionId,
        NextActionUpdateRequest request,
        ClaimsPrincipal user,
        NextActionService service,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (request.DueAt is { } dueAt && !NextAction.IsValidDueDate(dueAt, clock.GetUtcNow()))
        {
            return InvalidDueDate();
        }

        var result = await service.UpdateAsync(
            user.GetBrokerId(), actionId, request.DueAt, request.Note, request.Status, cancellationToken);

        return ToResponse(result, TypedResults.Ok);
    }

    private static IResult ToResponse(SaveNextActionResult result, Func<NextActionResponse, IResult> onSaved) => result switch
    {
        SaveNextActionResult.Saved saved => onSaved(NextActionResponse.From(saved.Action)),
        SaveNextActionResult.NotFound => TypedResults.NotFound(),
        SaveNextActionResult.AlreadyClosed => Conflict("Esta ação já foi encerrada.", "Crie outra, se precisar."),
        SaveNextActionResult.IsTheOnlyOne => Conflict(
            "Este cliente ficaria sem próxima ação.", "Crie a próxima antes de encerrar esta."),
        SaveNextActionResult.ConsentRevoked => Conflict(
            "Este cliente pediu para não receber mensagens.", "Crie uma tarefa para você, em vez de uma retomada."),
        _ => throw new UnreachableException(),
    };

    private static IResult Conflict(string title, string detail) =>
        TypedResults.Problem(title: title, detail: detail, statusCode: StatusCodes.Status409Conflict);

    private static IResult InvalidDueDate() => TypedResults.ValidationProblem(
        new Dictionary<string, string[]> { ["dueAt"] = ["Escolha uma data de hoje em diante, em até 5 anos."] });
}
