using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Security.Claims;
using Crimo.Api.Auth;
using Crimo.Api.Contacts;
using Crimo.Application.Reactivation;
using Crimo.Domain.Contacts;
using Crimo.Domain.Reactivation;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Crimo.Api.Reactivation;

/// <param name="Obstacle">Por que não dá para enviar. Vazio quando dá.</param>
public record CandidateResponse(ContactResponse Contact, string? LastTopic, bool CanSend, string? Obstacle)
{
    public static CandidateResponse From(Candidate candidate) => new(
        ContactResponse.From(candidate.Contact), candidate.LastTopic, candidate.Obstacle is null, candidate.Obstacle);
}

public record CandidatePageResponse(IReadOnlyList<CandidateResponse> Items, Guid? NextCursor);

public record BatchCreateRequest(
    [property: Required(ErrorMessage = "Escolha os clientes.")]
    [property: Length(1, ReactivationBatch.MaxSize, ErrorMessage = "Escolha de 1 a 20 clientes por vez.")]
    IReadOnlyList<Guid>? ContactIds,
    [property: Required(ErrorMessage = "Leia a mensagem antes de enviar.")]
    string? TemplateBody);

/// <param name="Body">O texto como o cliente vai ler.</param>
public record ReactivationTemplateResponse(string Body);

public record BatchStartedResponse(Guid Id);

/// <param name="Reason">Por que a mensagem não foi enviada.</param>
public record BatchItemResponse(ContactResponse Contact, BatchItemStatus Status, string? Reason);

public record BatchResponse(Guid Id, BatchStatus Status, DateTimeOffset CreatedAt, IReadOnlyList<BatchItemResponse> Items)
{
    public static BatchResponse From(BatchProgress progress) => new(
        progress.Batch.Id,
        progress.Status,
        progress.Batch.CreatedAt,
        [.. progress.Items.Select(item => new BatchItemResponse(
            ContactResponse.From(item.Contact), item.Status, item.Reason))]);
}

public static class ReactivationEndpoints
{
    private const string BatchesRoute = "/batches";

    public static void MapReactivationEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/reactivation");

        group.MapGet("/candidates", ListAsync);
        group.MapGet("/template", GetTemplateAsync);
        group.MapPost(BatchesRoute, StartAsync);
        group.MapGet($"{BatchesRoute}/latest", GetLatestAsync);
    }

    private static async Task<Results<Ok<ReactivationTemplateResponse>, ProblemHttpResult>> GetTemplateAsync(
        ClaimsPrincipal user, ReactivationBatchService service, CancellationToken cancellationToken)
    {
        var template = await service.FindTemplateAsync(user.GetBrokerId(), cancellationToken);

        return template.Body is { } body
            ? TypedResults.Ok(new ReactivationTemplateResponse(body))
            : TypedResults.Problem(
                title: "Ainda não dá para enviar mensagens aos clientes antigos.",
                detail: template.Obstacle,
                statusCode: StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> StartAsync(
        BatchCreateRequest request, ClaimsPrincipal user, ReactivationBatchService service, CancellationToken cancellationToken)
    {
        var result = await service.StartAsync(
            user.GetBrokerId(), request.ContactIds!, request.TemplateBody!, cancellationToken);

        return result switch
        {
            StartBatchResult.Started started => TypedResults.Accepted(
                $"/api/reactivation{BatchesRoute}/latest", new BatchStartedResponse(started.Batch.Id)),
            StartBatchResult.Refused refused => TypedResults.Problem(
                title: "O lote não começou, e ninguém recebeu mensagem.",
                detail: refused.Reason,
                statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?> { ["contactIds"] = refused.ContactIds }),
            _ => throw new UnreachableException(),
        };
    }

    /// <summary>Sem conteúdo quando nenhum lote foi iniciado.</summary>
    private static async Task<Results<Ok<BatchResponse>, NoContent>> GetLatestAsync(
        ClaimsPrincipal user, IReactivationRepository repository, CancellationToken cancellationToken) =>
        await repository.FindLatestBatchAsync(user.GetBrokerId(), cancellationToken) is { } progress
            ? TypedResults.Ok(BatchResponse.From(progress))
            : TypedResults.NoContent();

    private static async Task<Ok<CandidatePageResponse>> ListAsync(
        ClaimsPrincipal user,
        ReactivationService service,
        CancellationToken cancellationToken,
        [AllowedValues(null, ConsentStatus.Granted, ConsentStatus.Unknown, ErrorMessage = "Escolha com ou sem aceite.")]
        ConsentStatus? consent = null,
        Guid? cursor = null,
        [Range(1, 100, ErrorMessage = "Peça de 1 a 100 clientes.")] int limit = 30)
    {
        var page = await service.ListCandidatesAsync(
            user.GetBrokerId(), new CandidateFilter(consent, cursor), limit, cancellationToken);

        return TypedResults.Ok(new CandidatePageResponse([.. page.Items.Select(CandidateResponse.From)], page.NextCursor));
    }
}
