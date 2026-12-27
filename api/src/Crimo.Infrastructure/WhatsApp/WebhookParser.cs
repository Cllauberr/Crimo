using System.Globalization;
using System.Text.Json;
using Crimo.Application.Conversations;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;

namespace Crimo.Infrastructure.WhatsApp;

/// <summary>
/// Lê os eventos no formato da Meta (documentação consultada em 27 de dezembro de 2026). O que não for
/// reconhecido é ignorado sem erro: recusar o lote faria a Meta reenviá-lo por até sete dias.
/// </summary>
public static class WebhookParser
{
    /// <summary>Não são mensagens: reação a uma mensagem e aviso do próprio WhatsApp.</summary>
    private static readonly string[] IgnoredTypes = ["reaction", "system"];

    public static IReadOnlyList<IncomingBatch> Parse(JsonElement root) =>
    [
        .. from entry in root.Items("entry")
           from change in entry.Items("changes")
           where change.Text("field") == "messages"
           let value = change.Child("value")
           let phoneNumberId = value.Child("metadata").Text("phone_number_id")
           where phoneNumberId is not null
           let messages = value.Items("messages").Select(message => ParseMessage(message, value)).OfType<IncomingMessage>().ToList()
           where messages.Count > 0
           select new IncomingBatch(phoneNumberId, messages),
    ];

    private static IncomingMessage? ParseMessage(JsonElement message, JsonElement value)
    {
        var id = message.Text("id");
        var type = message.Text("type");
        var sender = ParseSender(message, value);

        if (id is null || type is null || IgnoredTypes.Contains(type) || sender is { UserId: null, Phone: null })
        {
            return null;
        }

        var (messageType, body) = ParseContent(message, type);
        return new IncomingMessage(id, sender, messageType, body, ParseTime(message.Text("timestamp")));
    }

    private static WhatsAppSender ParseSender(JsonElement message, JsonElement value)
    {
        var userId = message.Text("from_user_id");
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

    /// <summary>Segundos desde 1970, em texto.</summary>
    private static DateTimeOffset? ParseTime(string? timestamp) =>
        uint.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
}
