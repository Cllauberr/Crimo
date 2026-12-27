using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Application.Conversations;
using Crimo.Application.Jobs;
using Crimo.Application.Notifications;
using Crimo.Domain.Conversations;
using Crimo.IntegrationTests.Auth;
using Crimo.IntegrationTests.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Notifications;

/// <summary>Aviso no celular quando uma conversa espera o corretor (RF-008 e RN-017).</summary>
public sealed class PushTests(CrimoApiFactory factory) : ConversationTestBase(factory)
{
    private static readonly string Key = new('k', 87);
    private static readonly string Auth = new('a', 22);

    private readonly string _endpoint = $"https://fcm.googleapis.com/fcm/send/{Guid.NewGuid()}";

    [Fact]
    public async Task Handoff_warns_every_device_without_data_of_the_contact()
    {
        var phone = $"https://web.push.apple.com/{Guid.NewGuid()}";
        await SubscribeAsync(_endpoint);
        await SubscribeAsync(phone);
        var job = await CallBrokerAsync();

        await NotifyAsync(job);

        Assert.Equal([_endpoint, phone], Push.Sent.Select(sent => sent.Endpoint));
        var notification = Push.Sent.First().Notification;
        var contactId = await ContactIdAsync(job);
        Assert.Equal($"/clientes/{contactId}#conversa", notification.Path);
        var text = JsonSerializer.Serialize(notification);
        Assert.DoesNotContain("Maria", text);
        Assert.DoesNotContain("99999", text);
        Assert.DoesNotContain("por 90", text);
    }

    [Fact]
    public async Task Warning_repeats_until_the_broker_answers()
    {
        await SubscribeAsync(_endpoint);
        var job = await CallBrokerAsync();
        var openedAt = (await HandoffAsync(job)).OpenedAt;
        var times = (await JobsAsync(job)).Select(item => (item.RunAt - openedAt).TotalHours);
        Assert.Equal([0, 1, 3], times);
        await NotifyAsync(job);

        using var client = await Broker.OpenSessionAsync(Factory.CreateClient());
        using var response = await client.PutAsJsonAsync(
            $"/api/contacts/{await ContactIdAsync(job)}/control", new { control = "Broker" }, CancellationToken);
        response.EnsureSuccessStatusCode();
        await NotifyAsync(job, index: 1);

        Assert.Single(Push.Sent);
    }

    [Fact]
    public async Task Answer_of_the_AI_does_not_warn()
    {
        var job = await ReceiveAsync("oi");
        await RunAsync(job);
        Assert.Single(Gateway.Sent);
        await using var context = TestDatabase.CreateContext();
        Assert.False(await context.Handoffs.AnyAsync(item => item.ConversationId == job.ConversationId, CancellationToken));
    }

    [Fact]
    public async Task Device_that_left_is_forgotten_and_a_failure_does_not_stop_the_others()
    {
        var gone = $"https://updates.push.services.mozilla.com/{Guid.NewGuid()}";
        var broken = $"https://db5p.notify.windows.com/{Guid.NewGuid()}";
        await SubscribeAsync(gone);
        await SubscribeAsync(broken);
        await SubscribeAsync(_endpoint);
        Push.Answer = endpoint => endpoint == broken ? throw new HttpRequestException() : endpoint != gone;
        var job = await CallBrokerAsync();

        await Assert.ThrowsAsync<AggregateException>(() => NotifyAsync(job));

        Assert.Contains(Push.Sent, sent => sent.Endpoint == _endpoint);
        Assert.Equal([broken, _endpoint], await EndpointsAsync(Broker.Id));
    }

    [Fact]
    public async Task Device_belongs_to_the_last_broker_who_turned_it_on()
    {
        await SubscribeAsync(_endpoint);
        await SubscribeAsync(_endpoint);
        Assert.Equal([_endpoint], await EndpointsAsync(Broker.Id));
        var other = await TestBroker.CreateAsync(Factory.Services);

        using var response = await PostAsync(other, _endpoint, Key, Auth);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await EndpointsAsync(Broker.Id));
        Assert.Equal([_endpoint], await EndpointsAsync(other.Id));
    }

    [Theory]
    [InlineData("http://fcm.googleapis.com/x")]
    [InlineData("https://localhost/x")]
    [InlineData("https://169.254.169.254/x")]
    [InlineData("https://fcm.googleapis.com.exemplo.test/x")]
    [InlineData("https://exemplofcm.googleapis.com/x")]
    [InlineData("https://fcm.googleapis.com@exemplo.test/x")]
    [InlineData("https://fcm.googleapis.com:8443/x")]
    [InlineData("https://fcm.googleapis.com/x\0")]
    [InlineData("https://fcm.googleapis.com/x\n")]
    [InlineData(" https://fcm.googleapis.com/x ")]
    [InlineData("texto")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Address_outside_the_browser_services_is_refused(string? endpoint)
    {
        using var response = await PostAsync(Broker, endpoint, Key, Auth);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await EndpointsAsync(Broker.Id));
    }

    [Theory]
    [InlineData("curta", "aaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(null, "aaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("CERTA", "curto")]
    [InlineData("CERTA", null)]
    public async Task Invalid_keys_are_refused(string? key, string? auth)
    {
        using var response = await PostAsync(Broker, _endpoint, key == "CERTA" ? Key : key, auth);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await EndpointsAsync(Broker.Id));
    }

    private async Task<AnswerConversationJob> CallBrokerAsync()
    {
        var job = await ReceiveAsync("vc faz por 90?");
        await RunAsync(job);
        Assert.Equal(ConversationControl.WaitingBroker, await ControlAsync(job));
        return job;
    }

    private async Task SubscribeAsync(string endpoint)
    {
        Clock.Advance(TimeSpan.FromSeconds(1));
        using var response = await PostAsync(Broker, endpoint, Key, Auth);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<HttpResponseMessage> PostAsync(TestBroker broker, string? endpoint, string? p256dh, string? auth)
    {
        using var client = await broker.OpenSessionAsync(Factory.CreateClient());
        return await client.PostAsJsonAsync(
            "/api/push-subscriptions", new { endpoint, keys = new { p256dh, auth } }, CancellationToken);
    }

    private static async Task<List<(DateTimeOffset RunAt, string Payload)>> JobsAsync(AnswerConversationJob job)
    {
        var handoff = await HandoffAsync(job);
        await using var context = TestDatabase.CreateContext();
        var jobs = await context.Jobs.Where(item => item.Type == NotifyHandoffJob.Type)
            .OrderBy(item => item.RunAt).ToListAsync(CancellationToken);
        return [.. jobs.Where(item => item.Payload.Contains(handoff.Id.ToString())).Select(item => (item.RunAt, item.Payload))];
    }

    private async Task NotifyAsync(AnswerConversationJob job, int index = 0)
    {
        var payload = JsonSerializer.Deserialize<JsonElement>((await JobsAsync(job))[index].Payload);
        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetServices<IJobHandler>()
            .Single(handler => handler.Type == NotifyHandoffJob.Type).HandleAsync(payload, CancellationToken);
    }

    private static async Task<Guid> ContactIdAsync(AnswerConversationJob job)
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.Conversations.SingleAsync(item => item.Id == job.ConversationId, CancellationToken)).ContactId;
    }

    private static async Task<List<string>> EndpointsAsync(Guid brokerId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.PushSubscriptions.Where(item => item.BrokerId == brokerId)
            .OrderBy(item => item.CreatedAt).Select(item => item.Endpoint).ToListAsync(CancellationToken);
    }
}
