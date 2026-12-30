using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Crimo.Infrastructure.Persistence;
using Crimo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Knowledge;

public class FaqTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string Route = "/api/faqs";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Broker_creates_edits_and_lists_in_order()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);

        using var created = await SendAsync(client, HttpMethod.Post, Route, " Aceita visita? ", "Sim.\nCom hora marcada.", true);
        var faq = await ReadAsync(created);
        using var other = await SendAsync(client, HttpMethod.Post, Route, "Atende no sábado?", "Sim.", true);
        using var edited = await SendAsync(
            client, HttpMethod.Put, created.Headers.Location!.OriginalString, "Aceita visita?", "Não.", false);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("Aceita visita?", faq.GetProperty("question").GetString());
        Assert.Equal("Sim.\nCom hora marcada.", faq.GetProperty("answer").GetString());
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var items = await ListAsync(client);
        Assert.Equal(["Não.", "Sim."], items.Select(item => item.GetProperty("answer").GetString()));
        Assert.Equal([false, true], items.Select(item => item.GetProperty("isActive").GetBoolean()));
    }

    [Fact]
    public async Task Audit_records_only_real_changes()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        using var created = await SendAsync(client, HttpMethod.Post, Route, "Aceita?", "Sim.", true);
        var path = created.Headers.Location!.OriginalString;

        using var nothingNew = await SendAsync(client, HttpMethod.Put, path, "Aceita?", "Sim.", true);
        using var edited = await SendAsync(client, HttpMethod.Put, path, "Aceita?", "Não.", true);

        var id = (await ReadAsync(created)).GetProperty("id").GetGuid();
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CrimoDbContext>();
        var audited = await context.AuditEntries
            .Where(entry => entry.EntityId == id)
            .OrderBy(entry => entry.OccurredAt)
            .Select(entry => entry.Action.ToString())
            .ToListAsync(CancellationToken);
        Assert.Equal(["Created", "Updated"], audited);
    }

    [Theory]
    [InlineData("""{"answer":"Sim.","isActive":true}""", "question")]
    [InlineData("""{"question":"Aceita?","answer":" \n ","isActive":true}""", "answer")]
    [InlineData("""{"question":"Aceita?","answer":"Sim."}""", "isActive")]
    public async Task Invalid_fields_are_explained(string body, string field)
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(Route, content, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([field], (await ReadAsync(response)).GetProperty("errors").EnumerateObject().Select(error => error.Name));
        Assert.Empty(await ListAsync(client));
    }

    [Fact]
    public async Task Another_broker_does_not_see_or_edit()
    {
        using var owner = await TestBroker.OpenSessionAsync(factory);
        using var stranger = await TestBroker.OpenSessionAsync(factory);
        using var created = await SendAsync(owner, HttpMethod.Post, Route, "Aceita?", "Sim.", true);

        using var response = await SendAsync(
            stranger, HttpMethod.Put, created.Headers.Location!.OriginalString, "Aceita?", "Trocada.", true);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await ListAsync(stranger));
        Assert.Equal("Sim.", (await ListAsync(owner))[0].GetProperty("answer").GetString());
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client, HttpMethod method, string path, string question, string answer, bool isActive)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = JsonContent.Create(new { question, answer, isActive }),
        };
        return await client.SendAsync(request, CancellationToken);
    }

    private static async Task<List<JsonElement>> ListAsync(HttpClient client) =>
        [.. (await client.GetFromJsonAsync<JsonElement>(Route, CancellationToken)).GetProperty("items").EnumerateArray()];

    private static Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
}
