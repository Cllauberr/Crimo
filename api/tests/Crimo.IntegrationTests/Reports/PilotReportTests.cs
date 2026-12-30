using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Application.Reports;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Domain.Reactivation;
using Crimo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Crimo.IntegrationTests.Reports;

/// <summary>Indicadores do piloto (RF-021).</summary>
public class PilotReportTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string Route = "/api/reports/pilot";

    // Meio-dia em Crateús.
    private static readonly DateTimeOffset Noon = new(2026, 3, 10, 15, 0, 0, TimeSpan.Zero);

    private int _phones;

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Without_any_data_the_counts_are_zero_and_the_median_is_null()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);

        var body = await client.GetFromJsonAsync<JsonElement>(Route, CancellationToken);

        Assert.Equal(
            """{"reactivatedContacts":0,"visitsFromReactivation":0,"proposalsFromReactivation":0,"activeDays":0,"medianFirstResponseSeconds":null}""",
            body.GetRawText());
    }

    [Theory]
    [InlineData(MessageStatus.Sent, 1)]
    [InlineData(MessageStatus.Delivered, 1)]
    [InlineData(MessageStatus.Read, 1)]
    [InlineData(MessageStatus.Queued, 0)]
    [InlineData(MessageStatus.Failed, 0)]
    public async Task Only_a_reactivation_that_really_left_brings_a_contact_back(MessageStatus status, int expected)
    {
        var broker = await CreateBrokerAsync();
        var (contact, conversation) = NewContact(broker);
        await SaveAsync(
            [
                contact, conversation, .. Reactivate(broker, contact, conversation, Noon, status),
                Received(conversation, Noon.AddMinutes(5)), .. Move(contact, Noon.AddDays(1), Stage.Visit, Stage.Negotiation),
            ]);

        var report = await GetAsync(broker);

        Assert.Equal((expected, expected, expected), Reactivation(report));
    }

    [Fact]
    public async Task Contact_who_did_not_write_after_the_reactivation_is_not_back()
    {
        var broker = await CreateBrokerAsync();
        var (silent, silentConversation) = NewContact(broker);
        var (skipped, skippedConversation) = NewContact(broker);
        var (agreed, agreedConversation) = NewContact(broker);
        var batch = new ReactivationBatch { BrokerId = broker.Id, CreatedAt = Noon };
        var item = new ReactivationItem { BatchId = batch.Id, ContactId = skipped.Id };
        item.Skip("Já voltou a conversar.");
        await SaveAsync(
            [
                // Escreveu antes, e a IA e o corretor falaram depois.
                silent, silentConversation, Received(silentConversation, Noon.AddMinutes(-1)),
                .. Reactivate(broker, silent, silentConversation, Noon),
                Sent(silentConversation, Noon.AddMinutes(1)), Sent(silentConversation, Noon.AddMinutes(2), MessageAuthor.Broker),
                .. Move(silent, Noon.AddDays(1), Stage.Visit, Stage.Negotiation),
                skipped, skippedConversation, batch, item, Received(skippedConversation, Noon.AddMinutes(5)),
                // Retomada na data combinada: não é um cliente antigo escolhido em um lote.
                agreed, agreedConversation, Template(agreedConversation, Noon), Received(agreedConversation, Noon.AddMinutes(5)),
            ]);

        Assert.Equal((0, 0, 0), Reactivation(await GetAsync(broker)));
    }

    [Fact]
    public async Task Contact_with_many_reactivations_answers_and_visits_counts_once()
    {
        var broker = await CreateBrokerAsync();
        var (contact, conversation) = NewContact(broker);
        await SaveAsync(
            [
                contact, conversation,
                .. Reactivate(broker, contact, conversation, Noon),
                Received(conversation, Noon.AddMinutes(5)), Received(conversation, Noon.AddMinutes(6)),
                .. Move(contact, Noon.AddDays(1), Stage.Visit, Stage.Negotiation, Stage.Visit, Stage.Negotiation),
                .. Reactivate(broker, contact, conversation, Noon.AddMonths(8)),
                Received(conversation, Noon.AddMonths(8).AddMinutes(5)),
                .. Move(contact, Noon.AddMonths(9), Stage.Visit),
            ]);

        Assert.Equal((1, 1, 1), Reactivation(await GetAsync(broker)));
    }

    [Theory]
    [InlineData("só pediu para parar", 0)]
    [InlineData("pediu em duas mensagens", 0)]
    [InlineData("pediu, e a nossa resposta não saiu", 0)]
    [InlineData("conversou, teve resposta e depois parou", 1)]
    [InlineData("parou e mais tarde voltou a escrever", 1)]
    public async Task Who_only_asked_to_stop_is_not_back(string story, int expected)
    {
        var broker = await CreateBrokerAsync();
        var (contact, conversation) = NewContact(broker);
        var asked = Noon.AddMinutes(5);
        var refusal = contact.RegisterConsent(ConsentStatus.Revoked, "Pediu no WhatsApp", asked.AddMinutes(1));
        Message[] others = story switch
        {
            "pediu em duas mensagens" => [Received(conversation, asked.AddSeconds(5))],
            "pediu, e a nossa resposta não saiu" => [Sent(conversation, asked.AddSeconds(5), status: MessageStatus.Failed)],
            "conversou, teve resposta e depois parou" =>
                [Sent(conversation, asked.AddSeconds(5)), Received(conversation, asked.AddSeconds(50))],
            "parou e mais tarde voltou a escrever" => [Received(conversation, asked.AddHours(1))],
            _ => [],
        };
        await SaveAsync(
            [
                contact, conversation, .. Reactivate(broker, contact, conversation, Noon),
                Received(conversation, asked), refusal, .. others,
                .. Move(contact, Noon.AddDays(1), Stage.Visit, Stage.Negotiation),
            ]);

        Assert.Equal((expected, expected, expected), Reactivation(await GetAsync(broker)));
    }

    [Fact]
    public async Task Visit_and_proposal_before_the_answer_did_not_come_from_the_reactivation()
    {
        var broker = await CreateBrokerAsync();
        var (before, beforeConversation) = NewContact(broker);
        var (between, betweenConversation) = NewContact(broker);
        var (after, afterConversation) = NewContact(broker);
        await SaveAsync(
            [
                before, beforeConversation, .. Move(before, Noon.AddDays(-2), Stage.Visit, Stage.Negotiation),
                .. Reactivate(broker, before, beforeConversation, Noon), Received(beforeConversation, Noon.AddDays(1)),
                between, betweenConversation, .. Reactivate(broker, between, betweenConversation, Noon),
                .. Move(between, Noon.AddHours(1), Stage.Visit, Stage.Negotiation), Received(betweenConversation, Noon.AddDays(1)),
                after, afterConversation, .. Reactivate(broker, after, afterConversation, Noon),
                Received(afterConversation, Noon.AddDays(1)), .. Move(after, Noon.AddDays(2), Stage.Visit),
            ]);

        Assert.Equal((3, 1, 0), Reactivation(await GetAsync(broker)));
    }

    [Fact]
    public async Task Active_days_are_those_in_which_the_broker_did_something()
    {
        var broker = await CreateBrokerAsync();
        var (contact, conversation) = NewContact(broker);
        await SaveAsync(
            contact,
            conversation,
            Audit(broker, AuditActor.Broker, Noon),
            Audit(broker, AuditActor.Broker, Noon.AddHours(1)),
            // Responder uma conversa que já está com ele não gera registro de auditoria.
            Sent(conversation, Noon.AddDays(5), MessageAuthor.Broker),
            Sent(conversation, Noon.AddDays(5).AddHours(1), MessageAuthor.Broker),
            Audit(broker, AuditActor.Ai, Noon.AddDays(10)),
            Audit(broker, AuditActor.System, Noon.AddDays(11)),
            Sent(conversation, Noon.AddDays(12)),
            Received(conversation, Noon.AddDays(13)));

        Assert.Equal(2, (await GetAsync(broker)).ActiveDays);
    }

    /// <summary>Quem tenta adivinhar a senha, ou só entra para olhar, não pode parecer uso do sistema.</summary>
    [Fact]
    public async Task Logins_refusals_blocks_and_logouts_do_not_change_any_indicator()
    {
        var broker = await CreateBrokerAsync();
        await SaveAsync(FullStory(broker, waitSeconds: 30).Entities);
        var before = await GetAsync(broker);
        using var leaving = await broker.OpenSessionAsync(factory.CreateClient());
        using var logout = await leaving.PostAsync("/api/auth/logout", content: null, CancellationToken);
        using var reading = await broker.OpenSessionAsync(factory.CreateClient());

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var refused = await leaving.PostAsJsonAsync(
                "/api/auth/login", new { broker.Email, Password = "outra senha 123" }, CancellationToken);
        }

        var after = await reading.GetFromJsonAsync<PilotReport>(Route, CancellationToken);

        Assert.Equal(1, before.ActiveDays);
        Assert.Equal(before, after);
        await using var context = TestDatabase.CreateContext();
        var recorded = await context.AuditEntries.Where(entry => entry.BrokerId == broker.Id)
            .Select(entry => entry.Action).Distinct().ToListAsync(CancellationToken);
        Assert.Superset(
            new HashSet<AuditAction>
            {
                AuditAction.LoggedIn, AuditAction.LoginRefused, AuditAction.LoginBlocked, AuditAction.LoggedOut,
            },
            recorded.ToHashSet());
    }

    [Theory]
    // 23h59 e 0h em Crateús, no mesmo dia em UTC.
    [InlineData("2026-03-11T02:59:00Z", "2026-03-11T03:00:00Z", 2)]
    // 20h e 22h em Crateús, em dois dias em UTC.
    [InlineData("2026-03-10T23:00:00Z", "2026-03-11T01:00:00Z", 1)]
    public async Task Day_changes_at_midnight_of_Fortaleza(string first, string second, int expected)
    {
        var broker = await CreateBrokerAsync();
        await SaveAsync(
            Audit(broker, AuditActor.Broker, DateTimeOffset.Parse(first, CultureInfo.InvariantCulture)),
            Audit(broker, AuditActor.Broker, DateTimeOffset.Parse(second, CultureInfo.InvariantCulture)));

        Assert.Equal(expected, (await GetAsync(broker)).ActiveDays);
    }

    [Fact]
    public async Task Median_uses_the_first_answer_of_the_AI_or_of_the_broker()
    {
        var broker = await CreateBrokerAsync();
        await SaveAsync(
            [
                .. Lead(broker, conversation =>
                [
                    // Escreveu em pedaços: o tempo conta desde o primeiro.
                    Received(conversation, Noon), Received(conversation, Noon.AddSeconds(3)),
                    Sent(conversation, Noon.AddSeconds(10)), Sent(conversation, Noon.AddSeconds(500), MessageAuthor.Broker),
                ]),
                .. Lead(broker, conversation =>
                [
                    Received(conversation, Noon), Sent(conversation, Noon.AddSeconds(40), MessageAuthor.Broker),
                    // Uma demora depois da primeira resposta não conta.
                    Received(conversation, Noon.AddDays(1)), Sent(conversation, Noon.AddDays(3)),
                ]),
            ]);

        Assert.Equal(25, (await GetAsync(broker)).MedianFirstResponseSeconds);

        await SaveAsync([.. Lead(broker, conversation => [Received(conversation, Noon), Sent(conversation, Noon.AddHours(9))])]);

        Assert.Equal(40, (await GetAsync(broker)).MedianFirstResponseSeconds);
    }

    [Fact]
    public async Task Who_has_no_answer_or_did_not_start_the_conversation_does_not_change_the_median()
    {
        var broker = await CreateBrokerAsync();
        await SaveAsync(
            [
                .. Lead(broker, conversation => [Received(conversation, Noon)]),
                .. Lead(broker, conversation =>
                [
                    Received(conversation, Noon),
                    Sent(conversation, Noon.AddSeconds(5), status: MessageStatus.Failed),
                    Sent(conversation, Noon.AddSeconds(6), status: MessageStatus.Queued),
                    // Um modelo dias depois não é resposta.
                    Template(conversation, Noon.AddDays(7)),
                ]),
                .. Lead(broker, conversation =>
                [
                    Template(conversation, Noon.AddHours(-1)), Received(conversation, Noon), Sent(conversation, Noon.AddSeconds(5)),
                ]),
            ]);

        Assert.Null((await GetAsync(broker)).MedianFirstResponseSeconds);

        await SaveAsync(
            [
                .. Lead(broker, conversation =>
                [
                    // Um modelo que não saiu não abriu a conversa, e a resposta que falhou não conta.
                    Template(conversation, Noon.AddHours(-1), MessageStatus.Failed),
                    Received(conversation, Noon),
                    Sent(conversation, Noon.AddSeconds(5), status: MessageStatus.Failed),
                    Sent(conversation, Noon.AddSeconds(90)),
                ]),
            ]);

        Assert.Equal(90, (await GetAsync(broker)).MedianFirstResponseSeconds);
    }

    [Fact]
    public async Task Each_broker_sees_only_the_own_numbers()
    {
        var broker = await CreateBrokerAsync();
        var other = await CreateBrokerAsync();
        await SaveAsync(FullStory(broker, waitSeconds: 10).Entities);
        await SaveAsync([.. FullStory(other, waitSeconds: 700).Entities, .. FullStory(other, waitSeconds: 700).Entities]);

        Assert.Equal(new PilotReport(1, 1, 1, 1, 10), await GetAsync(broker));
        Assert.Equal(new PilotReport(2, 2, 2, 1, 700), await GetAsync(other));
    }

    [Fact]
    public async Task Erasing_a_contact_takes_it_out_of_the_numbers_but_not_the_days_with_a_record()
    {
        var broker = await CreateBrokerAsync();
        var story = FullStory(broker, waitSeconds: 10);
        await SaveAsync(story.Entities);
        Assert.Equal(new PilotReport(1, 1, 1, 1, 10), await GetAsync(broker));
        using var client = await broker.OpenSessionAsync(factory.CreateClient());

        foreach (var contact in story.Contacts)
        {
            using var response = await client.DeleteAsync($"/api/contacts/{contact.Id}", CancellationToken);
            response.EnsureSuccessStatusCode();
        }

        // O dia do registro antigo e o de hoje, em que o corretor fez as exclusões.
        Assert.Equal(new PilotReport(0, 0, 0, 2, null), await GetAsync(broker));
    }

    [Fact]
    public async Task What_an_erasure_left_behind_does_not_count()
    {
        var broker = await CreateBrokerAsync();
        var story = FullStory(broker, waitSeconds: 10);
        Assert.All(story.Contacts, contact => contact.Erase(Noon));
        await SaveAsync([.. story.Entities, .. story.Conversations.Select(item => Sent(item, Noon.AddDays(9), MessageAuthor.Broker))]);

        Assert.Equal(new PilotReport(0, 0, 0, 1, null), await GetAsync(broker));
    }

    /// <summary>Um cliente antigo que voltou e avançou, um novo que foi atendido e um dia de uso.</summary>
    private (Contact[] Contacts, Conversation[] Conversations, object[] Entities) FullStory(TestBroker broker, int waitSeconds)
    {
        var (old, oldConversation) = NewContact(broker);
        var (lead, leadConversation) = NewContact(broker);

        return (
            [old, lead],
            [oldConversation, leadConversation],
            [
                old, oldConversation, lead, leadConversation,
                .. Reactivate(broker, old, oldConversation, Noon), Received(oldConversation, Noon.AddMinutes(5)),
                .. Move(old, Noon.AddDays(1), Stage.Visit, Stage.Negotiation),
                Received(leadConversation, Noon), Sent(leadConversation, Noon.AddSeconds(waitSeconds)),
                Audit(broker, AuditActor.Broker, Noon),
            ]);
    }

    private Task<TestBroker> CreateBrokerAsync() => TestBroker.CreateAsync(factory.Services);

    private async Task<PilotReport> GetAsync(TestBroker broker)
    {
        using var client = await broker.OpenSessionAsync(factory.CreateClient());
        return (await client.GetFromJsonAsync<PilotReport>(Route, CancellationToken))!;
    }

    private static (int Contacts, int Visits, int Proposals) Reactivation(PilotReport report) =>
        (report.ReactivatedContacts, report.VisitsFromReactivation, report.ProposalsFromReactivation);

    private (Contact Contact, Conversation Conversation) NewContact(TestBroker broker)
    {
        Assert.True(PhoneNumber.TryParse($"8899999{++_phones:0000}", out var phone));
        var contact = Contact.Create(broker.Id, "Maria Exemplo", phone, null, Noon.AddYears(-1));
        return (contact, new Conversation { ContactId = contact.Id, CreatedAt = Noon.AddYears(-1) });
    }

    private object[] Lead(TestBroker broker, Func<Conversation, Message[]> write)
    {
        var (contact, conversation) = NewContact(broker);
        return [contact, conversation, .. write(conversation)];
    }

    /// <summary>A mensagem do lote, no estado em que o WhatsApp a deixou.</summary>
    private static object[] Reactivate(
        TestBroker broker,
        Contact contact,
        Conversation conversation,
        DateTimeOffset at,
        MessageStatus status = MessageStatus.Delivered)
    {
        var batch = new ReactivationBatch { BrokerId = broker.Id, CreatedAt = at };
        var item = new ReactivationItem { BatchId = batch.Id, ContactId = contact.Id };
        var template = Template(conversation, at, status);
        item.Start(template.Id);
        return [batch, item, template];
    }

    /// <summary>Uma passagem por hora, a partir de <paramref name="at"/>.</summary>
    private static StageChange[] Move(Contact contact, DateTimeOffset at, params Stage[] stages) =>
        [.. stages.Select((stage, hour) => contact.MoveTo(stage, null, AuditActor.Broker, at.AddHours(hour))!)];

    private static AuditEntry Audit(TestBroker broker, AuditActor actor, DateTimeOffset at) => new()
    {
        BrokerId = broker.Id,
        Actor = actor,
        Action = AuditAction.Updated,
        Entity = nameof(Contact),
        EntityId = Guid.NewGuid(),
        OccurredAt = at,
    };

    private static Message Received(Conversation conversation, DateTimeOffset at) =>
        NewMessage(conversation, MessageAuthor.Contact, MessageType.Text, MessageStatus.Received, at);

    private static Message Sent(
        Conversation conversation,
        DateTimeOffset at,
        MessageAuthor author = MessageAuthor.Ai,
        MessageStatus status = MessageStatus.Sent) =>
        NewMessage(conversation, author, MessageType.Text, status, at);

    private static Message Template(
        Conversation conversation, DateTimeOffset at, MessageStatus status = MessageStatus.Sent) =>
        NewMessage(conversation, MessageAuthor.Ai, MessageType.Template, status, at);

    private static Message NewMessage(
        Conversation conversation, MessageAuthor author, MessageType type, MessageStatus status, DateTimeOffset at) => new()
        {
            ConversationId = conversation.Id,
            Author = author,
            Type = type,
            Body = "Teste",
            Status = status,
            SentAt = at,
            CreatedAt = at,
        };

    private static async Task SaveAsync(params object[] entities)
    {
        await using var context = TestDatabase.CreateContext();
        context.AddRange(entities);
        await context.SaveChangesAsync(CancellationToken);
    }
}
