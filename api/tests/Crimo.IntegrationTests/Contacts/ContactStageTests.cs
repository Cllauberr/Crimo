using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Crimo.IntegrationTests.Contacts;

public class ContactStageTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_change_of_stage_is_kept_with_author_and_date()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var id = await CreateContactAsync(client);
        var start = DateTimeOffset.UtcNow;

        using var visit = await PutAsync(client, id, """{"stage":"Visit"}""");
        using var again = await PutAsync(client, id, """{"stage":"Visit"}""");
        using var won = await PutAsync(client, id, """{"stage":"Won"}""");

        Assert.Equal("Won", (await ReadAsync(won)).GetProperty("stage").GetString());
        await using var context = TestDatabase.CreateContext();
        var changes = await context.StageChanges.Where(change => change.ContactId == id)
            .OrderBy(change => change.ChangedAt).ToListAsync(CancellationToken);
        Assert.Equal([(Stage.New, Stage.Visit), (Stage.Visit, Stage.Won)], changes.Select(change => (change.FromStage, change.ToStage)));
        Assert.All(changes, change => Assert.Equal(AuditActor.Broker, change.ChangedBy));
        Assert.All(changes, change => Assert.InRange(change.ChangedAt, start.AddSeconds(-1), DateTimeOffset.UtcNow.AddSeconds(1)));
        var audited = await context.AuditEntries.Where(entry => entry.EntityId == id)
            .OrderBy(entry => entry.OccurredAt).Select(entry => entry.Action.ToString()).ToListAsync(CancellationToken);
        Assert.Equal(["Created", "StageChanged", "StageChanged"], audited);
    }

    [Fact]
    public async Task Lost_reason_lasts_only_while_the_contact_is_lost()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var id = await CreateContactAsync(client);

        using var lost = await PutAsync(client, id, """{"stage":"Lost","lostReason":" Comprou com outro "}""");
        using var corrected = await PutAsync(client, id, """{"stage":"Lost","lostReason":"Desistiu"}""");
        var reopened = await client.GetFromJsonAsync<JsonElement>($"/api/contacts/{id}", CancellationToken);
        using var back = await PutAsync(client, id, """{"stage":"InService","lostReason":"sobra"}""");

        Assert.Equal("Comprou com outro", (await ReadAsync(lost)).GetProperty("lostReason").GetString());
        Assert.Equal("Desistiu", (await ReadAsync(corrected)).GetProperty("lostReason").GetString());
        Assert.Equal("Desistiu", reopened.GetProperty("contact").GetProperty("lostReason").GetString());
        Assert.Equal(JsonValueKind.Null, (await ReadAsync(back)).GetProperty("lostReason").ValueKind);
        await using var context = TestDatabase.CreateContext();
        Assert.Equal(2, await context.StageChanges.CountAsync(change => change.ContactId == id, CancellationToken));
    }

    [Theory]
    [InlineData("""{}""", "stage")]
    [InlineData("""{"stage":"Lost"}""", "lostReason")]
    [InlineData("""{"stage":"Lost","lostReason":"  "}""", "lostReason")]
    [InlineData("""{"stage":"Lost","lostReason":"a\u0000"}""", "lostReason")]
    [InlineData("""{"stage":"Lost","lostReason":"LONGO"}""", "lostReason")]
    public async Task Invalid_field_is_explained(string body, string field)
    {
        body = body.Replace("LONGO", new string('a', Contact.LostReasonMaxLength + 1), StringComparison.Ordinal);
        using var client = await TestBroker.OpenSessionAsync(factory);
        var id = await CreateContactAsync(client);

        using var response = await PutAsync(client, id, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(CancellationToken);
        Assert.Equal([field], problem!.Errors.Keys);
    }

    [Theory]
    [InlineData("""{"stage":"Sold"}""")]
    [InlineData("""{"stage":3}""")]
    [InlineData("""{"stage":"3"}""")]
    [InlineData("""{"stage":"Visit,Negotiation"}""")]
    [InlineData("""{"stage":"New,Lost","lostReason":"Desistiu"}""")]
    public async Task Unknown_stage_is_refused(string body)
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var id = await CreateContactAsync(client);

        using var response = await PutAsync(client, id, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Simultaneous_changes_keep_history_and_reason_coherent()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var id = await CreateContactAsync(client);

        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(number => PutAsync(client, id, (number % 3) switch
        {
            0 => """{"stage":"Lost","lostReason":"Desistiu"}""",
            1 => """{"stage":"Visit"}""",
            _ => """{"stage":"Negotiation"}""",
        })));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        await using var context = TestDatabase.CreateContext();
        var contact = await context.Contacts.SingleAsync(contact => contact.Id == id, CancellationToken);
        var changes = await context.StageChanges.Where(change => change.ContactId == id)
            .OrderBy(change => change.ChangedAt).ToListAsync(CancellationToken);
        Assert.Equal([Stage.New, .. changes.Select(change => change.ToStage)], [.. changes.Select(change => change.FromStage), contact.Stage]);
        Assert.Equal(contact.Stage == Stage.Lost, contact.LostReason is not null);
    }

    [Fact]
    public async Task One_broker_cannot_move_the_contact_of_another()
    {
        using var owner = await TestBroker.OpenSessionAsync(factory);
        using var other = await TestBroker.OpenSessionAsync(factory);
        var id = await CreateContactAsync(owner);

        using var response = await PutAsync(other, id, """{"stage":"Won"}""");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var detail = await owner.GetFromJsonAsync<JsonElement>($"/api/contacts/{id}", CancellationToken);
        Assert.Equal("New", detail.GetProperty("contact").GetProperty("stage").GetString());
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
        return await client.PutAsync($"/api/contacts/{id}/stage", content, CancellationToken);
    }

    private static Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
}
