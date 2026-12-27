using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Crimo.Api.Auth;
using Crimo.Api.Contacts;
using Crimo.Application.Reactivation;
using Crimo.Domain.Contacts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Crimo.Api.Reactivation;

/// <param name="Obstacle">Por que não dá para enviar. Vazio quando dá.</param>
public record CandidateResponse(ContactResponse Contact, string? LastTopic, bool CanSend, string? Obstacle)
{
    public static CandidateResponse From(Candidate candidate) => new(
        ContactResponse.From(candidate.Contact), candidate.LastTopic, candidate.Obstacle is null, candidate.Obstacle);
}

public record CandidatePageResponse(IReadOnlyList<CandidateResponse> Items, Guid? NextCursor);

public static class ReactivationEndpoints
{
    public static void MapReactivationEndpoints(this IEndpointRouteBuilder routes) =>
        routes.MapGroup("/api/reactivation").MapGet("/candidates", ListAsync);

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
