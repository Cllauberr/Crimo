using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Crimo.Domain;
using Crimo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Crimo.IntegrationTests.Contacts;

public class NextActionTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private static readonly DateTimeOffset NextWeek = new(DateTimeOffset.UtcNow.Date.AddDays(7).AddHours(15), TimeSpan.Zero);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task New_contact_already_has_an_action_for_tomorrow()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var before = BrokerCalendar.TomorrowMorning(DateTimeOffset.UtcNow);
        var contactId = await CreateContactAsync(client);
        var after = BrokerCalendar.TomorrowMorning(DateTimeOffset.UtcNow);

        var action = Assert.Single(await ListAsync(client, contactId));

        Assert.Equal("Acompanhar", action.GetProperty("note").GetString());
        Assert.Equal("BrokerTask", action.GetProperty("type").GetString());
        Assert.InRange(action.GetProperty("dueAt").GetDateTimeOffset(), before, after);
    }

    [Fact]
    public async Task Broker_schedules_reschedules_and_completes()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var contactId = await CreateContactAsync(client);

        using var created = await PostAsync(client, contactId, new { type = "FollowUp", dueAt = NextWeek, note = " Ligar " });
        var action = await ReadAsync(created);
        var id = action.GetProperty("id").GetGuid();
        using var moved = await PatchAsync(client, id, new { dueAt = NextWeek.AddDays(1), note = "" });
        using var done = await PatchAsync(client, id, new { status = "Done" });
        using var doneAgain = await PatchAsync(client, id, new { status = "Done" });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("Ligar", action.GetProperty("note").GetString());
        Assert.Equal(NextWeek, action.GetProperty("dueAt").GetDateTimeOffset());
        var rescheduled = await ReadAsync(moved);
        Assert.Equal(NextWeek.AddDays(1), rescheduled.GetProperty("dueAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, rescheduled.GetProperty("note").ValueKind);
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.Equal(HttpStatusCode.OK, doneAgain.StatusCode);
        Assert.Equal(["Pending", "Done"], (await ListAsync(client, contactId)).Select(Status));
    }

    [Theory]
    [InlineData("Done")]
    [InlineData("Canceled")]
    public async Task Active_contact_cannot_lose_its_only_action(string status)
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var contactId = await CreateContactAsync(client);
        var id = (await ListAsync(client, contactId))[0].GetProperty("id").GetGuid();

        using var response = await PatchAsync(client, id, new { status });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Este cliente ficaria sem próxima ação.", (await ReadAsync(response)).GetProperty("title").GetString());
        Assert.Equal(["Pending"], (await ListAsync(client, contactId)).Select(Status));
    }

    [Fact]
    public async Task Simultaneous_closings_leave_one_action_pending()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var contactId = await CreateContactAsync(client);

        for (var number = 0; number < 5; number++)
        {
            using var created = await PostAsync(client, contactId, new { type = "BrokerTask", dueAt = NextWeek });
        }

        var ids = (await ListAsync(client, contactId)).Select(action => action.GetProperty("id").GetGuid());
        var responses = await Task.WhenAll(ids.Select(id => PatchAsync(client, id, new { status = "Done" })));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        Assert.Single(await ListAsync(client, contactId), action => Status(action) == "Pending");
    }

    [Fact]
    public async Task Lost_contact_can_have_no_action_and_gets_one_when_it_returns()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var contactId = await CreateContactAsync(client);
        var id = (await ListAsync(client, contactId))[0].GetProperty("id").GetGuid();
        await MoveAsync(client, contactId, new { stage = "Lost", lostReason = "Desistiu" });

        using var closed = await PatchAsync(client, id, new { status = "Canceled" });
        await MoveAsync(client, contactId, new { stage = "InService" });
        await MoveAsync(client, contactId, new { stage = "Visit" });

        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.Equal(["Pending", "Canceled"], (await ListAsync(client, contactId)).Select(Status));
    }

    [Theory]
    [InlineData("""{"status":"Pending"}""")]
    [InlineData("""{"note":"mudou"}""")]
    public async Task Closed_action_does_not_change(string body)
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var contactId = await CreateContactAsync(client);
        using var created = await PostAsync(client, contactId, new { type = "BrokerTask", dueAt = NextWeek });
        var id = (await ReadAsync(created)).GetProperty("id").GetGuid();
        using var done = await PatchAsync(client, id, new { status = "Done" });
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PatchAsync($"/api/next-actions/{id}", content, CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Done", Status((await ListAsync(client, contactId))[1]));
    }

    [Theory]
    [InlineData("""{"dueAt":"2099-01-01T12:00:00Z","type":"FollowUp"}""", "dueAt")]
    [InlineData("""{"dueAt":"2020-01-01T12:00:00Z","type":"FollowUp"}""", "dueAt")]
    [InlineData("""{"type":"FollowUp"}""", "dueAt")]
    [InlineData("""{"dueAt":"2020-01-01T12:00:00Z"}""", "type")]
    [InlineData("""{"dueAt":"2020-01-01T12:00:00Z","type":"FollowUp","note":"a\u0000"}""", "note")]
    [InlineData("""{"dueAt":"2028-01-01T12:00:00","type":"FollowUp"}""", null)] // sem fuso
    [InlineData("""{"dueAt":"amanhã","type":"FollowUp"}""", null)]
    [InlineData("""{"dueAt":"2028-01-01T12:00:00Z","type":"Outro"}""", null)]
    public async Task Invalid_action_is_refused(string body, string? field)
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var contactId = await CreateContactAsync(client);
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync($"/api/contacts/{contactId}/next-actions", content, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        if (field is not null)
        {
            var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(CancellationToken);
            Assert.Equal([field], problem!.Errors.Keys);
        }
    }

    [Fact]
    public async Task One_broker_cannot_touch_the_actions_of_another()
    {
        using var owner = await TestBroker.OpenSessionAsync(factory);
        using var other = await TestBroker.OpenSessionAsync(factory);
        var contactId = await CreateContactAsync(owner);
        var id = (await ListAsync(owner, contactId))[0].GetProperty("id").GetGuid();

        using var created = await PostAsync(other, contactId, new { type = "BrokerTask", dueAt = NextWeek });
        using var changed = await PatchAsync(other, id, new { note = "Invasão" });

        Assert.Equal(HttpStatusCode.NotFound, created.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, changed.StatusCode);
        Assert.Equal("Acompanhar", Assert.Single(await ListAsync(owner, contactId)).GetProperty("note").GetString());
    }

    private static string? Status(JsonElement action) => action.GetProperty("status").GetString();

    private static async Task<Guid> CreateContactAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/contacts", new { name = "Maria Exemplo", phone = "88999990001" }, CancellationToken);
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement[]> ListAsync(HttpClient client, Guid contactId)
    {
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/contacts/{contactId}", CancellationToken);
        return [.. detail.GetProperty("nextActions").EnumerateArray()];
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, Guid contactId, object body) =>
        client.PostAsJsonAsync($"/api/contacts/{contactId}/next-actions", body, CancellationToken);

    private static Task<HttpResponseMessage> PatchAsync(HttpClient client, Guid actionId, object body) =>
        client.PatchAsJsonAsync($"/api/next-actions/{actionId}", body, CancellationToken);

    private static async Task MoveAsync(HttpClient client, Guid contactId, object body)
    {
        using var response = await client.PutAsJsonAsync($"/api/contacts/{contactId}/stage", body, CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
}
