using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Crimo.Infrastructure.WhatsApp;
using Xunit;

namespace Crimo.IntegrationTests.Conversations;

/// <summary>Monta eventos fictícios no formato da Meta.</summary>
internal static class WhatsAppEvents
{
    public const string Route = "/webhooks/whatsapp";

    public static string NewId() => $"wamid.{Guid.NewGuid():N}";

    public static object Text(string id, string body, DateTimeOffset sentAt, string? from = null, string? userId = null) => new
    {
        from,
        from_user_id = userId,
        id,
        timestamp = sentAt.ToUnixTimeSeconds().ToString(),
        type = "text",
        text = new { body },
    };

    public static object Change(string phoneNumberId, object[] messages, object[]? contacts = null) => new
    {
        field = "messages",
        value = new
        {
            messaging_product = "whatsapp",
            metadata = new { display_phone_number = "558800000000", phone_number_id = phoneNumberId },
            contacts = contacts ?? [],
            messages,
        },
    };

    public static object Profile(string name, string? from = null, string? userId = null) =>
        new { profile = new { name }, wa_id = from, user_id = userId };

    public static Task<HttpResponseMessage> SendAsync(HttpClient client, params object[] changes) =>
        SendRawAsync(client, JsonSerializer.Serialize(new
        {
            @object = "whatsapp_business_account",
            entry = new[] { new { id = "conta-ficticia", changes } },
        }));

    public static async Task<HttpResponseMessage> SendRawAsync(HttpClient client, string body, string? signature = null)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        using var request = new HttpRequestMessage(HttpMethod.Post, Route) { Content = new ByteArrayContent(bytes) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.TryAddWithoutValidation(
            "X-Hub-Signature-256", signature ?? WebhookSignature.Create(bytes, CrimoApiFactory.WhatsAppSecret));
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
