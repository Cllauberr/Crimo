using System.Security.Claims;
using Crimo.Api.Auth;
using Crimo.Application.Knowledge;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Crimo.Api.Knowledge;

public static class KnowledgeEndpoints
{
    private const string PropertiesRoute = "/api/properties";
    private const string FaqsRoute = "/api/faqs";

    public static void MapKnowledgeEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet(PropertiesRoute, ListPropertiesAsync);
        routes.MapPost(PropertiesRoute, CreatePropertyAsync);
        routes.MapPut(PropertiesRoute + "/{propertyId:guid}", UpdatePropertyAsync);
        routes.MapGet(FaqsRoute, ListFaqsAsync);
        routes.MapPost(FaqsRoute, CreateFaqAsync);
        routes.MapPut(FaqsRoute + "/{faqId:guid}", UpdateFaqAsync);
    }

    private static async Task<Ok<PropertyListResponse>> ListPropertiesAsync(
        ClaimsPrincipal user, IKnowledgeRepository knowledge, CancellationToken cancellationToken)
    {
        var properties = await knowledge.ListPropertiesAsync(user.GetBrokerId(), cancellationToken);
        return TypedResults.Ok(new PropertyListResponse([.. properties.Select(PropertyResponse.From)]));
    }

    private static async Task<Created<PropertyResponse>> CreatePropertyAsync(
        PropertyRequest request, ClaimsPrincipal user, KnowledgeService service, CancellationToken cancellationToken)
    {
        var property = await service.CreatePropertyAsync(user.GetBrokerId(), request.ToDetails(), cancellationToken);
        return TypedResults.Created($"{PropertiesRoute}/{property.Id}", PropertyResponse.From(property));
    }

    private static async Task<Results<Ok<PropertyResponse>, NotFound>> UpdatePropertyAsync(
        Guid propertyId,
        PropertyRequest request,
        ClaimsPrincipal user,
        KnowledgeService service,
        CancellationToken cancellationToken)
    {
        var property = await service.UpdatePropertyAsync(
            user.GetBrokerId(), propertyId, request.ToDetails(), cancellationToken);

        return property is null ? TypedResults.NotFound() : TypedResults.Ok(PropertyResponse.From(property));
    }

    private static async Task<Ok<FaqListResponse>> ListFaqsAsync(
        ClaimsPrincipal user, IKnowledgeRepository knowledge, CancellationToken cancellationToken)
    {
        var faqs = await knowledge.ListFaqsAsync(user.GetBrokerId(), cancellationToken);
        return TypedResults.Ok(new FaqListResponse([.. faqs.Select(FaqResponse.From)]));
    }

    private static async Task<Created<FaqResponse>> CreateFaqAsync(
        FaqRequest request, ClaimsPrincipal user, KnowledgeService service, CancellationToken cancellationToken)
    {
        var faq = await service.CreateFaqAsync(
            user.GetBrokerId(), request.Question!, request.Answer!, request.IsActive!.Value, cancellationToken);

        return TypedResults.Created($"{FaqsRoute}/{faq.Id}", FaqResponse.From(faq));
    }

    private static async Task<Results<Ok<FaqResponse>, NotFound>> UpdateFaqAsync(
        Guid faqId,
        FaqRequest request,
        ClaimsPrincipal user,
        KnowledgeService service,
        CancellationToken cancellationToken)
    {
        var faq = await service.UpdateFaqAsync(
            user.GetBrokerId(),
            faqId,
            request.Question!,
            request.Answer!,
            request.IsActive!.Value,
            cancellationToken);

        return faq is null ? TypedResults.NotFound() : TypedResults.Ok(FaqResponse.From(faq));
    }
}
