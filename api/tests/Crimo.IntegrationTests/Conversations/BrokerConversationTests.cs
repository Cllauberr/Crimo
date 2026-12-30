using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Application.Conversations;
using Crimo.Application.Jobs;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Conversations;

/// <summary>O corretor responde, assume, devolve e desliga a IA (RF-006, RF-007 e MC-16).</summary>
public sealed class BrokerConversationTests(CrimoApiFactory factory) : ConversationTestBase(factory)
{
    private const string AskHuman = "quero falar com o corretor";

    [Fact]
    public async Task Broker_answers_takes_over_and_closes_the_handoff()
    {
        var job = await ReceiveAsync("vc faz por 90?");
        await RunAsync(job);
        Assert.Equal(ConversationControl.WaitingBroker, await ControlAsync(job));
        Gateway.Sent.Clear();
        using var client = await OpenSessionAsync();
        var route = await RouteAsync(job);

        using var response = await client.PostAsJsonAsync($"{route}/messages", new { body = "  Oi! Vamos conversar.\nPode ser hoje? " }, CancellationToken);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal(("Broker", "Queued"), (body.GetProperty("author").GetString(), body.GetProperty("status").GetString()));
        Assert.Equal(ConversationControl.Broker, await ControlAsync(job));
        Assert.NotNull((await HandoffAsync(job)).ResolvedAt);
        var day = await client.GetFromJsonAsync<JsonElement>("/api/day", CancellationToken);
        Assert.Equal(0, day.GetProperty("handoffs").GetArrayLength());

        await DeliverAsync(job);
        Assert.Equal("Oi! Vamos conversar.\nPode ser hoje?", Assert.Single(Gateway.Sent).Text);
        Assert.Equal(MessageStatus.Sent, (await MessagesAsync(job))[^1].Status);
    }

    [Fact]
    public async Task Broker_messages_go_out_in_order_even_after_a_failure()
    {
        var job = await ReceiveAsync("oi");
        using var client = await OpenSessionAsync();
        var route = await RouteAsync(job);
        await SendAsync(client, route, "Primeira");
        Gateway.Fails = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => DeliverAsync(job));
        Gateway.Fails = false;
        Clock.Advance(TimeSpan.FromSeconds(1));
        await SendAsync(client, route, "Segunda");

        await DeliverAsync(job);

        Assert.Equal(["Primeira", "Segunda"], Gateway.Sent.Select(sent => sent.Text));
    }

    [Fact]
    public async Task Message_that_never_leaves_appears_as_failed()
    {
        var job = await ReceiveAsync("oi");
        using var client = await OpenSessionAsync();
        await SendAsync(client, await RouteAsync(job), "Oi!");
        Gateway.Fails = true;

        await Assert.ThrowsAsync<HttpRequestException>(() => DeliverAsync(job));

        await UseSendHandlerAsync(job, (handler, payload) => handler.GiveUpAsync(payload, CancellationToken));

        Assert.Equal(MessageStatus.Failed, (await MessagesAsync(job))[^1].Status);
    }

    [Fact]
    public async Task Free_text_is_refused_after_24_hours()
    {
        var job = await ReceiveAsync("oi");
        Clock.Advance(TimeSpan.FromHours(24));
        using var client = await OpenSessionAsync();

        using var response = await client.PostAsJsonAsync(
            $"{await RouteAsync(job)}/messages", new { body = "Oi!" }, CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("24 horas", await response.Content.ReadAsStringAsync(CancellationToken));
        Assert.Single(await MessagesAsync(job));
        Assert.Equal(ConversationControl.Ai, await ControlAsync(job));
    }

    [Fact]
    public async Task Message_that_waited_past_the_window_is_not_sent()
    {
        var job = await ReceiveAsync("oi");
        Clock.Advance(TimeSpan.FromHours(23.9));
        using var client = await OpenSessionAsync();
        await SendAsync(client, await RouteAsync(job), "Oi!");
        Clock.Advance(TimeSpan.FromHours(1));

        await DeliverAsync(job);

        Assert.Empty(Gateway.Sent);
        Assert.Equal(MessageStatus.Failed, (await MessagesAsync(job))[^1].Status);
    }

    [Fact]
    public async Task Taking_over_cancels_the_answer_that_did_not_leave()
    {
        var job = await ReceiveAsync("oi");
        Gateway.Fails = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => RunAsync(job));
        Gateway.Fails = false;
        using var client = await OpenSessionAsync();

        await ChangeControlAsync(client, await RouteAsync(job), "Broker");
        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        Assert.Equal(MessageStatus.Failed, (await MessagesAsync(job))[^1].Status);
    }

    [Fact]
    public async Task AI_returns_to_answer_only_what_comes_after_the_return()
    {
        await AddPropertyAsync();
        var first = await ReceiveAsync(AskHuman);
        await RunAsync(first);
        Gateway.Sent.Clear();
        using var client = await OpenSessionAsync();
        var route = await RouteAsync(first);
        await ChangeControlAsync(client, route, "Broker");
        var handled = await ReceiveAsync("vc faz por 90?");
        await RunAsync(handled);

        Clock.Advance(TimeSpan.FromSeconds(1));
        var conversation = await ChangeControlAsync(client, route, "Ai");
        Assert.Equal("Ai", conversation.GetProperty("control").GetString());
        Assert.Equal(JsonValueKind.Null, conversation.GetProperty("openHandoff").ValueKind);
        Assert.Empty(Gateway.Sent);

        await RunAsync(await ReceiveAsync("qnto ta a casa do residencial exemplo?"));

        Assert.Contains("R$ 100.000,00", Assert.Single(Gateway.Sent).Text);
        Assert.Equal(ConversationControl.Ai, await ControlAsync(first));
        await using var context = TestDatabase.CreateContext();
        Assert.Equal(
            ["TakenOver", "ReturnedToAi"],
            await context.AuditEntries.Where(entry => entry.EntityId == first.ConversationId)
                .OrderBy(entry => entry.OccurredAt).Select(entry => entry.Action.ToString()).ToListAsync(CancellationToken));
    }

    [Fact]
    public async Task Message_that_arrived_just_before_the_return_is_still_answered()
    {
        var first = await ReceiveAsync("oi");
        using var client = await OpenSessionAsync();
        var route = await RouteAsync(first);
        await ChangeControlAsync(client, route, "Broker");
        var job = await ReceiveAsync("oi");
        Clock.Advance(TimeSpan.FromSeconds(1));
        await ChangeControlAsync(client, route, "Ai");

        await RunAsync(job);

        Assert.Single(Gateway.Sent);
    }

    [Fact]
    public async Task What_the_broker_already_answered_is_only_read()
    {
        var job = await ReceiveAsync("para de me mandar msg por favor");
        using var client = await OpenSessionAsync();
        await SendAsync(client, await RouteAsync(job), "Tudo bem, desculpe!");

        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        await using var context = TestDatabase.CreateContext();
        Assert.Equal(ConsentStatus.Revoked, (await context.Contacts.SingleAsync(item => item.BrokerId == Broker.Id, CancellationToken)).Consent);
    }

    [Fact]
    public async Task What_the_broker_answered_before_returning_is_not_answered_again()
    {
        var job = await ReceiveAsync("oi");
        using var client = await OpenSessionAsync();
        var route = await RouteAsync(job);
        await SendAsync(client, route, "Oi! Tudo bem?");
        await ChangeControlAsync(client, route, "Ai");

        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        Assert.Equal(ConversationControl.Ai, await ControlAsync(job));
    }

    [Theory]
    [InlineData("control", "{\"control\":\"WaitingBroker\"}")]
    [InlineData("control", "{\"control\":null}")]
    [InlineData("control", "{}")]
    [InlineData("messages", "{\"body\":\"   \"}")]
    [InlineData("messages", "{}")]
    [InlineData("messages", "{\"body\":\"a\\u0000b\"}")]
    [InlineData("messages", "LONGA")]
    public async Task Invalid_request_changes_nothing(string action, string json)
    {
        var job = await ReceiveAsync("oi");
        using var client = await OpenSessionAsync();
        using var content = new StringContent(
            json == "LONGA" ? JsonSerializer.Serialize(new { body = new string('a', 4097) }) : json, null, "application/json");
        var route = $"{await RouteAsync(job)}/{action}";

        using var response = action == "control"
            ? await client.PutAsync(route, content, CancellationToken)
            : await client.PostAsync(route, content, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Single(await MessagesAsync(job));
        Assert.Equal(ConversationControl.Ai, await ControlAsync(job));
    }

    [Fact]
    public async Task Another_broker_can_not_touch_the_conversation()
    {
        var job = await ReceiveAsync("oi");
        var route = await RouteAsync(job);
        using var other = await (await TestBroker.CreateAsync(Factory.Services)).OpenSessionAsync(Factory.CreateClient());

        using var message = await other.PostAsJsonAsync($"{route}/messages", new { body = "Oi" }, CancellationToken);
        using var control = await other.PutAsJsonAsync($"{route}/control", new { control = "Broker" }, CancellationToken);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (message.StatusCode, control.StatusCode));
        Assert.Single(await MessagesAsync(job));
        Assert.Equal(ConversationControl.Ai, await ControlAsync(job));
    }

    [Fact]
    public async Task Contact_who_never_wrote_has_no_conversation_to_take_over()
    {
        using var client = await OpenSessionAsync();
        using var created = await client.PostAsJsonAsync(
            "/api/contacts", new { name = "José Exemplo", phone = "88999990002" }, CancellationToken);
        created.EnsureSuccessStatusCode();
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();

        using var message = await client.PostAsJsonAsync($"/api/contacts/{id}/messages", new { body = "Oi" }, CancellationToken);
        using var control = await client.PutAsJsonAsync($"/api/contacts/{id}/control", new { control = "Broker" }, CancellationToken);

        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.Conflict), (message.StatusCode, control.StatusCode));
    }

    [Fact]
    public async Task With_the_AI_off_the_message_only_goes_to_the_day_list()
    {
        using var client = await OpenSessionAsync();
        Assert.True((await client.GetFromJsonAsync<JsonElement>("/api/settings/ai", CancellationToken)).GetProperty("isEnabled").GetBoolean());
        await TurnAiAsync(client, on: false);
        Assert.False((await client.GetFromJsonAsync<JsonElement>("/api/settings/ai", CancellationToken)).GetProperty("isEnabled").GetBoolean());
        var job = await ReceiveAsync("oi");

        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        Assert.Empty(Assistant.Requests);
        Assert.Equal(HandoffReason.AiDisabled, (await HandoffAsync(job)).Reason);
        var day = await client.GetFromJsonAsync<JsonElement>("/api/day", CancellationToken);
        Assert.Equal(1, day.GetProperty("handoffs").GetArrayLength());

        await TurnAiAsync(client, on: true);
        await ChangeControlAsync(client, await RouteAsync(job), "Ai");
        await RunAsync(await ReceiveAsync("oi"));
        Assert.Single(Gateway.Sent);
    }

    [Fact]
    public async Task Turning_the_AI_off_stops_what_it_was_writing()
    {
        using var client = await OpenSessionAsync();
        var job = await ReceiveAsync("oi");
        Assistant.BeforeReply = () => TurnAiAsync(client, on: false);

        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        Assert.Single(await MessagesAsync(job));
        Assert.Equal(HandoffReason.AiDisabled, (await HandoffAsync(job)).Reason);
    }

    [Fact]
    public async Task Turning_the_AI_off_stops_the_answer_that_did_not_leave()
    {
        using var client = await OpenSessionAsync();
        var job = await ReceiveAsync("oi");
        Gateway.Fails = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => RunAsync(job));
        Gateway.Fails = false;
        await TurnAiAsync(client, on: false);

        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        Assert.Equal(MessageStatus.Failed, (await MessagesAsync(job))[^1].Status);
        Assert.Equal(HandoffReason.AiDisabled, (await HandoffAsync(job)).Reason);
    }

    [Fact]
    public async Task Turning_the_AI_off_does_not_affect_another_broker_nor_an_incomplete_request()
    {
        using var other = await (await TestBroker.CreateAsync(Factory.Services)).OpenSessionAsync(Factory.CreateClient());
        await TurnAiAsync(other, on: false);
        using var client = await OpenSessionAsync();
        using var incomplete = await client.PutAsJsonAsync("/api/settings/ai", new { }, CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, incomplete.StatusCode);

        await RunAsync(await ReceiveAsync("oi"));

        Assert.Single(Gateway.Sent);
    }

    /// <summary>Faz só os trabalhos desta conversa: o banco de testes é dividido com as outras classes.</summary>
    private Task DeliverAsync(AnswerConversationJob job) =>
        UseSendHandlerAsync(job, (handler, payload) => handler.HandleAsync(payload, CancellationToken));

    private async Task UseSendHandlerAsync(AnswerConversationJob job, Func<IJobHandler, JsonElement, Task> use)
    {
        await using var context = TestDatabase.CreateContext();
        var payloads = (await context.Jobs.Where(item => item.Type == SendMessageJob.Type)
                .OrderBy(item => item.CreatedAt).Select(item => item.Payload).ToListAsync(CancellationToken))
            .Select(payload => JsonSerializer.Deserialize<JsonElement>(payload))
            .Where(payload => payload.GetProperty("conversationId").GetGuid() == job.ConversationId)
            .ToList();
        Assert.NotEmpty(payloads);

        foreach (var payload in payloads)
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            await use(scope.ServiceProvider.GetServices<IJobHandler>().Single(handler => handler.Type == SendMessageJob.Type), payload);
        }
    }

    private static async Task<string> RouteAsync(AnswerConversationJob job)
    {
        await using var context = TestDatabase.CreateContext();
        var conversation = await context.Conversations.SingleAsync(item => item.Id == job.ConversationId, CancellationToken);
        return $"/api/contacts/{conversation.ContactId}";
    }

    private Task<HttpClient> OpenSessionAsync() => Broker.OpenSessionAsync(Factory.CreateClient());

    private static async Task SendAsync(HttpClient client, string route, string text)
    {
        using var response = await client.PostAsJsonAsync($"{route}/messages", new { body = text }, CancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    private static async Task<JsonElement> ChangeControlAsync(HttpClient client, string route, string control)
    {
        using var response = await client.PutAsJsonAsync($"{route}/control", new { control }, CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
    }

    private static async Task TurnAiAsync(HttpClient client, bool on)
    {
        using var response = await client.PutAsJsonAsync("/api/settings/ai", new { isEnabled = on }, CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
