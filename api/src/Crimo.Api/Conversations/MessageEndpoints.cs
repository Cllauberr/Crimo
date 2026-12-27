using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Security.Claims;
using Crimo.Api.Auth;
using Crimo.Api.Contacts;
using Crimo.Application.Contacts;
using Crimo.Application.Conversations;
using Crimo.Domain.Conversations;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Crimo.Api.Conversations;

public record MessageResponse(
    Guid Id, MessageAuthor Author, MessageType Type, string? Body, MessageStatus Status, DateTimeOffset SentAt)
{
    public static MessageResponse From(Message message) =>
        new(message.Id, message.Author, message.Type, message.Body, message.Status, message.SentAt);
}

public record MessagePageResponse(IReadOnlyList<MessageResponse> Items, Guid? NextCursor);

public record MessageSendRequest(
    [property: Required(ErrorMessage = "Escreva a mensagem.")]
    [property: MaxLength(MessageSendRequest.BodyMaxLength, ErrorMessage = "Mensagem longa demais.")]
    [property: PlainText(allowLineBreaks: true)]
    string? Body)
{
    /// <summary>Limite do WhatsApp para texto.</summary>
    public const int BodyMaxLength = 4096;
}

public record ControlChangeRequest(
    [property: AllowedValues(ConversationControl.Ai, ConversationControl.Broker, ErrorMessage = "Informe quem fica com a conversa.")]
    ConversationControl? Control);

public static class MessageEndpoints
{
    public static void MapMessageEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/contacts/{contactId:guid}/messages", ListAsync);
        routes.MapPost("/api/contacts/{contactId:guid}/messages", SendAsync);
        routes.MapPut("/api/contacts/{contactId:guid}/control", ChangeControlAsync);
    }

    private static async Task<IResult> SendAsync(
        Guid contactId,
        MessageSendRequest request,
        ClaimsPrincipal user,
        BrokerConversationService service,
        CancellationToken cancellationToken) =>
        ToResponse(await service.SendAsync(user.GetBrokerId(), contactId, request.Body!.Trim(), cancellationToken));

    private static async Task<IResult> ChangeControlAsync(
        Guid contactId,
        ControlChangeRequest request,
        ClaimsPrincipal user,
        BrokerConversationService service,
        CancellationToken cancellationToken) =>
        ToResponse(await service.ChangeControlAsync(
            user.GetBrokerId(), contactId, giveToAi: request.Control == ConversationControl.Ai, cancellationToken));

    private static IResult ToResponse(BrokerActionResult result) => result switch
    {
        BrokerActionResult.MessageQueued queued => TypedResults.Accepted((string?)null, MessageResponse.From(queued.Message)),
        BrokerActionResult.ControlChanged changed => TypedResults.Ok(
            ConversationResponse.From(changed.Conversation, changed.OpenHandoff)),
        BrokerActionResult.NotFound => TypedResults.NotFound(),
        BrokerActionResult.NoConversation => TypedResults.Problem(
            title: "Este cliente ainda não escreveu.",
            detail: "A conversa começa quando ele mandar a primeira mensagem.",
            statusCode: StatusCodes.Status409Conflict),
        BrokerActionResult.WindowClosed => TypedResults.Problem(
            title: "Passaram 24 horas da última mensagem do cliente.",
            detail: "O WhatsApp só permite texto livre dentro desse prazo.",
            statusCode: StatusCodes.Status409Conflict),
        _ => throw new UnreachableException(),
    };

    private static async Task<Results<Ok<MessagePageResponse>, NotFound>> ListAsync(
        Guid contactId,
        ClaimsPrincipal user,
        IContactRepository contacts,
        ConversationService service,
        CancellationToken cancellationToken,
        Guid? cursor = null,
        [Range(1, 100, ErrorMessage = "Peça de 1 a 100 mensagens.")] int limit = 30)
    {
        if (await contacts.FindAsync(user.GetBrokerId(), contactId, cancellationToken) is null)
        {
            return TypedResults.NotFound();
        }

        var page = await service.ListMessagesAsync(contactId, cursor, limit, cancellationToken);
        return TypedResults.Ok(new MessagePageResponse([.. page.Items.Select(MessageResponse.From)], page.NextCursor));
    }
}
