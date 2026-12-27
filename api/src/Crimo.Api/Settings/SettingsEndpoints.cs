using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Crimo.Api.Auth;
using Crimo.Application.Conversations;
using Crimo.Application.Notifications;
using Crimo.Domain.Notifications;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Crimo.Api.Settings;

public record AiSettingsRequest([property: Required(ErrorMessage = "Informe se a IA fica ligada.")] bool? IsEnabled);

public record AiSettingsResponse(bool IsEnabled);

public record PushKeysRequest(
    [property: Required(ErrorMessage = "Falta a chave do aparelho.")]
    [property: RegularExpression("[A-Za-z0-9_-]{87}=?", ErrorMessage = "Chave do aparelho inválida.")]
    string? P256dh,
    [property: Required(ErrorMessage = "Falta o código do aparelho.")]
    [property: RegularExpression("[A-Za-z0-9_-]{22}(==)?", ErrorMessage = "Código do aparelho inválido.")]
    string? Auth);

public record PushSubscriptionRequest(
    [property: Required(ErrorMessage = "Falta o endereço do aparelho.")]
    [property: MaxLength(PushSubscription.EndpointMaxLength, ErrorMessage = "Endereço longo demais.")]
    [property: KnownPushEndpoint]
    string? Endpoint,
    [property: Required(ErrorMessage = "Faltam as chaves do aparelho.")] PushKeysRequest? Keys);

public sealed class KnownPushEndpointAttribute() : ValidationAttribute("Este navegador não tem avisos compatíveis.")
{
    public override bool IsValid(object? value) => value is not string text || PushSubscription.IsKnownEndpoint(text);
}

public static class SettingsEndpoints
{
    public static void MapSettingsEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/settings/ai", GetAiAsync);
        routes.MapPut("/api/settings/ai", UpdateAiAsync);
        routes.MapPost("/api/push-subscriptions", SubscribeAsync);
    }

    private static async Task<NoContent> SubscribeAsync(
        PushSubscriptionRequest request,
        ClaimsPrincipal user,
        IPushSubscriptionRepository repository,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await repository.SaveAsync(
            new PushSubscription
            {
                BrokerId = user.GetBrokerId(),
                Endpoint = request.Endpoint!,
                P256dh = request.Keys!.P256dh!,
                Auth = request.Keys.Auth!,
                CreatedAt = clock.GetUtcNow(),
            },
            cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<AiSettingsResponse>> GetAiAsync(
        ClaimsPrincipal user, IAiSettingsRepository repository, CancellationToken cancellationToken) =>
        TypedResults.Ok(new AiSettingsResponse(await repository.IsEnabledAsync(user.GetBrokerId(), cancellationToken)));

    private static async Task<Ok<AiSettingsResponse>> UpdateAiAsync(
        AiSettingsRequest request, ClaimsPrincipal user, AiSettingsService service, CancellationToken cancellationToken)
    {
        await service.SetEnabledAsync(user.GetBrokerId(), request.IsEnabled!.Value, cancellationToken);
        return TypedResults.Ok(new AiSettingsResponse(request.IsEnabled.Value));
    }
}
