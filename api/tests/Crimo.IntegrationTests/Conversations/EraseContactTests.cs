using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Application.Contacts;
using Crimo.Application.Conversations;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Domain.Reactivation;
using Crimo.Infrastructure.Jobs;
using Crimo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Conversations;

/// <summary>Exclusão dos dados de um cliente (RF-023 e RN-013).</summary>
public sealed class EraseContactTests(CrimoApiFactory factory) : ConversationTestBase(factory)
{
    [Fact]
    public async Task Nothing_that_identifies_the_contact_stays_in_any_table()
    {
        var secret = $"segredo{Guid.NewGuid():N}";
        var phone = $"+55889{Random.Shared.Next(10_000_000, 99_999_999)}";
        using var client = await LogInAsync();
        var job = await ReceiveAsync($"Moro na rua {secret} e quero falar com o corretor");
        var id = await ContactOfAsync(job);
        await RunAsync(job);
        await ScheduleFollowUpAsync(job);
        await AddTracesAsync(job, id, secret);
        using var updated = await client.PatchAsJsonAsync(
            $"/api/contacts/{id}", new { name = secret, phone, source = secret }, CancellationToken);
        using var lost = await client.PutAsJsonAsync(
            $"/api/contacts/{id}/stage", new { stage = "Lost", lostReason = secret }, CancellationToken);
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (updated.StatusCode, lost.StatusCode));
        Assert.NotEmpty(await TablesWithAsync(secret));
        Assert.NotEmpty(await TablesWithAsync(phone));
        var owned = await OwnedIdsAsync(job, id);

        using var response = await EraseAsync(client, id);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await TablesWithAsync(secret));
        Assert.Empty(await TablesWithAsync(phone));
        // O id do cliente fica no cadastro vazio e no registro de quem fez o quê.
        Assert.Equal(["audit_entry", "contact"], await TablesWithAsync(id.ToString()));
        await using var context = TestDatabase.CreateContext();
        var pending = await context.Jobs.Where(item => item.Status == JobStatus.Pending)
            .Select(item => item.Payload).ToListAsync(CancellationToken);
        Assert.DoesNotContain(pending, payload => owned.Any(item => payload.Contains(item.ToString(), StringComparison.Ordinal)));
        var entry = await context.AuditEntries.SingleAsync(
            item => item.EntityId == id && item.Action == AuditAction.Erased, CancellationToken);
        Assert.Equal((AuditActor.Broker, Broker.Id), (entry.Actor, entry.BrokerId));
    }

    [Fact]
    public async Task Erased_contact_is_not_found_anywhere_and_the_others_stay()
    {
        using var client = await LogInAsync();
        var id = await ContactOfAsync(await ReceiveAsync("Oi"));
        using var created = await client.PostAsJsonAsync(
            "/api/contacts", new { name = "José Exemplo", phone = "88999990002" }, CancellationToken);
        var other = (await created.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("id").GetGuid();

        using var first = await EraseAsync(client, id);
        using var second = await EraseAsync(client, id);

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NotFound), (first.StatusCode, second.StatusCode));
        using var detail = await client.GetAsync($"/api/contacts/{id}", CancellationToken);
        using var messages = await client.GetAsync($"/api/contacts/{id}/messages", CancellationToken);
        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (detail.StatusCode, messages.StatusCode));
        var list = await client.GetFromJsonAsync<JsonElement>("/api/contacts", CancellationToken);
        Assert.Equal(other, Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
        await using var context = TestDatabase.CreateContext();
        Assert.Equal(1, await context.NextActions.CountAsync(action => action.ContactId == other, CancellationToken));
    }

    [Fact]
    public async Task One_broker_cannot_erase_the_contact_of_another()
    {
        var id = await ContactOfAsync(await ReceiveAsync("Oi"));
        var other = await TestBroker.CreateAsync(Factory.Services);
        using var stranger = await other.OpenSessionAsync(Factory.CreateClient());

        using var response = await EraseAsync(stranger, id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await using var context = TestDatabase.CreateContext();
        Assert.True(await context.Contacts.AnyAsync(contact => contact.Id == id, CancellationToken));
    }

    [Fact]
    public async Task Who_writes_again_starts_a_new_record()
    {
        using var client = await LogInAsync();
        var id = await ContactOfAsync(await ReceiveAsync("Meu nome é Maria"));
        using var response = await EraseAsync(client, id);

        var job = await ReceiveAsync("Oi, voltei");

        Assert.NotEqual(id, await ContactOfAsync(job));
        Assert.Equal("Oi, voltei", Assert.Single(await MessagesAsync(job)).Body);
    }

    [Fact]
    public async Task Answer_being_written_during_the_erasure_does_not_leave()
    {
        using var client = await LogInAsync();
        var job = await ReceiveAsync("Oi");
        var id = await ContactOfAsync(job);
        Assistant.BeforeReply = async () =>
        {
            using var response = await EraseAsync(client, id);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        };

        await RunAsync(job);
        await UseHandlerAsync(handler => handler.GiveUpAsync(PayloadOf(job), CancellationToken));

        Assert.Single(Assistant.Requests);
        Assert.Empty(Gateway.Sent);
        Assert.Empty(await MessagesAsync(job));
        Assert.Empty(await OutcomesAsync(job));
    }

    [Fact]
    public async Task Changes_and_messages_at_the_same_time_do_not_bring_the_data_back()
    {
        using var client = await LogInAsync();

        for (var round = 0; round < 5; round++)
        {
            var id = await ContactOfAsync(await ReceiveAsync("Oi"));

            var edits = Enumerable.Range(0, 4).Select(number => client.PatchAsJsonAsync(
                $"/api/contacts/{id}", new { name = $"Maria {number}" }, CancellationToken));
            var erasure = EraseAsync(client, id);
            var received = WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
                Broker.PhoneNumberId,
                [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Tudo bem?", Clock.GetUtcNow(), from: "5588999990001")]));
            await Task.WhenAll([.. edits, erasure, received]);

            Assert.Equal(HttpStatusCode.NoContent, (await erasure).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await received).StatusCode);
            await using var context = TestDatabase.CreateContext();
            var contact = await context.Contacts.IgnoreQueryFilters().SingleAsync(item => item.Id == id, CancellationToken);
            Assert.Equal((null, null, null, null), (contact.Name, contact.SearchName, contact.Phone, contact.LastMessageAt));
            Assert.False(await context.Conversations.AnyAsync(item => item.ContactId == id, CancellationToken));
        }
    }

    [Fact]
    public async Task Job_being_done_does_not_hold_the_erasure()
    {
        using var client = await LogInAsync();
        var job = await ReceiveAsync("Oi");
        await using var context = TestDatabase.CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken);
        var conversationId = job.ConversationId.ToString();
        var locked = await context.Database.SqlQuery<Guid>(
            $"SELECT id AS \"Value\" FROM job WHERE payload ->> 'conversationId' = {conversationId} FOR UPDATE")
            .ToListAsync(CancellationToken);
        Assert.Single(locked);

        using var response = await EraseAsync(client, await ContactOfAsync(job)).WaitAsync(
            TimeSpan.FromSeconds(20), CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private Task<HttpClient> LogInAsync() => Broker.OpenSessionAsync(Factory.CreateClient());

    private static Task<HttpResponseMessage> EraseAsync(HttpClient client, Guid id) =>
        client.DeleteAsync($"/api/contacts/{id}", CancellationToken);

    private static async Task<Guid> ContactOfAsync(AnswerConversationJob job)
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.Conversations.SingleAsync(item => item.Id == job.ConversationId, CancellationToken)).ContactId;
    }

    /// <summary>O que uma conversa longa deixaria em cada tabela.</summary>
    private async Task AddTracesAsync(
        AnswerConversationJob job, Guid contactId, string secret)
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ContactService>().RegisterConsentAsync(
                Broker.Id, contactId, ConsentStatus.Granted, secret, CancellationToken);
        }

        var now = Clock.GetUtcNow();
        await using var context = TestDatabase.CreateContext();
        var fact = new FactSheet(contactId, []).Declare(FactKind.Region, secret, job.MessageId, now);
        var batch = new ReactivationBatch { BrokerId = Broker.Id, CreatedAt = now };
        context.AddRange(
            fact!,
            batch,
            new ReactivationItem { BatchId = batch.Id, ContactId = contactId },
            NextAction.Create(contactId, NextActionType.BrokerTask, now, secret, AuditActor.Broker, now));
        await context.SaveChangesAsync(CancellationToken);
    }

    private static async Task<List<Guid>> OwnedIdsAsync(
        AnswerConversationJob job, Guid contactId)
    {
        await using var context = TestDatabase.CreateContext();
        var actions = await context.NextActions.Where(action => action.ContactId == contactId)
            .Select(action => action.Id).ToListAsync(CancellationToken);
        var handoffs = await context.Handoffs.Where(handoff => handoff.ConversationId == job.ConversationId)
            .Select(handoff => handoff.Id).ToListAsync(CancellationToken);
        Assert.NotEmpty(handoffs);
        return [job.ConversationId, .. actions, .. handoffs];
    }

    /// <summary>Procura o texto em todas as colunas de todas as tabelas, inclusive nas que ainda vão ser criadas.</summary>
    private static async Task<List<string>> TablesWithAsync(string text)
    {
        await using var context = TestDatabase.CreateContext();
        var tables = await context.Database
            .SqlQuery<string>($"SELECT table_name::text AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public'")
            .ToListAsync(CancellationToken);
        var pattern = $"%{text}%";
        var found = new List<string>();

        foreach (var table in tables.Order(StringComparer.Ordinal))
        {
            // O nome da tabela vem do próprio banco, e o texto vai como parâmetro.
            var sql = $"SELECT EXISTS (SELECT 1 FROM \"{table}\" AS row WHERE row::text ILIKE {{0}}) AS \"Value\"";

            if (await context.Database.SqlQueryRaw<bool>(sql, pattern).SingleAsync(CancellationToken))
            {
                found.Add(table);
            }
        }

        return found;
    }
}
