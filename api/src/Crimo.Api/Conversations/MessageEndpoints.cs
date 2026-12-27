using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Crimo.Api.Auth;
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

public static class MessageEndpoints
{
    public static void MapMessageEndpoints(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/api/contacts/{contactId:guid}/messages", ListAsync);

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
