using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Application.Conversations;
using Crimo.Infrastructure.Persistence;
using Crimo.IntegrationTests.Auth;
using Xunit;

namespace Crimo.IntegrationTests.Conversations;

public class WebhookTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string Maria = "5588999990001";

    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task First_message_creates_the_contact_the_action_and_the_history()
    {
        var (broker, client) = await OpenAsync();
        var sentAt = Now.AddMinutes(-5);

        using var response = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            broker.PhoneNumberId,
            [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Oi, tem casa?", sentAt, Maria)],
            [WhatsAppEvents.Profile("Maria Exemplo", Maria)]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var contact = Assert.Single(await ContactsAsync(client));
        Assert.Equal("Maria Exemplo", contact.GetProperty("name").GetString());
        Assert.Equal("+5588999990001", contact.GetProperty("phone").GetString());
        Assert.Equal("WhatsApp", contact.GetProperty("source").GetString());
        Assert.Equal("New", contact.GetProperty("stage").GetString());
        Assert.Equal(sentAt, contact.GetProperty("lastMessageAt").GetDateTimeOffset());

        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/contacts/{IdOf(contact)}", CancellationToken);
        Assert.Single(detail.GetProperty("nextActions").EnumerateArray());
        Assert.Equal("Ai", detail.GetProperty("conversation").GetProperty("control").GetString());
        Assert.Equal(sentAt.AddHours(24), detail.GetProperty("conversation").GetProperty("windowClosesAt").GetDateTimeOffset());

        var message = Assert.Single(await MessagesAsync(client, contact));
        Assert.Equal(
            ("Contact", "Text", "Oi, tem casa?", "Received", sentAt),
            (message.GetProperty("author").GetString(),
                message.GetProperty("type").GetString(),
                message.GetProperty("body").GetString(),
                message.GetProperty("status").GetString(),
                message.GetProperty("sentAt").GetDateTimeOffset()));
    }

    [Fact]
    public async Task Repeated_and_simultaneous_events_count_once()
    {
        var (broker, client) = await OpenAsync();
        var change = WhatsAppEvents.Change(
            broker.PhoneNumberId, [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Oi", Now, Maria)]);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => WhatsAppEvents.SendAsync(client, change)));
        using var later = await WhatsAppEvents.SendAsync(client, change);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(HttpStatusCode.OK, later.StatusCode);
        var message = Assert.Single(await MessagesAsync(client, Assert.Single(await ContactsAsync(client))));

        // Um trabalho por mensagem, só com identificadores.
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CrimoDbContext>();
        var messageId = IdOf(message);
        var conversationId = (await context.Messages.SingleAsync(item => item.Id == messageId, CancellationToken)).ConversationId;
        var jobs = await context.Jobs
            .Where(job => job.Type == AnswerConversationJob.Type
                && EF.Functions.JsonContains(job.Payload, $$"""{"messageId":"{{messageId}}"}"""))
            .ToListAsync(CancellationToken);
        Assert.Equal(
            new AnswerConversationJob(conversationId, messageId),
            JsonSerializer.Deserialize<AnswerConversationJob>(Assert.Single(jobs).Payload, JsonSerializerOptions.Web));
    }

    [Fact]
    public async Task Different_messages_at_the_same_time_share_the_contact()
    {
        var (broker, client) = await OpenAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(number => WhatsAppEvents.SendAsync(
            client,
            WhatsAppEvents.Change(broker.PhoneNumberId, [WhatsAppEvents.Text(WhatsAppEvents.NewId(), $"{number}", Now, Maria)]))));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(6, (await MessagesAsync(client, Assert.Single(await ContactsAsync(client)))).Count);
    }

    [Fact]
    public async Task Late_message_enters_in_order_and_does_not_shorten_the_window()
    {
        var (broker, client) = await OpenAsync();

        foreach (var (body, minutes) in new[] { ("segunda", -10), ("primeira", -20), ("terceira", -5) })
        {
            using var response = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
                broker.PhoneNumberId, [WhatsAppEvents.Text(WhatsAppEvents.NewId(), body, Now.AddMinutes(minutes), Maria)]));
        }

        using var late = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            broker.PhoneNumberId, [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "zero", Now.AddMinutes(-30), Maria)]));

        var contact = Assert.Single(await ContactsAsync(client));
        Assert.Equal(["terceira", "segunda", "primeira", "zero"], (await MessagesAsync(client, contact)).Select(BodyOf));
        Assert.Equal(Now.AddMinutes(-5), contact.GetProperty("lastMessageAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Contact_registered_by_the_broker_keeps_name_and_gets_the_messages()
    {
        var (broker, client) = await OpenAsync();
        using var created = await client.PostAsJsonAsync(
            "/api/contacts", new { name = "Maria do Centro", phone = "(88) 99999-0001" }, CancellationToken);

        // O WhatsApp ainda manda celular antigo sem o nono dígito.
        using var response = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            broker.PhoneNumberId,
            [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Oi", Now, "558899990001")],
            [WhatsAppEvents.Profile("Mari", "558899990001")]));

        var contact = Assert.Single(await ContactsAsync(client));
        Assert.Equal("Maria do Centro", contact.GetProperty("name").GetString());
        Assert.Single(await MessagesAsync(client, contact));
    }

    [Fact]
    public async Task Person_without_a_phone_is_recognized_and_completed_later()
    {
        var (broker, client) = await OpenAsync();
        const string userId = "BR.13491208655302741918";

        using var hidden = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            broker.PhoneNumberId,
            [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Oi", Now.AddMinutes(-2), userId: userId)],
            [WhatsAppEvents.Profile("Maria Exemplo", userId: userId)]));
        Assert.Equal(JsonValueKind.Null, Assert.Single(await ContactsAsync(client)).GetProperty("phone").ValueKind);

        using var shown = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            broker.PhoneNumberId,
            [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Sou eu", Now.AddMinutes(-1), Maria, userId)]));
        using var hiddenAgain = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            broker.PhoneNumberId, [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "De novo", Now, userId: userId)]));

        var contact = Assert.Single(await ContactsAsync(client));
        Assert.Equal("+5588999990001", contact.GetProperty("phone").GetString());
        Assert.Equal(["De novo", "Sou eu", "Oi"], (await MessagesAsync(client, contact)).Select(BodyOf));
    }

    [Fact]
    public async Task Phone_of_another_contact_does_not_block_the_message()
    {
        var (broker, client) = await OpenAsync();
        const string userId = "BR.1";
        using var hidden = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            broker.PhoneNumberId, [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Oi", Now, userId: userId)]));
        using var created = await client.PostAsJsonAsync(
            "/api/contacts", new { name = "Maria", phone = "(88) 99999-0001" }, CancellationToken);

        using var response = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            broker.PhoneNumberId, [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Sou eu", Now, Maria, userId)]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var contacts = await ContactsAsync(client);
        Assert.Equal(2, contacts.Count);
        var withoutPhone = Assert.Single(contacts, contact => contact.GetProperty("phone").ValueKind == JsonValueKind.Null);
        Assert.Equal(2, (await MessagesAsync(client, withoutPhone)).Count);
    }

    [Fact]
    public async Task Each_kind_of_message_is_kept_and_a_broken_one_does_not_block_the_rest()
    {
        var (broker, client) = await OpenAsync();
        var timestamp = Now.ToUnixTimeSeconds().ToString();
        string Id() => WhatsAppEvents.NewId();

        using var response = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(broker.PhoneNumberId,
        [
            new { from = Maria, id = Id(), timestamp, type = "audio", audio = new { id = "1" } },
            new { from = Maria, id = Id(), timestamp, type = "image", image = new { id = "1", caption = "A frente" } },
            new { from = Maria, id = Id(), timestamp, type = "document", document = new { id = "1", filename = "planta.pdf" } },
            new { from = Maria, id = Id(), timestamp, type = "button", button = new { text = "Quero" } },
            new { from = Maria, id = Id(), timestamp, type = "interactive", interactive = new { button_reply = new { id = "1", title = "Sim" } } },
            new { from = Maria, id = Id(), timestamp, type = "location", location = new { latitude = 1 } },
            new { from = Maria, id = Id(), timestamp, type = "reaction", reaction = new { emoji = "x" } },
            new { from = Maria, timestamp, type = "text", text = new { body = "sem identificador" } },
            new { id = Id(), timestamp, type = "text", text = new { body = "sem remetente" } },
            new { from = Maria, id = Id(), timestamp = "ontem", type = "text", text = "formato errado" },
            "nem objeto é",
            new { from = Maria, id = new string('x', 10_000), timestamp, type = "text", text = new { body = "identificador gigante" } },
            new { from = Maria, id = Id(), timestamp, type = "text", text = new { body = "nulo\0 no meio" } },
        ]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var messages = await MessagesAsync(client, Assert.Single(await ContactsAsync(client)));
        Assert.Equal(
            [
                ("Audio", null), ("Document", "planta.pdf"), ("Image", "A frente"), ("Text", null),
                ("Text", "Quero"), ("Text", "Sim"), ("Text", "nulo no meio"), ("Unsupported", null),
            ],
            messages
                .Select(message => (message.GetProperty("type").GetString()!, BodyOf(message)))
                .OrderBy(item => item.Item1, StringComparer.Ordinal)
                .ThenBy(item => item.Item2, StringComparer.Ordinal));
    }

    [Fact]
    public async Task Profile_name_is_cleaned_and_clock_ahead_does_not_extend_the_window()
    {
        var (broker, client) = await OpenAsync();
        var before = DateTimeOffset.UtcNow;

        using var response = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            broker.PhoneNumberId,
            [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Oi", Now.AddYears(5), Maria)],
            [WhatsAppEvents.Profile($"\u0007Maria {string.Concat(Enumerable.Repeat("🏠", 150))}", Maria)]));

        var contact = Assert.Single(await ContactsAsync(client));
        var name = contact.GetProperty("name").GetString()!;
        Assert.StartsWith("Maria 🏠", name);
        Assert.EndsWith("🏠", name);
        Assert.InRange(name.Length, 199, 200);
        Assert.InRange(contact.GetProperty("lastMessageAt").GetDateTimeOffset(), before.AddSeconds(-1), DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Unknown_number_in_the_event_does_not_block_the_other()
    {
        var (broker, client) = await OpenAsync();

        using var response = await WhatsAppEvents.SendAsync(
            client,
            WhatsAppEvents.Change("numero-de-ninguem", [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Oi", Now, Maria)]),
            WhatsAppEvents.Change(broker.PhoneNumberId, [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Oi", Now, Maria)]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(await ContactsAsync(client));
    }

    [Fact]
    public async Task Same_phone_belongs_to_each_broker_separately()
    {
        var (firstBroker, first) = await OpenAsync();
        var (_, second) = await OpenAsync();
        using var response = await WhatsAppEvents.SendAsync(first, WhatsAppEvents.Change(
            firstBroker.PhoneNumberId, [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Oi", Now, Maria)]));
        var contact = Assert.Single(await ContactsAsync(first));

        using var messages = await second.GetAsync($"/api/contacts/{IdOf(contact)}/messages", CancellationToken);

        Assert.Empty(await ContactsAsync(second));
        Assert.Equal(HttpStatusCode.NotFound, messages.StatusCode);
    }

    [Fact]
    public async Task History_comes_in_pages_without_skipping_messages_of_the_same_second()
    {
        var (broker, client) = await OpenAsync();
        var sent = Enumerable.Range(0, 7).Select(number => $"{number}").ToArray();
        using var response = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            broker.PhoneNumberId, [.. sent.Select(body => WhatsAppEvents.Text(WhatsAppEvents.NewId(), body, Now, Maria))]));
        var path = $"/api/contacts/{IdOf(Assert.Single(await ContactsAsync(client)))}/messages?limit=3";

        var read = new List<string?>();
        string? cursor = null;
        do
        {
            var page = await client.GetFromJsonAsync<JsonElement>(cursor is null ? path : $"{path}&cursor={cursor}", CancellationToken);
            read.AddRange(page.GetProperty("items").EnumerateArray().Select(BodyOf));
            cursor = page.GetProperty("nextCursor").GetString();
        }
        while (cursor is not null);

        Assert.Equal(sent.Reverse(), read);
    }

    [Theory]
    [InlineData("sha256=0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("")]
    [InlineData("sha256=")]
    [InlineData("não é assinatura")]
    public async Task Event_without_a_valid_signature_is_refused(string signature)
    {
        var (broker, client) = await OpenAsync();
        var body = JsonSerializer.Serialize(new
        {
            entry = new[] { new { changes = new[] { WhatsAppEvents.Change(broker.PhoneNumberId, [WhatsAppEvents.Text("x", "Oi", Now, Maria)]) } } },
        });

        using var response = await WhatsAppEvents.SendRawAsync(client, body, signature);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(await ContactsAsync(client));
    }

    [Theory]
    [InlineData("{", HttpStatusCode.BadRequest)]
    [InlineData("", HttpStatusCode.BadRequest)]
    [InlineData("[]", HttpStatusCode.OK)]
    [InlineData("""{"entry":{"changes":1}}""", HttpStatusCode.OK)]
    [InlineData("""{"entry":[{"changes":[{"field":"messages","value":{"metadata":{"phone_number_id":"\ud800"},"messages":[null]}}]}]}""", HttpStatusCode.OK)]
    public async Task Strange_bodies_never_break_the_server(string body, HttpStatusCode expected)
    {
        using var client = factory.CreateClient();

        using var response = await WhatsAppEvents.SendRawAsync(client, body);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(CrimoApiFactory.WhatsAppVerifyToken, "subscribe", HttpStatusCode.OK)]
    [InlineData("outro", "subscribe", HttpStatusCode.Forbidden)]
    [InlineData("", "subscribe", HttpStatusCode.Forbidden)]
    [InlineData(CrimoApiFactory.WhatsAppVerifyToken, "outro", HttpStatusCode.Forbidden)]
    public async Task Address_is_verified_with_the_token(string token, string mode, HttpStatusCode expected)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            $"{WhatsAppEvents.Route}?hub.mode={mode}&hub.challenge=1158201444&hub.verify_token={Uri.EscapeDataString(token)}",
            CancellationToken);

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.OK)
        {
            Assert.Equal("1158201444", await response.Content.ReadAsStringAsync(CancellationToken));
            Assert.Equal("text/plain", response.Content.Headers.ContentType!.MediaType);
        }
    }

    [Fact]
    public async Task Nothing_is_accepted_while_whatsapp_is_not_configured()
    {
        await using var unconfigured = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("WhatsApp:AppSecret", "");
            builder.UseSetting("WhatsApp:VerifyToken", "");
        });
        using var client = unconfigured.CreateClient();

        using var received = await WhatsAppEvents.SendRawAsync(client, "{}", Infrastructure.WhatsApp.WebhookSignature.Create("{}"u8, ""));
        using var verified = await client.GetAsync($"{WhatsAppEvents.Route}?hub.mode=subscribe&hub.verify_token=", CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, received.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, verified.StatusCode);
    }

    [Fact]
    public async Task Name_phone_and_text_never_reach_the_logs()
    {
        using var logs = new LogCollector();
        await using var loggedFactory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var broker = await TestBroker.CreateAsync(loggedFactory.Services);
        using var client = loggedFactory.CreateClient();
        object[] messages = [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "renda de zilhoes", Now, "5588977770002")];
        object[] contacts = [WhatsAppEvents.Profile("Zuleica Exemplo", "5588977770002")];

        using var known = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(broker.PhoneNumberId, messages, contacts));
        using var unknown = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change("numero-de-ninguem", messages, contacts));

        Assert.Contains(logs.Entries, entry => entry.Contains("não é de nenhum corretor"));
        Assert.DoesNotContain(logs.Entries, entry =>
            entry.Contains("zuleica", StringComparison.OrdinalIgnoreCase)
            || entry.Contains("77770002")
            || entry.Contains("zilhoes"));
    }

    [Fact]
    public async Task Discarded_messages_are_counted_in_the_log()
    {
        using var logs = new LogCollector();
        await using var loggedFactory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        using var client = loggedFactory.CreateClient();
        var timestamp = Now.ToUnixTimeSeconds().ToString();

        using var response = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change("numero-de-ninguem",
        [
            WhatsAppEvents.Text(WhatsAppEvents.NewId(), "número curto demais", Now, "290123"),
            new { from = Maria, timestamp, type = "text" },
            new { from = Maria, id = "1", timestamp, type = "reaction" },
        ]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(logs.Entries, entry => entry.Contains("2 mensagens do WhatsApp não puderam ser guardadas"));
        Assert.DoesNotContain(logs.Entries, entry => entry.Contains("290123"));
    }

    [Fact]
    public async Task Broken_field_name_does_not_block_the_other_messages()
    {
        var (broker, client) = await OpenAsync();
        var good = JsonSerializer.Serialize(WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Oi", Now, Maria));
        var change = JsonSerializer.Serialize(WhatsAppEvents.Change(broker.PhoneNumberId, []))
            .Replace("\"messages\":[]", "\"messages\":[{\"\\ud800\":1}," + good + "]");

        using var response = await WhatsAppEvents.SendRawAsync(client, $$"""{"entry":[{"changes":[{{change}}]}]}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(await MessagesAsync(client, Assert.Single(await ContactsAsync(client))));
    }

    private async Task<(TestBroker Broker, HttpClient Client)> OpenAsync()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        return (broker, await broker.OpenSessionAsync(factory.CreateClient()));
    }

    private static async Task<List<JsonElement>> ContactsAsync(HttpClient client) => await ItemsAsync(client, "/api/contacts");

    private static async Task<List<JsonElement>> MessagesAsync(HttpClient client, JsonElement contact) =>
        await ItemsAsync(client, $"/api/contacts/{IdOf(contact)}/messages");

    private static async Task<List<JsonElement>> ItemsAsync(HttpClient client, string path) =>
        [.. (await client.GetFromJsonAsync<JsonElement>(path, CancellationToken)).GetProperty("items").EnumerateArray()];

    private static Guid IdOf(JsonElement contact) => contact.GetProperty("id").GetGuid();

    private static string? BodyOf(JsonElement message) => message.GetProperty("body").GetString();
}
