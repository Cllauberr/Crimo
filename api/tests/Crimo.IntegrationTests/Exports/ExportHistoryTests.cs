using System.Net;
using Crimo.Api.Exports;
using Crimo.Application.Exports;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.IntegrationTests.Auth;
using Xunit;

namespace Crimo.IntegrationTests.Exports;

/// <summary>Exportação do histórico (RF-025).</summary>
public class ExportHistoryTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string Route = "/api/exports/history";

    // Já é dia 11 em UTC, mas ainda é dia 10 em Crateús.
    private static readonly DateTimeOffset Night = new(2026, 3, 11, 1, 0, 0, TimeSpan.Zero);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_kind_of_event_is_one_line_in_order_of_time()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());
        var (contact, conversation) = NewContact(broker, "Maria; \"Exemplo\"");
        var done = NextAction.Create(
            contact.Id, NextActionType.FollowUp, Night.AddDays(1), "Ligar", AuditActor.Ai, Night.AddMinutes(7));
        done.Update(null, null, NextActionStatus.Done);
        var resolved = new Handoff
        {
            ConversationId = conversation.Id,
            Reason = HandoffReason.Negotiation,
            Summary = "Quer desconto",
            OpenedAt = Night.AddMinutes(4),
        };
        resolved.Resolve(Night.AddMinutes(5));
        // Fora de ordem de propósito.
        await SaveAsync(
            contact,
            conversation,
            done,
            NextAction.Create(contact.Id, NextActionType.BrokerTask, Night.AddDays(2), null, AuditActor.System, Night.AddMinutes(8)),
            contact.MoveTo(Stage.InService, null, AuditActor.Broker, Night.AddMinutes(6))!,
            contact.RegisterConsent(ConsentStatus.Granted, "Falou por telefone", Night.AddMinutes(5)),
            resolved,
            NewMessage(conversation, MessageAuthor.Ai, "Posso ajudar?", Night.AddMinutes(2), MessageType.Text, MessageStatus.Failed),
            NewMessage(conversation, MessageAuthor.Contact, "A fachada", Night.AddMinutes(1), MessageType.Image),
            NewMessage(conversation, MessageAuthor.Contact, "=1+1\r\nOi; \"tudo bem\"?", Night),
            new ContactFact
            {
                ContactId = contact.Id,
                Kind = FactKind.Region,
                Value = "Crateús",
                Status = FactStatus.Declared,
                CreatedAt = Night.AddMinutes(3),
            });

        var rows = await CsvReader.DownloadAsync(client, Route);

        Assert.Equal(
            [
                ("10/03/2026 22:00:00", "Mensagem", "Cliente", "Recebida", "'=1+1\r\nOi; \"tudo bem\"?"),
                ("10/03/2026 22:01:00", "Mensagem", "Cliente", "Recebida", "Imagem: A fachada"),
                ("10/03/2026 22:02:00", "Mensagem", "IA", "Não enviada", "Posso ajudar?"),
                ("10/03/2026 22:03:00", "Dado do cliente", "", "Dito pelo cliente", "Região: Crateús"),
                ("10/03/2026 22:04:00", "Transferência para o corretor", "", "Encerrada", "Quer desconto"),
                ("10/03/2026 22:05:00", "Aceite de mensagens", "", "Aceitou", "Falou por telefone"),
                ("10/03/2026 22:06:00", "Mudança de etapa", "Corretor", "", "De Novo para Em atendimento"),
                ("10/03/2026 22:07:00", "Retomar conversa", "IA", "Concluída", "Para 11/03/2026 22:00:00: Ligar"),
                ("10/03/2026 22:08:00", "Tarefa", "Sistema", "Pendente", "Para 12/03/2026 22:00:00"),
            ],
            rows.Select(row => (row["Data"], row["Tipo"], row["Quem"], row["Situação"], row["Texto"])));
        Assert.All(rows, row => Assert.Equal(
            ("Maria; \"Exemplo\"", "(88) 99999-0001", contact.Id.ToString()),
            (row["Nome"], row["Telefone"], row["Código do cliente"])));
    }

    [Fact]
    public async Task Lines_of_one_contact_stay_together()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());
        var (first, firstConversation) = NewContact(broker, "Maria Exemplo");
        var (second, secondConversation) = NewContact(broker, "Ana Exemplo", "88999990002");
        await SaveAsync(
            [first, firstConversation, second, secondConversation, .. Enumerable.Range(0, 600).Select(number => NewMessage(
                number % 2 == 0 ? firstConversation : secondConversation,
                MessageAuthor.Contact,
                $"{number}",
                Night.AddSeconds(number)))]);

        var rows = await CsvReader.DownloadAsync(client, Route);

        var codes = rows.Select(row => row["Código do cliente"]).ToList();
        Assert.Equal(600, codes.Count);
        Assert.Single(codes.Take(300).Distinct());
        Assert.Single(codes.Skip(300).Distinct());
        Assert.All(rows.Chunk(300), chunk =>
        {
            var numbers = chunk.Select(row => int.Parse(row["Texto"])).ToList();
            Assert.Equal(numbers.Order(), numbers);
        });
    }

    [Fact]
    public async Task Erased_contacts_and_those_of_another_broker_stay_out()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());
        var (mine, conversation) = NewContact(broker, "Maria Exemplo");
        var (erased, _) = NewContact(broker, "Ana Exemplo", "88999990002");
        var (strange, strangeConversation) = NewContact(await TestBroker.CreateAsync(factory.Services), "João Exemplo");
        erased.Erase(Night);
        // Um resto de histórico que a exclusão deixasse para trás também não pode sair.
        await SaveAsync(
            mine, conversation, erased, strange, strangeConversation,
            NewMessage(conversation, MessageAuthor.Contact, "Oi", Night),
            NewMessage(strangeConversation, MessageAuthor.Contact, "Segredo", Night),
            NextAction.CreateDefault(erased.Id, Night),
            NextAction.CreateDefault(strange.Id, Night));

        var rows = await CsvReader.DownloadAsync(client, Route);

        Assert.Equal((mine.Id.ToString(), "Oi"), (Assert.Single(rows)["Código do cliente"], rows[0]["Texto"]));
    }

    [Fact]
    public async Task Response_is_a_download_that_is_never_cached()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);

        using var response = await client.GetAsync(Route, CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("historico.csv", response.Content.Headers.ContentDisposition!.FileName);
        Assert.Empty(await CsvReader.DownloadAsync(client, Route));
    }

    [Fact]
    public void Every_value_of_the_system_has_a_translation()
    {
        AssertTranslated<MessageStatus>(value => Describe(HistoryItem.Message, "Text", value).Status);
        AssertTranslated<MessageType>(value => Describe(HistoryItem.Message, value, "Read").Text ?? "só o conteúdo");
        AssertTranslated<FactKind>(value => Describe(HistoryItem.Fact, value, "Declared").Text!.TrimEnd(':', ' '));
        AssertTranslated<FactStatus>(value => Describe(HistoryItem.Fact, "Region", value).Status);
        AssertTranslated<NextActionStatus>(value => Describe(HistoryItem.NextAction, "FollowUp", value).Status);
        AssertTranslated<MessageAuthor>(HistoryTexts.OfAuthor);
        AssertTranslated<AuditActor>(HistoryTexts.OfAuthor);
        AssertTranslated<Stage>(value => ExportTexts.Of(Enum.Parse<Stage>(value)));
        AssertTranslated<ConsentStatus>(value => ExportTexts.Of(Enum.Parse<ConsentStatus>(value)));
    }

    private static void AssertTranslated<TEnum>(Func<string, string?> translate)
        where TEnum : struct, Enum =>
        Assert.All(Enum.GetNames<TEnum>(), name => Assert.NotEqual(name, translate(name)));

    private static (string Type, string? Status, string? Text) Describe(string kind, string type, string status) =>
        HistoryTexts.Describe(new HistoryItem(Guid.Empty, null, null, Night, kind, type, status, null, null, null));

    private static (Contact Contact, Conversation Conversation) NewContact(
        TestBroker broker, string name, string phone = "88999990001")
    {
        Assert.True(PhoneNumber.TryParse(phone, out var parsed));
        var contact = Contact.Create(broker.Id, name, parsed, null, Night);
        return (contact, new Conversation { ContactId = contact.Id, CreatedAt = Night });
    }

    private static Message NewMessage(
        Conversation conversation,
        MessageAuthor author,
        string body,
        DateTimeOffset sentAt,
        MessageType type = MessageType.Text,
        MessageStatus status = MessageStatus.Received) => new()
        {
            ConversationId = conversation.Id,
            Author = author,
            Type = type,
            Body = body,
            Status = status,
            SentAt = sentAt,
            CreatedAt = sentAt,
        };

    private static async Task SaveAsync(params object[] entities)
    {
        await using var context = TestDatabase.CreateContext();
        context.AddRange(entities);
        await context.SaveChangesAsync(CancellationToken);
    }
}
