using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Crimo.Domain;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Crimo.IntegrationTests.Contacts;

public class ConsentTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string Granted = """{"status":"Granted","origin":" Falou por telefone "}""";
    private const string Revoked = """{"status":"Revoked","origin":"Pediu no WhatsApp"}""";

    private static readonly DateTimeOffset NextWeek = new(DateTimeOffset.UtcNow.Date.AddDays(7).AddHours(15), TimeSpan.Zero);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_answer_is_kept_with_origin_and_date_and_the_last_one_counts()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var id = await CreateContactAsync(client);
        var start = DateTimeOffset.UtcNow;
        Assert.Equal("Unknown", await ConsentOfAsync(client, id));

        using var granted = await PutAsync(client, id, Granted);
        using var revoked = await PutAsync(client, id, Revoked);

        Assert.Equal("Granted", (await ReadAsync(granted)).GetProperty("consent").GetString());
        Assert.Equal("Revoked", (await ReadAsync(revoked)).GetProperty("consent").GetString());
        Assert.Equal("Revoked", await ConsentOfAsync(client, id));
        await using var context = TestDatabase.CreateContext();
        var records = await context.ConsentRecords.Where(record => record.ContactId == id)
            .OrderBy(record => record.RecordedAt).ToListAsync(CancellationToken);
        Assert.Equal(
            [(ConsentStatus.Granted, "Falou por telefone"), (ConsentStatus.Revoked, "Pediu no WhatsApp")],
            records.Select(record => (record.Status, record.Origin)));
        Assert.All(records, record => Assert.InRange(record.RecordedAt, start.AddSeconds(-1), DateTimeOffset.UtcNow.AddSeconds(1)));
        var contact = await context.Contacts.SingleAsync(contact => contact.Id == id, CancellationToken);
        Assert.Equal(records[^1].RecordedAt, contact.ConsentRecordedAt);
        Assert.Equal(2, await context.AuditEntries.CountAsync(
            entry => entry.EntityId == id && entry.Action == AuditAction.ConsentRegistered, CancellationToken));
    }

    [Fact]
    public async Task Refusal_cancels_follow_ups_and_keeps_the_tasks_of_the_broker()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var id = await CreateContactAsync(client);
        using var first = await ScheduleAsync(client, id, "FollowUp");
        using var second = await ScheduleAsync(client, id, "FollowUp");
        var followUpId = (await ReadAsync(first)).GetProperty("id").GetGuid();

        using var response = await PutAsync(client, id, Revoked);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            [("BrokerTask", "Pending"), ("FollowUp", "Canceled"), ("FollowUp", "Canceled")],
            (await ListActionsAsync(client, id)).Select(TypeAndStatus));
        await using var context = TestDatabase.CreateContext();
        Assert.Equal(1, await context.AuditEntries.CountAsync(
            entry => entry.EntityId == followUpId && entry.Actor == AuditActor.System, CancellationToken));
    }

    [Fact]
    public async Task Who_refused_gets_no_follow_up_and_may_have_no_action_at_all()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var id = await CreateContactAsync(client);
        using var revoked = await PutAsync(client, id, Revoked);

        using var followUp = await ScheduleAsync(client, id, "FollowUp");
        using var task = await ScheduleAsync(client, id, "BrokerTask");
        foreach (var action in await ListActionsAsync(client, id))
        {
            using var done = await client.PatchAsJsonAsync(
                $"/api/next-actions/{action.GetProperty("id").GetGuid()}", new { status = "Done" }, CancellationToken);
            Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        }

        Assert.Equal(HttpStatusCode.Conflict, followUp.StatusCode);
        Assert.Equal(
            "Este cliente pediu para não receber mensagens.", (await ReadAsync(followUp)).GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.Created, task.StatusCode);
        Assert.Equal(["Done", "Done"], (await ListActionsAsync(client, id)).Select(action => TypeAndStatus(action).Status));

        // Quem volta a aceitar é cliente ativo de novo e precisa de próxima ação (RN-002).
        using var granted = await PutAsync(client, id, Granted);
        var next = (await ListActionsAsync(client, id))[0];
        Assert.Equal(("BrokerTask", "Pending"), TypeAndStatus(next));
        Assert.Equal(BrokerCalendar.TomorrowMorning(DateTimeOffset.UtcNow), next.GetProperty("dueAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Refusal_and_scheduling_at_the_same_time_leave_no_follow_up_pending()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var id = await CreateContactAsync(client);

        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(number =>
            number == 6 ? PutAsync(client, id, Revoked) : ScheduleAsync(client, id, "FollowUp")));

        Assert.Equal(HttpStatusCode.OK, responses[6].StatusCode);
        Assert.DoesNotContain(("FollowUp", "Pending"), (await ListActionsAsync(client, id)).Select(TypeAndStatus));
    }

    [Theory]
    [InlineData("""{"origin":"Telefone"}""", "status")]
    [InlineData("""{"status":"Unknown","origin":"Telefone"}""", "status")]
    [InlineData("""{"status":"Granted"}""", "origin")]
    [InlineData("""{"status":"Granted","origin":"  "}""", "origin")]
    [InlineData("""{"status":"Granted","origin":"a\u0000"}""", "origin")]
    [InlineData("""{"status":"Granted","origin":"LONGO"}""", "origin")]
    public async Task Invalid_field_is_explained(string body, string field)
    {
        body = body.Replace("LONGO", new string('a', ConsentRecord.OriginMaxLength + 1), StringComparison.Ordinal);
        using var client = await TestBroker.OpenSessionAsync(factory);
        var id = await CreateContactAsync(client);

        using var response = await PutAsync(client, id, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(CancellationToken);
        Assert.Equal([field], problem!.Errors.Keys);
        Assert.Equal("Unknown", await ConsentOfAsync(client, id));
    }

    [Fact]
    public async Task One_broker_cannot_answer_for_the_contact_of_another()
    {
        using var owner = await TestBroker.OpenSessionAsync(factory);
        using var other = await TestBroker.OpenSessionAsync(factory);
        var id = await CreateContactAsync(owner);

        using var response = await PutAsync(other, id, Granted);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Unknown", await ConsentOfAsync(owner, id));
    }

    private static async Task<Guid> CreateContactAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/contacts", new { name = "Maria Exemplo", phone = "88999990001" }, CancellationToken);
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> PutAsync(HttpClient client, Guid id, string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        return await client.PutAsync($"/api/contacts/{id}/consent", content, CancellationToken);
    }

    private static Task<HttpResponseMessage> ScheduleAsync(HttpClient client, Guid id, string type) =>
        client.PostAsJsonAsync($"/api/contacts/{id}/next-actions", new { type, dueAt = NextWeek }, CancellationToken);

    private static async Task<string?> ConsentOfAsync(HttpClient client, Guid id) =>
        (await GetAsync(client, id)).GetProperty("contact").GetProperty("consent").GetString();

    private static async Task<JsonElement[]> ListActionsAsync(HttpClient client, Guid id) =>
        [.. (await GetAsync(client, id)).GetProperty("nextActions").EnumerateArray()];

    private static (string? Type, string? Status) TypeAndStatus(JsonElement action) =>
        (action.GetProperty("type").GetString(), action.GetProperty("status").GetString());

    private static Task<JsonElement> GetAsync(HttpClient client, Guid id) =>
        client.GetFromJsonAsync<JsonElement>($"/api/contacts/{id}", CancellationToken);

    private static Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
}
