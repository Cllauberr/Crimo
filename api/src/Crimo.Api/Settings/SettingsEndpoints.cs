using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Crimo.Api.Auth;
using Crimo.Application.Conversations;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Crimo.Api.Settings;

public record AiSettingsRequest([property: Required(ErrorMessage = "Informe se a IA fica ligada.")] bool? IsEnabled);

public record AiSettingsResponse(bool IsEnabled);

public static class SettingsEndpoints
{
    public static void MapSettingsEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/settings/ai", GetAiAsync);
        routes.MapPut("/api/settings/ai", UpdateAiAsync);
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
