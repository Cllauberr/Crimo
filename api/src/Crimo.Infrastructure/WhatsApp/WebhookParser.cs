using System.Globalization;
using System.Text.Json;
using Crimo.Application.Conversations;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;

namespace Crimo.Infrastructure.WhatsApp;

/// <summary>As mensagens lidas, quantas não puderam ser guardadas e os avisos de entrega.</summary>
public record ParsedWebhook(
    IReadOnlyList<IncomingBatch> Batches, int DiscardedCount, IReadOnlyList<DeliveryUpdate> Deliveries);

/// <summary>
/// Lê os eventos no formato da Meta (documentação consultada em 27 de dezembro de 2026). O que não for
/// reconhecido é contado e deixado de lado, sem erro: recusar o lote faria a Meta reenviá-lo por até sete dias.
/// </summary>
public static class WebhookParser
{
    /// <summary>Não são mensagens: reação a uma mensagem e aviso do próprio WhatsApp.</summary>
    private static readonly string[] IgnoredTypes = ["reaction", "system"];

    /// <summary>Os da Meta têm perto de 60 caracteres. Um gigante não caberia no índice do banco.</summary>
    private const int IdMaxLength = 500;

    public static ParsedWebhook Parse(JsonElement root)
    {
        var values = (
            from entry in root.Items("entry")
            from change in entry.Items("changes")
            where change.Text("field") == "messages"
            select change.Child("value"))
            .ToList();
        var received = (
            from value in values
            from message in value.Items("messages")
            where !IgnoredTypes.Contains(message.Text("type"))
            select (PhoneNumberId: ReadId(value.Child("metadata"), "phone_number_id"), Message: ParseMessage(message, value)))
            .ToList();

        var batches = received
            .Where(item => item is { PhoneNumberId: not null, Message: not null })
            .GroupBy(item => item.PhoneNumberId!, item => item.Message!)
            .Select(group => new IncomingBatch(group.Key, [.. group]))
            .ToList();

        return new ParsedWebhook(
            batches,
            received.Count - batches.Sum(batch => batch.Messages.Count),
            [.. values.SelectMany(value => value.Items("statuses")).Select(ParseDelivery).OfType<DeliveryUpdate>()]);
    }

    private static DeliveryUpdate? ParseDelivery(JsonElement delivery)
    {
        MessageStatus? status = delivery.Text("status") switch
        {
            "sent" => MessageStatus.Sent,
            "delivered" => MessageStatus.Delivered,
            // Ouvir um áudio também é ler.
            "read" or "played" => MessageStatus.Read,
            "failed" => MessageStatus.Failed,
            _ => null,
        };

        return ReadId(delivery, "id") is { } id && status is { } known ? new DeliveryUpdate(id, known) : null;
    }

    private static IncomingMessage? ParseMessage(JsonElement message, JsonElement value)
    {
        var id = ReadId(message, "id");
        var type = message.Text("type");
        var sender = ParseSender(message, value);

        if (id is null || type is null || sender is { UserId: null, Phone: null })
        {
            return null;
        }

        var (messageType, body) = ParseContent(message, type);
        return new IncomingMessage(id, sender, messageType, body, ParseTime(message.Text("timestamp")));
    }

    private static WhatsAppSender ParseSender(JsonElement message, JsonElement value)
    {
        var userId = ReadId(message, "from_user_id");
        var number = message.Text("from");
        var profile = value.Items("contacts")
            .FirstOrDefault(contact =>
                (userId is not null && contact.Text("user_id") == userId)
                || (number is not null && contact.Text("wa_id") == number))
            .Child("profile");

        PhoneNumber.TryParse($"+{number}", out var phone);
        return new WhatsAppSender(userId, phone, profile.Text("name") ?? profile.Text("username"));
    }

    private static (MessageType Type, string? Body) ParseContent(JsonElement message, string type)
    {
        var content = message.Child(type);

        return type switch
        {
            "text" => (MessageType.Text, content.Text("body")),
            // Toque em um botão ou em uma lista vale como a resposta escrita.
            "button" => (MessageType.Text, content.Text("text")),
            "interactive" => (
                MessageType.Text,
                content.Child("button_reply").Text("title") ?? content.Child("list_reply").Text("title")),
            "audio" => (MessageType.Audio, null),
            "image" => (MessageType.Image, content.Text("caption")),
            "video" => (MessageType.Video, content.Text("caption")),
            "document" => (MessageType.Document, content.Text("caption") ?? content.Text("filename")),
            _ => (MessageType.Unsupported, null),
        };
    }

    private static string? ReadId(JsonElement element, string name) =>
        element.Text(name) is { Length: <= IdMaxLength } id ? id : null;

    /// <summary>Segundos desde 1970, em texto.</summary>
    private static DateTimeOffset? ParseTime(string? timestamp) =>
        uint.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
}
