using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Application.Conversations;
using Crimo.Application.Jobs;
using Crimo.Application.Reactivation;
using Crimo.Application.Reports;
using Crimo.Domain;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Domain.Reactivation;
using Crimo.Infrastructure.Jobs;
using Crimo.IntegrationTests.Auth;
using Crimo.IntegrationTests.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Reactivation;

/// <summary>Lote de retomada que o corretor inicia (RF-012, RN-004, RN-005, RN-019, MC-09 e MC-10).</summary>
public sealed class BatchTests(CrimoApiFactory factory) : ConversationTestBase(factory)
{
    private const string Route = "/api/reactivation/batches";
    private const string TemplateRoute = "/api/reactivation/template";
    private const string ChangedText = "O texto da mensagem mudou depois que você aprovou o envio.";

    private readonly HashSet<Guid> _done = [];
    private int _phones = 100;

    [Fact]
    public async Task MC09_Each_contact_of_the_batch_receives_the_template_once()
    {
        await GoToMorningAsync();
        var contacts = await AddAsync(3);
        contacts.Add(await AddOneAsync(contact => contact.MoveTo(Stage.Lost, "Sem renda", AuditActor.Broker, Clock.GetUtcNow())));
        using var client = await LogInAsync();

        await StartAsync(client, contacts);

        Assert.Empty(Gateway.Sent);
        Assert.Equal("Sending", (await LatestAsync(client)).GetProperty("status").GetString());
        Assert.Empty(await CandidatesAsync(client));
        var times = (await JobsAsync(ReactivationJob.Type)).Select(job => job.RunAt).Order().ToList();
        Assert.Equal(Enumerable.Range(0, 4).Select(minute => Clock.GetUtcNow().AddMinutes(minute)), times);

        Assert.Equal([1, 1, 1, 1], await RunByTheClockAsync(minutes: 5));
        await RunBatchAsync();

        Assert.Equal(4, Gateway.Sent.Count);
        Assert.All(Gateway.Sent, sent => Assert.Equal($"modelo {MessageTemplate.Reactivation}", sent.Text));
        Assert.Equal(contacts.Select(contact => contact.Phone).Order(), Gateway.Sent.Select(sent => sent.Recipient.Phone).Order());
        var batch = await LatestAsync(client);
        Assert.Equal("Finished", batch.GetProperty("status").GetString());
        Assert.All(Items(batch), item => Assert.Equal("Sent", item.Status));
        Assert.Empty(await CandidatesAsync(client));
    }

    [Theory]
    [InlineData("sem aceite", "Falta registrar o aceite.")]
    [InlineData("conversou há pouco", "Há cliente que não está mais na lista de antigos.")]
    [InlineData("de outro corretor", "Há cliente que não está mais na lista de antigos.")]
    public async Task MC10_One_contact_who_can_not_receive_stops_the_whole_batch(string problem, string reason)
    {
        var good = await AddOneAsync();
        var other = await TestBroker.CreateAsync(Factory.Services);
        var bad = problem switch
        {
            "sem aceite" => await AddOneAsync(hasConsent: false),
            "de outro corretor" => await AddOneAsync(brokerId: other.Id),
            _ => await AddOneAsync(contact => contact.RegisterMessage(Clock.GetUtcNow())),
        };
        using var client = await LogInAsync();

        using var response = await PostAsync(client, [good.Id, bad.Id]);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(reason, body.GetProperty("detail").GetString());
        Assert.Equal(bad.Id, Assert.Single(body.GetProperty("contactIds").EnumerateArray()).GetGuid());
        Assert.Empty(await JobsAsync(ReactivationJob.Type));
        using var latest = await client.GetAsync($"{Route}/latest", CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, latest.StatusCode);
    }

    [Fact]
    public async Task Without_an_approved_template_the_batch_does_not_start()
    {
        Gateway.Templates.Clear();
        var contact = await AddOneAsync();
        using var client = await LogInAsync();

        using var response = await PostAsync(client, [contact.Id]);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task The_text_the_broker_reads_is_the_one_the_contact_receives()
    {
        await GoToMorningAsync();
        ChangeTemplate("Olá!\r\n\r\n<b>Ainda</b> procura \"imóvel\"? 🏠");
        var contact = await AddOneAsync();
        using var client = await LogInAsync();

        var body = (await client.GetFromJsonAsync<JsonElement>(TemplateRoute, CancellationToken)).GetProperty("body").GetString();
        using var response = await PostAsync(client, [contact.Id], body);
        await RunBatchAsync();

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Single(Gateway.Sent);
        Assert.Equal("Olá!\r\n\r\n<b>Ainda</b> procura \"imóvel\"? 🏠", body);
        await using var context = TestDatabase.CreateContext();
        var message = await context.Messages.SingleAsync(
            message => context.Conversations.Any(item => item.Id == message.ConversationId && item.ContactId == contact.Id),
            CancellationToken);
        Assert.Equal(body, message.Body);
    }

    [Theory]
    [InlineData("sem modelo", "Falta um modelo aprovado pelo WhatsApp.")]
    [InlineData("sem número", "Falta ligar o número do WhatsApp.")]
    public async Task Without_what_is_needed_to_send_there_is_no_text_and_no_batch(string problem, string reason)
    {
        var contact = await AddOneAsync();
        using var client = await LogInAsync();

        if (problem == "sem modelo")
        {
            Gateway.Templates.RemoveAll(template => template.Name == MessageTemplate.Reactivation);
        }
        else
        {
            await using var context = TestDatabase.CreateContext();
            await context.Users.Where(broker => broker.Id == Broker.Id).ExecuteUpdateAsync(
                set => set.SetProperty(broker => broker.WhatsAppPhoneNumberId, (string?)null), CancellationToken);
        }

        using var template = await client.GetAsync(TemplateRoute, CancellationToken);
        using var batch = await PostAsync(client, [contact.Id]);

        foreach (var response in new[] { template, batch })
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            var problemBody = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
            Assert.Equal(reason, problemBody.GetProperty("detail").GetString());
        }

        Assert.Empty(await JobsAsync(ReactivationJob.Type));
    }

    [Fact]
    public async Task When_WhatsApp_does_not_answer_the_list_still_opens_and_nothing_is_sent()
    {
        Gateway.FailsToList = true;
        var contact = await AddOneAsync();
        using var client = await LogInAsync();

        using var template = await client.GetAsync(TemplateRoute, CancellationToken);
        using var batch = await PostAsync(client, [contact.Id]);

        Assert.Equal(HttpStatusCode.InternalServerError, template.StatusCode);
        Assert.Equal(HttpStatusCode.InternalServerError, batch.StatusCode);
        Assert.Single(await CandidatesAsync(client));
        Assert.Empty(await JobsAsync(ReactivationJob.Type));
    }

    [Fact]
    public async Task Text_is_only_shown_with_a_session()
    {
        using var client = Factory.CreateClient();

        using var response = await client.GetAsync(TemplateRoute, CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.BadRequest)]
    [InlineData("", HttpStatusCode.BadRequest)]
    [InlineData("Texto antigo", HttpStatusCode.Conflict)]
    public async Task Batch_does_not_start_without_the_current_text(string? templateBody, HttpStatusCode expected)
    {
        var contact = await AddOneAsync();
        using var client = await LogInAsync();

        using var response = await PostAsync(client, [contact.Id], templateBody);

        Assert.Equal(expected, response.StatusCode);
        Assert.Empty(await JobsAsync(ReactivationJob.Type));
    }

    [Fact]
    public async Task Text_approved_at_night_still_counts_in_the_morning()
    {
        await GoToMorningAsync();
        Clock.Advance(TimeSpan.FromHours(14));
        var contact = await AddOneAsync();
        using var client = await LogInAsync();
        await StartAsync(client, [contact]);
        var early = Assert.Single(await JobsAsync(ReactivationJob.Type));
        // Antes da hora, o trabalho volta para a fila e precisa levar o texto junto.
        await RunAsync(early);
        var postponed = Assert.Single(await JobsAsync(ReactivationJob.Type), job => job.Id != early.Id);
        Clock.Advance(BrokerCalendar.NextSendingTime(Clock.GetUtcNow()) - Clock.GetUtcNow());
        ChangeTemplate("Outro texto");

        await RunAsync(postponed);
        await DeliverAsync();

        Assert.Empty(Gateway.Sent);
        Assert.Equal(("NotSent", ChangedText), Assert.Single(Items(await LatestAsync(client))));
    }

    [Fact]
    public async Task Batch_started_before_the_text_was_kept_is_still_sent()
    {
        await GoToMorningAsync();
        var contact = await AddOneAsync();
        using var client = await LogInAsync();
        await StartAsync(client, [contact]);
        var job = Assert.Single(await JobsAsync(ReactivationJob.Type));
        var itemId = JsonSerializer.Deserialize<JsonElement>(job.Payload).GetProperty("itemId").GetGuid();

        await RunAsync(new Job
        {
            Type = job.Type,
            Payload = JsonSerializer.Serialize(new { itemId }),
            RunAt = job.RunAt,
            CreatedAt = job.CreatedAt,
        });
        await DeliverAsync();

        Assert.Single(Gateway.Sent);
    }

    [Fact]
    public async Task With_the_daily_limit_reached_the_batch_does_not_start()
    {
        var contact = await AddOneAsync();
        await ReachSpendLimitAsync();
        using var client = await LogInAsync();

        using var response = await PostAsync(client, [contact.Id]);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("limite de gasto", await response.Content.ReadAsStringAsync(CancellationToken));
        Assert.Empty(await JobsAsync(ReactivationJob.Type));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    public async Task Batch_is_never_empty_nor_large(int size)
    {
        using var client = await LogInAsync();

        using var response = await PostAsync(client, [.. Enumerable.Range(0, size).Select(_ => Guid.NewGuid())]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Two_taps_start_a_single_batch()
    {
        var contacts = await AddAsync(3);
        using var client = await LogInAsync();
        Guid[] ids = [.. contacts.Select(contact => contact.Id)];

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PostAsync(client, ids)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Accepted);
        Assert.Equal(3, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(3, (await JobsAsync(ReactivationJob.Type)).Count);
    }

    [Fact]
    public async Task Refusals_interrupt_the_rest_of_the_batch()
    {
        await GoToMorningAsync();
        var contacts = await AddAsync(4);
        using var client = await LogInAsync();
        await StartAsync(client, contacts);
        var jobs = await JobsAsync(ReactivationJob.Type);
        await RunAsync(jobs[0]);
        Clock.Advance(TimeSpan.FromMinutes(1));
        await RunAsync(jobs[1]);
        Clock.Advance(TimeSpan.FromMinutes(1));
        await RefuseAsync(contacts[0].Id);
        await RunAsync(jobs[2]);
        await RefuseAsync(contacts[1].Id);

        await RunAsync(jobs[3]);
        await DeliverAsync();

        var batch = await LatestAsync(client);
        Assert.Equal("Interrupted", batch.GetProperty("status").GetString());
        Assert.Contains("O lote parou", Assert.Single(Items(batch), item => item.Reason?.StartsWith("O lote", StringComparison.Ordinal) == true).Reason);
        Assert.DoesNotContain(Gateway.Sent, sent => sent.Recipient.Phone == contacts[0].Phone || sent.Recipient.Phone == contacts[1].Phone);
    }

    [Fact]
    public async Task Who_refused_and_had_the_data_erased_still_counts_to_interrupt_the_batch()
    {
        await GoToMorningAsync();
        var contacts = await AddAsync(4);
        using var client = await LogInAsync();
        await StartAsync(client, contacts);
        var jobs = await JobsAsync(ReactivationJob.Type);
        Clock.Advance(TimeSpan.FromSeconds(1));

        foreach (var contact in contacts.Take(2))
        {
            await RunAsync(jobs[contacts.IndexOf(contact)]);
            await RefuseAsync(contact.Id);
            using var erased = await client.DeleteAsync($"/api/contacts/{contact.Id}", CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, erased.StatusCode);
            Clock.Advance(ReactivationBatch.Interval);
        }

        await RunAsync(jobs[2]);

        var batch = await LatestAsync(client);
        Assert.Equal("Interrupted", batch.GetProperty("status").GetString());
        // Itens criados no mesmo milissegundo não têm ordem certa.
        Assert.Equal(["NotSent", "Waiting"], Items(batch).Select(item => item.Status).Order());
    }

    [Fact]
    public async Task Batch_of_erased_contacts_is_not_shown()
    {
        await GoToMorningAsync();
        var contact = await AddOneAsync();
        using var client = await LogInAsync();
        await StartAsync(client, [contact]);
        var job = Assert.Single(await JobsAsync(ReactivationJob.Type));

        using var erased = await client.DeleteAsync($"/api/contacts/{contact.Id}", CancellationToken);
        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        using var latest = await client.GetAsync($"{Route}/latest", CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, latest.StatusCode);
    }

    [Theory]
    [InlineData("recusou", "O cliente pediu para não receber mensagens.")]
    [InlineData("comprou", "O cliente está em Venda concluída.")]
    [InlineData("voltou a conversar", "Já voltou a conversar.")]
    [InlineData("IA desligada", "A IA está desligada.")]
    [InlineData("sem modelo", "Falta um modelo aprovado pelo WhatsApp.")]
    [InlineData("texto mudou", ChangedText)]
    [InlineData("limite de gasto", "O limite de gasto do dia foi atingido.")]
    [InlineData("falhou", "O sistema falhou.")]
    public async Task Situation_is_checked_again_when_the_turn_comes(string problem, string reason)
    {
        await GoToMorningAsync();
        var contact = await AddOneAsync();
        using var client = await LogInAsync();
        await StartAsync(client, [contact]);
        Clock.Advance(TimeSpan.FromSeconds(5));
        await ChangeAsync(problem, contact.Id);

        await RunAsync(Assert.Single(await JobsAsync(ReactivationJob.Type)), giveUp: problem == "falhou");
        await DeliverAsync();

        Assert.Empty(Gateway.Sent);
        var item = Assert.Single(Items(await LatestAsync(client)));
        Assert.Equal(("NotSent", reason), (item.Status, item.Reason));
    }

    [Fact]
    public async Task Batch_started_at_night_leaves_in_the_morning()
    {
        await GoToMorningAsync();
        Clock.Advance(TimeSpan.FromHours(14));
        var contact = await AddOneAsync();
        using var client = await LogInAsync();

        await StartAsync(client, [contact]);
        var job = Assert.Single(await JobsAsync(ReactivationJob.Type));
        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        var opening = BrokerCalendar.NextSendingTime(Clock.GetUtcNow());
        Assert.All(await JobsAsync(ReactivationJob.Type), item => Assert.Equal(opening, item.RunAt));

        Clock.Advance(opening - Clock.GetUtcNow());
        await RunBatchAsync();

        Assert.Single(Gateway.Sent);
    }

    [Theory]
    [InlineData("passa das 20 h")]
    [InlineData("servidor parado")]
    public async Task Delayed_messages_still_leave_one_per_minute(string delay)
    {
        await GoToMorningAsync();
        var isLate = delay == "passa das 20 h";

        if (isLate)
        {
            // 19h58: duas mensagens saem hoje, e quatro ficam para amanhã.
            Clock.Advance(TimeSpan.FromHours(11) - TimeSpan.FromMinutes(2));
        }

        var contacts = await AddAsync(6);
        using var client = await LogInAsync();
        await StartAsync(client, contacts);

        if (isLate)
        {
            Assert.Equal([1, 1], await RunByTheClockAsync(minutes: 10));
            Clock.Advance(BrokerCalendar.NextSendingTime(Clock.GetUtcNow()) - Clock.GetUtcNow());
            Assert.Equal([1, 1, 1, 1], await RunByTheClockAsync(minutes: 10));
        }
        else
        {
            Clock.Advance(TimeSpan.FromHours(1));
            Assert.Equal([1, 1, 1, 1, 1, 1], await RunByTheClockAsync(minutes: 10));
        }

        Assert.Equal(6, Gateway.Sent.Select(sent => sent.Recipient.Phone).Distinct().Count());
    }

    [Fact]
    public async Task Message_that_WhatsApp_refuses_is_shown_as_not_sent()
    {
        await GoToMorningAsync();
        var contact = await AddOneAsync();
        using var client = await LogInAsync();
        await StartAsync(client, [contact]);
        await RunAsync(Assert.Single(await JobsAsync(ReactivationJob.Type)));
        Assert.Equal("Waiting", Assert.Single(Items(await LatestAsync(client))).Status);

        await DeliverAsync(giveUp: true);

        Assert.Equal(("NotSent", "A mensagem não saiu."), Assert.Single(Items(await LatestAsync(client))));
    }

    [Fact]
    public async Task Answer_and_visit_after_the_batch_enter_the_pilot_report()
    {
        await GoToMorningAsync();
        var contacts = await AddAsync(2);
        using var client = await LogInAsync();
        await StartAsync(client, contacts);
        await RunByTheClockAsync(minutes: 3);

        using var received = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            Broker.PhoneNumberId,
            [WhatsAppEvents.Text(WhatsAppEvents.NewId(), "Oi, ainda procuro", Clock.GetUtcNow(), from: contacts[0].Phone![1..])]));
        Clock.Advance(TimeSpan.FromHours(1));

        foreach (var contact in contacts)
        {
            using var moved = await client.PutAsJsonAsync(
                $"/api/contacts/{contact.Id}/stage", new { stage = "Visit" }, CancellationToken);
            Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, received.StatusCode);
        // Os dois receberam e foram para Visita, mas só um respondeu. O dia de uso é o do lote e das mudanças de etapa.
        Assert.Equal(
            new PilotReport(1, 1, 0, 1, MedianFirstResponseSeconds: null),
            await client.GetFromJsonAsync<PilotReport>("/api/reports/pilot", CancellationToken));
    }

    [Theory]
    [InlineData("a IA leu o pedido")]
    [InlineData("o corretor registrou a recusa")]
    public async Task Who_only_asked_to_stop_after_the_batch_stays_out_of_the_pilot_report(string refusal)
    {
        await GoToMorningAsync();
        var contact = await AddOneAsync();
        using var client = await LogInAsync();
        await StartAsync(client, [contact]);
        await RunByTheClockAsync(minutes: 2);

        using var received = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            Broker.PhoneNumberId,
            [WhatsAppEvents.Text(
                WhatsAppEvents.NewId(), "Para de me mandar mensagem", Clock.GetUtcNow(), from: contact.Phone![1..])]));
        Assert.Equal(HttpStatusCode.OK, received.StatusCode);
        Clock.Advance(TimeSpan.FromMinutes(1));

        if (refusal == "a IA leu o pedido")
        {
            await RunAsync(Assert.Single(await JobsAsync(AnswerConversationJob.Type)));
        }
        else
        {
            using var registered = await client.PutAsJsonAsync(
                $"/api/contacts/{contact.Id}/consent", new { status = "Revoked", origin = "Pediu no WhatsApp" }, CancellationToken);
            Assert.True(registered.IsSuccessStatusCode);
        }

        await using var context = TestDatabase.CreateContext();
        Assert.Equal(ConsentStatus.Revoked, (await context.Contacts.SingleAsync(item => item.Id == contact.Id, CancellationToken)).Consent);
        var report = await client.GetFromJsonAsync<PilotReport>("/api/reports/pilot", CancellationToken);
        Assert.Equal(0, report!.ReactivatedContacts);
    }

    private Task<HttpClient> LogInAsync() => Broker.OpenSessionAsync(Factory.CreateClient());

    /// <summary>Amanhã às 9 horas, dentro do horário de envio.</summary>
    private Task GoToMorningAsync()
    {
        Clock.Advance(BrokerCalendar.TomorrowMorning(Clock.GetUtcNow()) - Clock.GetUtcNow());
        return Task.CompletedTask;
    }

    private async Task<List<Contact>> AddAsync(int count)
    {
        var contacts = new List<Contact>();

        for (var number = 0; number < count; number++)
        {
            contacts.Add(await AddOneAsync());
        }

        return contacts;
    }

    /// <summary>Cliente que conversou há sete meses.</summary>
    private async Task<Contact> AddOneAsync(Action<Contact>? change = null, bool hasConsent = true, Guid? brokerId = null)
    {
        var longAgo = Clock.GetUtcNow().AddMonths(-7);
        Assert.True(PhoneNumber.TryParse($"8899999{++_phones:0000}", out var phone));
        var contact = Contact.Create(brokerId ?? Broker.Id, "Maria Exemplo", phone, null, longAgo);
        contact.RegisterMessage(longAgo);

        if (hasConsent)
        {
            contact.RegisterConsent(ConsentStatus.Granted, "Teste", longAgo);
        }

        change?.Invoke(contact);
        await using var context = TestDatabase.CreateContext();
        context.Add(contact);
        await context.SaveChangesAsync(CancellationToken);
        return contact;
    }

    private Task RefuseAsync(Guid contactId) => ChangeAsync("recusou", contactId);

    private async Task ChangeAsync(string problem, Guid contactId)
    {
        await using var context = TestDatabase.CreateContext();
        var contact = await context.Contacts.SingleAsync(item => item.Id == contactId, CancellationToken);

        switch (problem)
        {
            case "recusou":
                contact.RegisterConsent(ConsentStatus.Revoked, "Teste", Clock.GetUtcNow());
                break;
            case "comprou":
                contact.MoveTo(Stage.Won, null, AuditActor.Broker, Clock.GetUtcNow());
                break;
            case "voltou a conversar":
                contact.RegisterMessage(Clock.GetUtcNow());
                break;
            case "IA desligada":
                context.Add(new AiSettings { BrokerId = Broker.Id, IsEnabled = false });
                break;
            case "limite de gasto":
                await ReachSpendLimitAsync();
                break;
            case "sem modelo":
                Gateway.Templates.Clear();
                break;
            case "texto mudou":
                ChangeTemplate("Outro texto");
                break;
        }

        await context.SaveChangesAsync(CancellationToken);
    }

    private void ChangeTemplate(string body)
    {
        Gateway.Templates.RemoveAll(template => template.Name == MessageTemplate.Reactivation);
        Gateway.Templates.Add(new MessageTemplate(MessageTemplate.Reactivation, body));
    }

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client, Guid[] contactIds, string? templateBody = "Ainda procura imóvel?") =>
        client.PostAsJsonAsync(Route, new { contactIds, templateBody }, CancellationToken);

    private static async Task StartAsync(HttpClient client, List<Contact> contacts)
    {
        using var response = await PostAsync(client, [.. contacts.Select(contact => contact.Id)]);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    private static Task<JsonElement> LatestAsync(HttpClient client) =>
        client.GetFromJsonAsync<JsonElement>($"{Route}/latest", CancellationToken);

    private static List<(string? Status, string? Reason)> Items(JsonElement batch) =>
        [.. batch.GetProperty("items").EnumerateArray().Select(item =>
            (item.GetProperty("status").GetString(), item.GetProperty("reason").GetString()))];

    private static async Task<List<JsonElement>> CandidatesAsync(HttpClient client) =>
        [.. (await client.GetFromJsonAsync<JsonElement>("/api/reactivation/candidates", CancellationToken))
            .GetProperty("items").EnumerateArray()];

    /// <summary>Roda como a fila, só o que já venceu, e diz quantas mensagens saíram em cada minuto com envio.</summary>
    private async Task<List<int>> RunByTheClockAsync(int minutes)
    {
        var perMinute = new List<int>();

        for (var minute = 0; minute < minutes; minute++)
        {
            var before = Gateway.Sent.Count;

            foreach (var job in (await JobsAsync(ReactivationJob.Type)).Where(job => job.RunAt <= Clock.GetUtcNow()))
            {
                if (_done.Add(job.Id))
                {
                    await RunAsync(job);
                }
            }

            await DeliverAsync();
            perMinute.Add(Gateway.Sent.Count - before);
            Clock.Advance(ReactivationBatch.Interval);
        }

        return [.. perMinute.Where(count => count > 0)];
    }

    private async Task RunBatchAsync()
    {
        foreach (var job in await JobsAsync(ReactivationJob.Type))
        {
            await RunAsync(job);
        }

        await DeliverAsync();
    }

    private async Task DeliverAsync(bool giveUp = false)
    {
        foreach (var job in await JobsAsync(SendTemplateJob.Type))
        {
            await RunAsync(job, giveUp);
        }
    }

    private async Task RunAsync(Job job, bool giveUp = false)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetServices<IJobHandler>().Single(handler => handler.Type == job.Type);
        var payload = JsonSerializer.Deserialize<JsonElement>(job.Payload);
        await (giveUp ? handler.GiveUpAsync(payload, CancellationToken) : handler.HandleAsync(payload, CancellationToken));
    }

    /// <summary>Só os trabalhos dos clientes deste corretor, na ordem em que devem rodar.</summary>
    private async Task<List<Job>> JobsAsync(string type)
    {
        await using var context = TestDatabase.CreateContext();
        var ids = type == ReactivationJob.Type
            ? await context.ReactivationItems
                .Where(item => context.Contacts.Any(c => c.Id == item.ContactId && c.BrokerId == Broker.Id))
                .Select(item => item.Id).ToListAsync(CancellationToken)
            : await context.Conversations
                .Where(item => context.Contacts.Any(c => c.Id == item.ContactId && c.BrokerId == Broker.Id))
                .Select(item => item.Id).ToListAsync(CancellationToken);
        var jobs = await context.Jobs.Where(job => job.Type == type).ToListAsync(CancellationToken);
        return [.. jobs
            .Where(job => ids.Any(id => job.Payload.Contains(id.ToString(), StringComparison.Ordinal)))
            .OrderBy(job => job.RunAt)];
    }
}
