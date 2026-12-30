using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Crimo.Domain;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Crimo.IntegrationTests.Contacts;

/// <summary>Importação de clientes antigos (RF-020).</summary>
public class ContactImportTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string Route = "/api/contacts/import";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task List_enters_without_consent_and_with_a_next_action()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());

        var result = await ImportAsync(client,
            new { name = " Maria Exemplo ", phone = "(88) 99999-0001" },
            new { name = "João Exemplo", phone = "88999990002", source = "Planilha de 2024" },
            new { name = "Ana Exemplo", phone = "88999990003", source = " " });

        Assert.Equal((3, 0), Counts(result));
        Assert.Empty(result.GetProperty("invalid").EnumerateArray());

        await using var context = TestDatabase.CreateContext();
        var contacts = await context.Contacts.Where(contact => contact.BrokerId == broker.Id)
            .OrderBy(contact => contact.Phone).ToListAsync(CancellationToken);
        Assert.Equal(["Maria Exemplo", "João Exemplo", "Ana Exemplo"], contacts.Select(contact => contact.Name));
        Assert.Equal(["Importação", "Planilha de 2024", "Importação"], contacts.Select(contact => contact.Source));
        Assert.All(contacts, contact => Assert.Equal(ConsentStatus.Unknown, contact.Consent));

        foreach (var contact in contacts)
        {
            var action = await context.NextActions.SingleAsync(action => action.ContactId == contact.Id, CancellationToken);
            Assert.Equal(NextActionType.BrokerTask, action.Type);
            var entry = await context.AuditEntries.SingleAsync(entry => entry.EntityId == contact.Id, CancellationToken);
            Assert.Equal("Imported", entry.Action.ToString());
        }
    }

    [Fact]
    public async Task Repeated_phone_is_not_duplicated_nor_changed()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        using var created = await client.PostAsJsonAsync(
            "/api/contacts", new { name = "Maria Exemplo", phone = "88999990001" }, CancellationToken);

        var first = await ImportAsync(client,
            new { name = "Outra Maria", phone = "+55 88 9999-0001" },
            new { name = "João Exemplo", phone = "88999990002" },
            new { name = "João Repetido", phone = "(88) 9999-0002" });
        var again = await ImportAsync(client, new { name = "João Exemplo", phone = "88999990002" });

        Assert.Equal((1, 2), Counts(first));
        Assert.Equal((0, 1), Counts(again));
        Assert.Equal(["João Exemplo", "Maria Exemplo"], await ListNamesAsync(client));
    }

    [Fact]
    public async Task Line_with_a_mistake_does_not_stop_the_others()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);

        var result = await ImportAsync(client,
            new { name = "", phone = "88999990001" },
            new { name = "Maria Exemplo", phone = "88999990002" },
            new { name = "Sem DDD", phone = "99999-0003" },
            new { name = "Sem telefone" },
            new { name = new string('a', 201), phone = "88999990004" },
            null!);

        Assert.Equal((1, 0), Counts(result));
        Assert.Equal(
            [
                "Linha 1: Informe o nome.",
                "Linha 3: Informe o telefone com DDD.",
                "Linha 4: Informe o telefone.",
                "Linha 5: Nome longo demais.",
                "Linha 6: Informe o nome.",
            ],
            result.GetProperty("invalid").EnumerateArray().Select(line => line.GetString()));
        Assert.Equal(["Maria Exemplo"], await ListNamesAsync(client));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"contacts":null}""")]
    [InlineData("""{"contacts":[]}""")]
    public async Task Empty_list_is_refused(string body)
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(Route, content, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Largest_list_is_spread_over_the_next_days()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());

        var result = await ImportAsync(client, People(500));
        using var tooMany = await client.PostAsJsonAsync(Route, new { contacts = People(501) }, CancellationToken);

        Assert.Equal((500, 0), Counts(result));
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);

        await using var context = TestDatabase.CreateContext();
        var dates = await context.NextActions
            .Where(action => context.Contacts.Any(contact => contact.Id == action.ContactId && contact.BrokerId == broker.Id))
            .Select(action => action.DueAt).ToListAsync(CancellationToken);
        var perDay = dates.GroupBy(BrokerCalendar.DayOf).ToList();
        Assert.Equal(50, perDay.Count);
        Assert.All(perDay, day => Assert.Equal(NextAction.ImportedPerDay, day.Count()));
    }

    [Fact]
    public async Task Simultaneous_lists_and_registrations_never_duplicate()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var people = People(30);

        var imports = Enumerable.Range(0, 4)
            .Select(turn => ImportAsync(client, turn % 2 == 0 ? people : [.. people.Reverse()])).ToList();
        var registrations = people.Select(person => client.PostAsJsonAsync("/api/contacts", person, CancellationToken)).ToList();
        var results = await Task.WhenAll(imports);
        var responses = await Task.WhenAll(registrations);

        Assert.All(results, result => Assert.Equal(30, Counts(result).Created + Counts(result).AlreadyExisting));
        Assert.All(responses, response =>
            Assert.Contains(response.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }));
        Assert.Equal(30, results.Sum(result => Counts(result).Created)
            + responses.Count(response => response.StatusCode == HttpStatusCode.Created));
        Assert.Equal(30, (await ListNamesAsync(client)).Length);
    }

    [Fact]
    public async Task Phone_registered_during_the_import_is_counted_as_existing()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());
        await using var context = TestDatabase.CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken);
        Assert.True(PhoneNumber.TryParse("88999990001", out var phone));
        context.Add(Contact.Create(broker.Id, "Maria à mão", phone, null, DateTimeOffset.UtcNow));
        await context.SaveChangesAsync(CancellationToken);

        // O cadastro à mão ainda não apareceu para ninguém: a importação só descobre ao gravar.
        var import = ImportAsync(client,
            new { name = "Maria Exemplo", phone = "88999990001" }, new { name = "João Exemplo", phone = "88999990002" });
        await WaitForBlockedInsertAsync();
        await transaction.CommitAsync(CancellationToken);

        Assert.Equal((1, 1), Counts(await import));
        Assert.Equal(["João Exemplo", "Maria à mão"], (await ListNamesAsync(client)).Order());
        await using var final = TestDatabase.CreateContext();
        Assert.Equal(1, await final.AuditEntries.CountAsync(
            entry => entry.BrokerId == broker.Id && entry.Action == AuditAction.Imported, CancellationToken));

        async Task WaitForBlockedInsertAsync()
        {
            await using var watcher = TestDatabase.CreateContext();
            var backend = await context.Database
                .SqlQuery<int>($"SELECT pg_backend_pid() AS \"Value\"").SingleAsync(CancellationToken);

            while (!await watcher.Database.SqlQuery<bool>(
                $"SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE {backend} = ANY (pg_blocking_pids(pid))) AS \"Value\"")
                .SingleAsync(CancellationToken))
            {
                await Task.Delay(20, CancellationToken);
            }
        }
    }

    [Fact]
    public async Task Same_phone_can_belong_to_two_brokers()
    {
        using var owner = await TestBroker.OpenSessionAsync(factory);
        using var other = await TestBroker.OpenSessionAsync(factory);
        await ImportAsync(owner, new { name = "Maria Exemplo", phone = "88999990001" });

        var result = await ImportAsync(other, new { name = "Maria do outro", phone = "88999990001" });

        Assert.Equal((1, 0), Counts(result));
        Assert.Equal(["Maria Exemplo"], await ListNamesAsync(owner));
    }

    private static object[] People(int count) =>
        [.. Enumerable.Range(0, count).Select(number => new { name = $"Cliente {number}", phone = $"8899999{number:0000}" })];

    private static async Task<JsonElement> ImportAsync(HttpClient client, params object[] contacts)
    {
        using var response = await client.PostAsJsonAsync(Route, new { contacts }, CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
    }

    private static (int Created, int AlreadyExisting) Counts(JsonElement result) =>
        (result.GetProperty("created").GetInt32(), result.GetProperty("alreadyExisting").GetInt32());

    private static async Task<string[]> ListNamesAsync(HttpClient client)
    {
        var page = await client.GetFromJsonAsync<JsonElement>("/api/contacts?limit=100", CancellationToken);
        return [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()!)];
    }
}
