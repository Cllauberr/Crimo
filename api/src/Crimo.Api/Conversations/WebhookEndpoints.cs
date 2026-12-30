using System.Text.Json;
using Crimo.Application.Conversations;
using Crimo.Infrastructure.WhatsApp;
using Microsoft.AspNetCore.Mvc;

namespace Crimo.Api.Conversations;

/// <summary>Eventos do WhatsApp (RF-001). A Meta só considera entregue o que recebe 200; o resto ela reenvia.</summary>
public static partial class WebhookEndpoints
{
    public const string Route = "/webhooks/whatsapp";
    public const string SignatureHeader = "X-Hub-Signature-256";
    public const string AppSecretSetting = "WhatsApp:AppSecret";

    /// <summary>A Meta envia até 3 MB por evento.</summary>
    private const int MaxBodySize = 4 * 1024 * 1024;

    public static void MapWebhookEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup(Route).AllowAnonymous();

        group.MapGet("/", Verify);
        group.MapPost("/", ReceiveAsync).WithMetadata(new RequestSizeLimitAttribute(MaxBodySize));
    }

    private static IResult Verify(
        IConfiguration configuration,
        [FromQuery(Name = "hub.mode")] string? mode = null,
        [FromQuery(Name = "hub.verify_token")] string? token = null,
        [FromQuery(Name = "hub.challenge")] string? challenge = null) =>
        mode == "subscribe" && WebhookSignature.AreEqual(token, configuration["WhatsApp:VerifyToken"])
            ? TypedResults.Text(challenge)
            : TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);

    private static async Task<IResult> ReceiveAsync(
        HttpRequest request,
        IConfiguration configuration,
        ConversationService service,
        ILogger<ConversationService> logger,
        CancellationToken cancellationToken)
    {
        using var body = new MemoryStream();

        try
        {
            await request.Body.CopyToAsync(body, cancellationToken);
        }
        catch (BadHttpRequestException exception)
        {
            return TypedResults.Problem(statusCode: exception.StatusCode);
        }

        var content = body.GetBuffer().AsMemory(0, (int)body.Length);

        if (!WebhookSignature.IsValid(
            content.Span, request.Headers[SignatureHeader], configuration[AppSecretSetting]))
        {
            return TypedResults.Problem(title: "Assinatura inválida.", statusCode: StatusCodes.Status401Unauthorized);
        }

        ParsedWebhook webhook;

        try
        {
            using var json = JsonDocument.Parse(content);
            webhook = WebhookParser.Parse(json.RootElement);
        }
        catch (JsonException)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest);
        }

        if (webhook.DiscardedCount > 0)
        {
            LogDiscarded(logger, webhook.DiscardedCount);
        }

        foreach (var batch in webhook.Batches)
        {
            if (await service.ReceiveAsync(batch, cancellationToken) == ReceiveResult.UnknownNumber)
            {
                LogUnknownNumber(logger, batch.Messages.Count);
            }
        }

        await service.UpdateDeliveriesAsync(webhook.Deliveries, cancellationToken);
        return TypedResults.Ok();
    }

    [LoggerMessage(LogLevel.Error, "{Count} mensagens do WhatsApp não puderam ser guardadas: falta o remetente ou outro dado essencial.")]
    private static partial void LogDiscarded(ILogger logger, int count);

    [LoggerMessage(LogLevel.Error, "{Count} mensagens chegaram a um número do WhatsApp que não é de nenhum corretor.")]
    private static partial void LogUnknownNumber(ILogger logger, int count);
}
