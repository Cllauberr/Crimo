using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Api.Auth;
using Crimo.Api.Conversations;
using Crimo.Application.Assistant;
using Crimo.Application.Conversations;
using Crimo.Application.Jobs;
using Crimo.Domain;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Infrastructure.Jobs;
using Crimo.Infrastructure.Persistence;
using Crimo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

namespace Crimo.IntegrationTests.Conversations;

/// <summary>Nome, telefone e texto não chegam aos logs, nem quando algo dá errado (RNF-010).</summary>
public sealed class PersonalDataLogTests : ConversationTestBase
{
    private readonly LogCollector _logs;
    private readonly FailingDatabase _database;
    private readonly string _secret;
    private readonly string _phone = $"889{Random.Shared.Next(10_000_000, 99_999_999)}";

    public PersonalDataLogTests(CrimoApiFactory factory)
        : this(factory, new LogCollector(), new FailingDatabase($"segredo{Guid.NewGuid():N}"))
    {
    }

    private PersonalDataLogTests(CrimoApiFactory factory, LogCollector logs, FailingDatabase database)
        : base(factory, services => services
            // Tudo o que existe para registrar, e não só o que aparece por padrão.
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(logs))
            .ConfigureDbContext<CrimoDbContext>(options => options.AddInterceptors(database)))
    {
        _logs = logs;
        _database = database;
        _secret = database.Secret;
    }

    [Fact]
    public async Task No_flow_writes_personal_data_to_the_logs()
    {
        Clock.Advance(BrokerCalendar.TomorrowMorning(Clock.GetUtcNow()) - Clock.GetUtcNow());
        using var client = await Broker.OpenSessionAsync(Factory.CreateClient());
        var id = await StartConversationAsync(client);

        foreach (var (route, response) in await UseEveryRouteAsync(client, id))
        {
            Assert.True(response.IsSuccessStatusCode, $"{route}: {response.StatusCode}");
            response.Dispose();
        }

        foreach (var file in new[] { "contacts", "history" })
        {
            Assert.Contains(_secret, await client.GetStringAsync($"/api/exports/{file}", CancellationToken));
        }

        await SendBatchAsync(client);
        // Depois da data da retomada, para ela sair também.
        Clock.Advance(TimeSpan.FromDays(3));
        var types = await RunJobsAsync();
        Assert.Superset(
            new HashSet<string> { "AnswerConversation", "SendMessage", "NotifyHandoff", "FollowUp", "SendTemplate", "Reactivate" },
            types);
        Assert.NotEmpty(Gateway.Sent);

        using var duplicate = await client.PostAsJsonAsync("/api/contacts", new { name = _secret, phone = _phone }, CancellationToken);
        using var invalid = await client.PostAsJsonAsync("/api/contacts", new { name = _secret, phone = _secret }, CancellationToken);
        using var wrongType = await client.PostAsJsonAsync("/api/contacts", new { name = new { _secret } }, CancellationToken);
        using var malformed = await WhatsAppEvents.SendRawAsync(client, $"{{\"{_secret}\": {_phone}");
        using var incomplete = await WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            Broker.PhoneNumberId, [new { from = _phone, type = "text", text = new { body = _secret } }]));
        using var unsigned = await WhatsAppEvents.SendRawAsync(client, _secret, signature: "sha256=00");
        using var erased = await client.DeleteAsync($"/api/contacts/{id}", CancellationToken);
        Assert.Equal(
            [
                HttpStatusCode.Conflict, HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.BadRequest,
                HttpStatusCode.OK, HttpStatusCode.Unauthorized, HttpStatusCode.NoContent,
            ],
            new[] { duplicate, invalid, wrongType, malformed, incomplete, unsigned, erased }.Select(item => item.StatusCode));

        AssertLogsAreClean();
    }

    [Fact]
    public async Task Failure_in_any_route_is_logged_without_personal_data()
    {
        using var client = await Broker.OpenSessionAsync(Factory.CreateClient());
        var id = await StartConversationAsync(client);
        _database.IsFailing = true;

        foreach (var (route, response) in await UseEveryRouteAsync(client, id))
        {
            var body = await response.Content.ReadAsStringAsync(CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.InternalServerError, $"{route}: {response.StatusCode}");
            Assert.DoesNotContain(_secret, body);
            Assert.DoesNotContain(_phone[3..], body);

            // Com o código da resposta dá para achar o erro, o tipo dele e onde aconteceu.
            var traceId = JsonDocument.Parse(body).RootElement.GetProperty("traceId").GetString()!;
            Assert.Contains(_logs.Entries, entry =>
                entry.Contains($"Pedido: {traceId}")
                && entry.Contains("Npgsql.PostgresException 22001")
                && entry.Contains("Crimo.Application.")
                && entry.Contains(".cs:"));
            response.Dispose();
        }

        AssertLogsAreClean();
    }

    /// <summary>Erro de verdade do PostgreSQL, com a opção que põe os valores na mensagem.</summary>
    [Fact]
    public async Task Refusal_by_the_database_is_logged_without_personal_data()
    {
        Assert.True(PhoneNumber.TryParse(_phone, out var phone));
        await using var scope = Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CrimoDbContext>();
        context.Database.SetConnectionString($"{TestDatabase.ConnectionString};Include Error Detail=true");
        context.AddRange(
            Contact.Create(Broker.Id, _secret, phone, null, Clock.GetUtcNow()),
            Contact.Create(Broker.Id, _secret, phone, null, Clock.GetUtcNow()));

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(CancellationToken));

        Assert.Contains(_phone[3..], error.ToString());
        Assert.Contains(_logs.Entries, entry => entry.Contains($"PostgresException {PostgresErrorCodes.UniqueViolation} "));
        AssertLogsAreClean();
    }

    [Fact]
    public async Task Terminal_commands_and_login_do_not_write_personal_data_to_the_logs()
    {
        var email = $"{_secret}@exemplo.test";
        const string password = "senha ficticia 123";
        using var broker = new StringReader($"{_secret}\n{email}\n{password}\n");
        using var repeated = new StringReader($"{_secret}\n{email}\n{password}\n");
        // Sem resposta da IA: a fila não roda aqui, e a conversa termina na linha vazia.
        using var contact = new StringReader($"{email}\n{_secret}\n{_phone}\n{_secret}\n\n");
        using var client = Factory.CreateClient();

        Assert.Equal(0, await CreateBrokerCommand.RunAsync(Factory.Services, broker, TextWriter.Null));
        Assert.Equal(1, await CreateBrokerCommand.RunAsync(Factory.Services, repeated, TextWriter.Null));
        Assert.Equal(0, await SimulateContactCommand.RunAsync(Factory.Services, client, contact, TextWriter.Null));

        // A sexta tentativa já encontra o acesso bloqueado.
        for (var attempt = 0; attempt < 6; attempt++)
        {
            using var refused = await client.PostAsJsonAsync(
                "/api/auth/login", new { email, password = _phone }, CancellationToken);
            Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        }

        _database.IsFailing = true;
        using var failed = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, CancellationToken);
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);

        AssertLogsAreClean();
    }

    private void AssertLogsAreClean()
    {
        Assert.NotEmpty(_logs.Entries);
        Assert.DoesNotContain(_logs.Entries, entry =>
            entry.Contains(_secret, StringComparison.OrdinalIgnoreCase)
            || entry.Contains(_phone[3..])
            || entry.Contains(Broker.Email, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>O cliente escreve, e a IA anota um dado e chama o corretor.</summary>
    private async Task<Guid> StartConversationAsync(HttpClient client)
    {
        Assistant.Reply = request => new AssistantReply
        {
            Text = _secret,
            Facts = [new ExtractedFact(FactKind.Region, _secret, request.History[^1].Id)],
            Handoff = new HandoffRequest(HandoffReason.RequestedHuman, _secret),
        };
        await SubscribeAsync(client);
        using var received = await ReceiveFromWebhookAsync(client);
        Assert.Equal(HttpStatusCode.OK, received.StatusCode);
        await RunJobsAsync();
        await using var context = TestDatabase.CreateContext();
        return await context.Contacts.Where(contact => contact.BrokerId == Broker.Id)
            .Select(contact => contact.Id).SingleAsync(CancellationToken);
    }

    private static async Task SubscribeAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/push-subscriptions",
            new
            {
                endpoint = $"https://fcm.googleapis.com/fcm/send/{Guid.NewGuid()}",
                keys = new { p256dh = new string('k', 87), auth = new string('a', 22) },
            },
            CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private Task<HttpResponseMessage> ReceiveFromWebhookAsync(HttpClient client) =>
        WhatsAppEvents.SendAsync(client, WhatsAppEvents.Change(
            Broker.PhoneNumberId,
            [WhatsAppEvents.Text(WhatsAppEvents.NewId(), _secret, Clock.GetUtcNow(), $"55{_phone}")],
            [WhatsAppEvents.Profile(_secret, $"55{_phone}")]));

    /// <summary>Cada rota que recebe dado do cliente, uma vez.</summary>
    private async Task<List<(string Route, HttpResponseMessage Response)>> UseEveryRouteAsync(HttpClient client, Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        var factId = await context.ContactFacts.Where(fact => fact.ContactId == id)
            .Select(fact => fact.Id).FirstAsync(CancellationToken);
        var actionId = await context.NextActions.Where(action => action.ContactId == id)
            .Select(action => action.Id).FirstAsync(CancellationToken);
        var route = $"/api/contacts/{id}";
        var others = Enumerable.Range(0, 2).Select(_ => $"889{Random.Shared.Next(10_000_000, 99_999_999)}").ToList();

        return
        [
            ("busca por nome", await client.GetAsync($"/api/contacts?search={_secret}", CancellationToken)),
            ("cadastro", await client.PostAsJsonAsync(
                "/api/contacts", new { name = _secret, phone = others[0], source = _secret }, CancellationToken)),
            ("importação", await client.PostAsJsonAsync(
                "/api/contacts/import",
                new { contacts = new[] { new { name = _secret, phone = others[1], source = _secret } } },
                CancellationToken)),
            ("edição", await client.PatchAsJsonAsync(
                route, new { name = $"Nova {_secret}", source = _secret }, CancellationToken)),
            ("dado da ficha", await client.PatchAsJsonAsync(
                $"{route}/facts/{factId}", new { value = $"Novo {_secret}" }, CancellationToken)),
            ("aceite", await client.PutAsJsonAsync(
                $"{route}/consent", new { status = "Granted", origin = _secret }, CancellationToken)),
            ("mensagem do corretor", await client.PostAsJsonAsync(
                $"{route}/messages", new { body = _secret }, CancellationToken)),
            ("anotação", await client.PatchAsJsonAsync(
                $"/api/next-actions/{actionId}", new { note = _secret }, CancellationToken)),
            ("próxima ação", await client.PostAsJsonAsync(
                $"{route}/next-actions",
                new { type = "FollowUp", dueAt = Clock.GetUtcNow().AddDays(2), note = _secret },
                CancellationToken)),
            ("webhook", await ReceiveFromWebhookAsync(client)),
            ("motivo da perda", await client.PutAsJsonAsync(
                $"{route}/stage", new { stage = "Lost", lostReason = _secret }, CancellationToken)),
        ];
    }

    /// <summary>Lote com um cliente que conversou há sete meses.</summary>
    private async Task SendBatchAsync(HttpClient client)
    {
        var longAgo = Clock.GetUtcNow().AddMonths(-7);
        Assert.True(PhoneNumber.TryParse($"889{Random.Shared.Next(10_000_000, 99_999_999)}", out var phone));
        var contact = Contact.Create(Broker.Id, _secret, phone, null, longAgo);
        contact.RegisterMessage(longAgo);
        contact.RegisterConsent(ConsentStatus.Granted, _secret, longAgo);
        await using var context = TestDatabase.CreateContext();
        context.Add(contact);
        await context.SaveChangesAsync(CancellationToken);

        var templateBody = Gateway.Templates.Single(template => template.Name == MessageTemplate.Reactivation).Body;
        using var response = await client.PostAsJsonAsync(
            "/api/reactivation/batches", new { contactIds = new[] { contact.Id }, templateBody }, CancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    /// <summary>
    /// Faz os trabalhos deste corretor, inclusive os que nascem no caminho, e devolve os tipos deles. A fila de
    /// verdade pegaria também os dos outros testes.
    /// </summary>
    private async Task<HashSet<string>> RunJobsAsync()
    {
        var done = new HashSet<Guid>();
        var types = new HashSet<string>();

        while ((await JobsAsync()).Find(job => !done.Contains(job.Id)) is { } job)
        {
            done.Add(job.Id);
            types.Add(job.Type);
            await using var scope = Factory.Services.CreateAsyncScope();
            using var payload = JsonDocument.Parse(job.Payload);
            await scope.ServiceProvider.GetServices<IJobHandler>().Single(handler => handler.Type == job.Type)
                .HandleAsync(payload.RootElement, CancellationToken);
        }

        return types;
    }

    private async Task<List<Job>> JobsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Jobs.FromSql(
            $"""
            WITH mine AS (SELECT id FROM contact WHERE broker_id = {Broker.Id}),
            owned AS (
                SELECT id FROM conversation WHERE contact_id IN (SELECT id FROM mine)
                UNION ALL
                SELECT handoff.id FROM handoff
                    JOIN conversation ON conversation.id = handoff.conversation_id
                    WHERE conversation.contact_id IN (SELECT id FROM mine)
                UNION ALL
                SELECT id FROM next_action WHERE contact_id IN (SELECT id FROM mine)
                UNION ALL
                SELECT id FROM reactivation_item WHERE contact_id IN (SELECT id FROM mine)
            )
            SELECT * FROM job WHERE coalesce(
                payload ->> 'conversationId',
                payload ->> 'handoffId',
                payload ->> 'actionId',
                payload ->> 'itemId') IN (SELECT id::text FROM owned)
            """)
            .AsNoTracking().OrderBy(job => job.RunAt).ToListAsync(CancellationToken);
    }

    /// <summary>Recusa todo comando que leva dado do cliente, com os valores na mensagem, no pior caso possível.</summary>
    private sealed class FailingDatabase(string secret) : DbCommandInterceptor
    {
        public string Secret => secret;

        public bool IsFailing { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            var values = string.Join(' ', command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value));

            if (IsFailing && values.Contains(secret, StringComparison.OrdinalIgnoreCase))
            {
                throw new PostgresException($"valor recusado: {values}", "ERROR", "ERROR", "22001", detail: values);
            }

            return ValueTask.FromResult(result);
        }
    }
}
