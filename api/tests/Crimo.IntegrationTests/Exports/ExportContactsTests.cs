using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Application.Exports;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Exports;

/// <summary>Exportação dos clientes (RF-025).</summary>
public class ExportContactsTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string Route = "/api/exports/contacts";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task File_has_one_line_per_contact_with_the_time_of_the_broker()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());
        // Já é dia 11 em UTC, mas ainda é dia 10 em Crateús.
        var night = new DateTimeOffset(2026, 3, 11, 1, 30, 5, TimeSpan.Zero);
        var lost = NewContact(broker, "José; \"Zé\"", "88999990001", "Indicação, amigo", night);
        lost.RegisterConsent(ConsentStatus.Revoked, "Telefone", night.AddMinutes(1));
        lost.RegisterMessage(night.AddMinutes(2));
        lost.MoveTo(Stage.Lost, "=Desistiu", AuditActor.Broker, night);
        var unknown = Contact.Create(broker.Id, null, null, null, night);
        await SaveAsync(lost, unknown);

        var rows = await CsvReader.DownloadAsync(client, Route);

        Assert.Equal(2, rows.Count);
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["Nome"] = "José; \"Zé\"",
                ["Telefone"] = "(88) 99999-0001",
                ["Origem"] = "Indicação, amigo",
                ["Etapa"] = "Perdido",
                ["Motivo da perda"] = "'=Desistiu",
                ["Aceite de mensagens"] = "Recusou",
                ["Data do aceite ou da recusa"] = "10/03/2026 22:31:05",
                ["Última mensagem"] = "10/03/2026 22:32:05",
                ["Cadastrado em"] = "10/03/2026 22:30:05",
                ["Código do cliente"] = lost.Id.ToString(),
            },
            Find(rows, lost.Id));
        var empty = Find(rows, unknown.Id);
        Assert.Equal(("", "", "", ""), (empty["Nome"], empty["Telefone"], empty["Última mensagem"], empty["Motivo da perda"]));
        Assert.Equal("Sem resposta", empty["Aceite de mensagens"]);
    }

    [Fact]
    public async Task Response_is_a_download_that_is_never_cached()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);

        using var response = await client.GetAsync(Route, CancellationToken);

        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("text/csv; charset=utf-8", response.Content.Headers.ContentType!.ToString());
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("clientes.csv", response.Content.Headers.ContentDisposition.FileName);
        Assert.Empty(await CsvReader.DownloadAsync(client, Route));
    }

    [Fact]
    public async Task Erased_contacts_and_those_of_another_broker_stay_out()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        var other = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());
        var now = DateTimeOffset.UtcNow;
        var mine = NewContact(broker, "Maria Exemplo", "88999990001", null, now);
        var erased = NewContact(broker, "Ana Exemplo", "88999990002", null, now);
        await SaveAsync(mine, erased, NewContact(other, "João Exemplo", "88999990003", null, now));
        using var response = await client.DeleteAsync($"/api/contacts/{erased.Id}", CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var rows = await CsvReader.DownloadAsync(client, Route);

        Assert.Equal(mine.Id.ToString(), Assert.Single(rows)["Código do cliente"]);
    }

    [Fact]
    public async Task Large_file_arrives_whole_and_can_be_imported_by_another_broker()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());
        await SaveAsync([.. Enumerable.Range(0, 500).Select(number =>
            NewContact(broker, $"Conceição {number}", $"889{99990000 + number}", "Planilha", DateTimeOffset.UtcNow))]);

        var rows = await CsvReader.DownloadAsync(client, Route);

        Assert.Equal(500, rows.Select(row => row["Código do cliente"]).Distinct().Count());
        using var other = await TestBroker.OpenSessionAsync(factory);
        using var response = await other.PostAsJsonAsync(
            "/api/contacts/import",
            new { contacts = rows.Select(row => new { name = row["Nome"], phone = row["Telefone"], source = row["Origem"] }) },
            CancellationToken);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal(500, result.GetProperty("created").GetInt32());
        var columns = new[] { "Nome", "Telefone", "Origem" };
        Assert.Equal(
            rows.Select(row => string.Join('|', columns.Select(column => row[column]))).Order(),
            (await CsvReader.DownloadAsync(other, Route))
                .Select(row => string.Join('|', columns.Select(column => row[column]))).Order());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public async Task Failure_before_the_file_starts_is_an_ordinary_error(int rowsBefore)
    {
        await using var failing = FailAfter(rowsBefore);
        using var client = await TestBroker.OpenSessionAsync(failing);

        using var response = await client.GetAsync(Route, CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        Assert.Null(response.Content.Headers.ContentDisposition);
    }

    /// <summary>Um arquivo pela metade não pode parecer completo.</summary>
    [Fact]
    public async Task Failure_in_the_middle_breaks_the_download()
    {
        await using var failing = FailAfter(2000);
        using var client = await TestBroker.OpenSessionAsync(failing);

        await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            using var response = await client.GetAsync(Route, HttpCompletionOption.ResponseHeadersRead, CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            await response.Content.ReadAsByteArrayAsync(CancellationToken);
        });
    }

    private WebApplicationFactory<Program> FailAfter(int rows) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IExportRepository>(_ => new FailingRepository(rows))));

    private static Contact NewContact(TestBroker broker, string name, string phone, string? source, DateTimeOffset now)
    {
        Assert.True(PhoneNumber.TryParse(phone, out var parsed));
        return Contact.Create(broker.Id, name, parsed, source, now);
    }

    private static async Task SaveAsync(params Contact[] contacts)
    {
        await using var context = TestDatabase.CreateContext();
        context.AddRange(contacts);
        await context.SaveChangesAsync(CancellationToken);
    }

    private static Dictionary<string, string> Find(List<Dictionary<string, string>> rows, Guid id) =>
        rows.Single(row => row["Código do cliente"] == id.ToString());

    private sealed class FailingRepository(int rows) : IExportRepository
    {
        public async IAsyncEnumerable<Contact> StreamContactsAsync(Guid brokerId)
        {
            for (var number = 0; number < rows; number++)
            {
                yield return Contact.Create(brokerId, "Maria Exemplo", null, null, DateTimeOffset.UtcNow);
            }

            await Task.Yield();
            throw new InvalidOperationException();
        }

        public IAsyncEnumerable<HistoryItem> StreamHistoryAsync(Guid brokerId) => throw new NotSupportedException();
    }
}
