using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.IntegrationTests.Auth;
using Xunit;

namespace Crimo.IntegrationTests.Reactivation;

/// <summary>Clientes antigos que podem ser retomados (RF-012, RN-014, MC-09 e MC-10).</summary>
public class CandidateTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>, IAsyncLifetime
{
    private const string Route = "/api/reactivation/candidates";

    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly DateTimeOffset LongAgo = Now.AddMonths(-7);

    private TestBroker _broker = null!;
    private HttpClient _client = null!;
    private int _phones;

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _broker = await TestBroker.CreateAsync(factory.Services);
        _client = await _broker.OpenSessionAsync(factory.CreateClient());
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Only_who_is_quiet_for_longer_than_the_limit_is_listed()
    {
        await AddAsync("Antiga", lastMessageAt: LongAgo);
        await AddAsync("Recente", lastMessageAt: Now.AddMonths(-5));
        await AddAsync("Importado", createdAt: Now, isImported: true);
        await AddAsync("Importado que conversou", createdAt: LongAgo, lastMessageAt: Now, isImported: true);
        await AddAsync("Cadastro antigo sem conversa", createdAt: LongAgo);
        await AddAsync("Cadastro novo sem conversa", createdAt: Now);

        Assert.Equal(["Antiga", "Cadastro antigo sem conversa", "Importado"], await ListNamesAsync());
    }

    [Fact]
    public async Task Who_bought_refused_or_has_a_date_is_left_out()
    {
        await AddAsync("Comprou", change: contact => contact.MoveTo(Stage.Won, null, AuditActor.Broker, LongAgo));
        await AddAsync("Recusou", consent: ConsentStatus.Revoked);
        await AddAsync("Desistiu", change: contact => contact.MoveTo(Stage.Lost, "Sem renda", AuditActor.Broker, LongAgo));
        var scheduled = await AddAsync("Tem data combinada");
        var canceled = await AddAsync("Retomada cancelada");
        await SaveAsync(FollowUp(scheduled), Cancel(FollowUp(canceled)));

        Assert.Equal(["Desistiu", "Retomada cancelada"], await ListNamesAsync());
    }

    [Fact]
    public async Task Consent_separates_who_can_receive()
    {
        var agreed = await AddAsync("Com aceite", consent: ConsentStatus.Granted);
        await AddAsync("Sem aceite");
        await SaveAsync(
            Fact(agreed, FactKind.Region, "Centro"),
            Fact(agreed, FactKind.Interest, "Comprar"),
            Fact(agreed, FactKind.PropertyType, "Casa", FactStatus.Confirmed),
            Fact(agreed, FactKind.PropertyType, "Terreno", FactStatus.Conflict),
            Fact(agreed, FactKind.FamilyIncome, "3 mil"));

        var ready = Assert.Single(await ListAsync("?consent=Granted"));
        var waiting = Assert.Single(await ListAsync("?consent=Unknown"));

        Assert.Equal("Com aceite", NameOf(ready));
        Assert.True(ready.GetProperty("canSend").GetBoolean());
        Assert.Null(ready.GetProperty("obstacle").GetString());
        Assert.Equal("Comprar, Casa, Centro", ready.GetProperty("lastTopic").GetString());
        Assert.Equal("Sem aceite", NameOf(waiting));
        Assert.False(waiting.GetProperty("canSend").GetBoolean());
        Assert.Equal("Falta registrar o aceite.", waiting.GetProperty("obstacle").GetString());
        Assert.Null(waiting.GetProperty("lastTopic").GetString());
    }

    [Theory]
    [InlineData("com o corretor", "A conversa está com você.")]
    [InlineData("IA desligada", "A IA está desligada.")]
    [InlineData("duas sem resposta", "Já não respondeu às últimas mensagens.")]
    [InlineData("respondeu", null)]
    public async Task Obstacle_says_what_stops_the_message(string situation, string? expected)
    {
        var contact = await AddAsync("Maria Exemplo", consent: ConsentStatus.Granted);
        var conversation = new Conversation { ContactId = contact.Id, CreatedAt = LongAgo };

        if (situation == "com o corretor")
        {
            conversation.TakeOver();
        }

        await SaveAsync(conversation);

        if (situation == "IA desligada")
        {
            await SaveAsync(new AiSettings { BrokerId = _broker.Id, IsEnabled = false });
        }
        else if (situation != "com o corretor")
        {
            await SaveAsync(Template(1), Template(2));
        }

        if (situation == "respondeu")
        {
            await SaveAsync(new Message
            {
                ConversationId = conversation.Id,
                Author = MessageAuthor.Contact,
                Type = MessageType.Text,
                Body = "oi",
                Status = MessageStatus.Received,
                SentAt = LongAgo.AddDays(3),
                CreatedAt = LongAgo.AddDays(3),
            });
        }

        Assert.Equal(expected, Assert.Single(await ListAsync()).GetProperty("obstacle").GetString());

        Message Template(int day) => new()
        {
            ConversationId = conversation.Id,
            Author = MessageAuthor.Ai,
            Type = MessageType.Template,
            Body = "Oi",
            TemplateName = "teste",
            Status = MessageStatus.Sent,
            SentAt = LongAgo.AddDays(day),
            CreatedAt = LongAgo.AddDays(day),
        };
    }

    [Fact]
    public async Task List_goes_page_by_page_without_repeating()
    {
        for (var number = 1; number <= 5; number++)
        {
            await AddAsync($"Cliente {number}");
        }

        var names = new List<string>();
        string? cursor = null;

        for (var pages = 0; pages < 3; pages++)
        {
            var page = await _client.GetFromJsonAsync<JsonElement>(
                $"{Route}?limit=2{(cursor is null ? "" : $"&cursor={cursor}")}", CancellationToken);
            names.AddRange(page.GetProperty("items").EnumerateArray().Select(NameOf));
            cursor = page.GetProperty("nextCursor").GetString();
        }

        Assert.Null(cursor);
        Assert.Equal(["Cliente 1", "Cliente 2", "Cliente 3", "Cliente 4", "Cliente 5"], names.Order());
    }

    [Theory]
    [InlineData("?consent=Revoked")]
    [InlineData("?limit=0")]
    public async Task Invalid_filter_is_refused(string query)
    {
        using var response = await _client.GetAsync(Route + query, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task One_broker_never_sees_the_contact_of_another()
    {
        await AddAsync("Maria Exemplo");
        using var other = await TestBroker.OpenSessionAsync(factory);

        var page = await other.GetFromJsonAsync<JsonElement>(Route, CancellationToken);

        Assert.Empty(page.GetProperty("items").EnumerateArray());
    }

    private static NextAction FollowUp(Contact contact) =>
        NextAction.Create(contact.Id, NextActionType.FollowUp, Now.AddMonths(2), null, AuditActor.Broker, Now);

    private static NextAction Cancel(NextAction action)
    {
        action.Update(null, null, NextActionStatus.Canceled);
        return action;
    }

    private static ContactFact Fact(
        Contact contact, FactKind kind, string value, FactStatus status = FactStatus.Declared) =>
        new() { ContactId = contact.Id, Kind = kind, Value = value, Status = status, CreatedAt = LongAgo };

    /// <summary>Sem mais nada, é um cliente que conversou há sete meses.</summary>
    private async Task<Contact> AddAsync(
        string name,
        DateTimeOffset? createdAt = null,
        DateTimeOffset? lastMessageAt = null,
        bool isImported = false,
        ConsentStatus consent = ConsentStatus.Unknown,
        Action<Contact>? change = null)
    {
        Assert.True(PhoneNumber.TryParse($"8899999{++_phones:0000}", out var phone));
        var contact = Contact.Create(_broker.Id, name, phone, null, createdAt ?? LongAgo, isImported);

        if ((lastMessageAt ?? (createdAt is null ? LongAgo : null)) is { } sentAt)
        {
            contact.RegisterMessage(sentAt);
        }

        if (consent != ConsentStatus.Unknown)
        {
            contact.RegisterConsent(consent, "Teste", LongAgo);
        }

        change?.Invoke(contact);
        await SaveAsync(contact);
        return contact;
    }

    private static async Task SaveAsync(params object[] entities)
    {
        await using var context = TestDatabase.CreateContext();
        context.AddRange(entities);
        await context.SaveChangesAsync(CancellationToken);
    }

    private async Task<List<JsonElement>> ListAsync(string query = "") =>
        [.. (await _client.GetFromJsonAsync<JsonElement>(Route + query, CancellationToken)).GetProperty("items").EnumerateArray()];

    private async Task<IEnumerable<string>> ListNamesAsync() => (await ListAsync()).Select(NameOf).Order();

    private static string NameOf(JsonElement item) => item.GetProperty("contact").GetProperty("name").GetString()!;
}
