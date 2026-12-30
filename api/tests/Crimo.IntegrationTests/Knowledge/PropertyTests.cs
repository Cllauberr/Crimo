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

public class PropertyTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string Route = "/api/properties";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Broker_creates_edits_and_lists_by_name()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);

        using var created = await PostAsync(client, name: " Residencial Exemplo ", price: 100000.50m, notes: "Linha 1\nLinha 2");
        var property = await ReadAsync(created);
        using var other = await PostAsync(client, name: "Casa Exemplo");
        using var edited = await PutAsync(client, IdOf(property), name: "Residencial Exemplo", price: 100000.50m, isAvailable: false);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal($"{Route}/{IdOf(property)}", created.Headers.Location!.OriginalString);
        Assert.Equal("Residencial Exemplo", property.GetProperty("name").GetString());
        Assert.Equal("Linha 1\nLinha 2", property.GetProperty("notes").GetString());
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var items = await ListAsync(client);
        Assert.Equal(["Casa Exemplo", "Residencial Exemplo"], items.Select(item => item.GetProperty("name").GetString()));
        Assert.Equal(100000.50m, items[1].GetProperty("price").GetDecimal());
        Assert.False(items[1].GetProperty("isAvailable").GetBoolean());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("notes").ValueKind);
    }

    [Fact]
    public async Task Only_a_new_price_goes_to_the_history()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        using var created = await PostAsync(client, price: 100000m);
        var id = IdOf(await ReadAsync(created));

        using var samePrice = await PutAsync(client, id, name: "Outro nome", price: 100000.00m);
        using var newPrice = await PutAsync(client, id, name: "Outro nome", price: 95000m);
        using var nothingNew = await PutAsync(client, id, name: "Outro nome", price: 95000m);

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CrimoDbContext>();
        var change = await context.PropertyPriceChanges.SingleAsync(item => item.PropertyId == id, CancellationToken);
        Assert.Equal((100000m, 95000m), (change.OldPrice, change.NewPrice));
        var audited = await context.AuditEntries
            .Where(entry => entry.EntityId == id)
            .OrderBy(entry => entry.OccurredAt)
            .Select(entry => entry.Action.ToString())
            .ToListAsync(CancellationToken);
        Assert.Equal(["Created", "Updated", "Updated"], audited);
    }

    [Fact]
    public async Task Simultaneous_prices_leave_an_unbroken_history()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        using var created = await PostAsync(client, price: 100m);
        var id = IdOf(await ReadAsync(created));

        var responses = await Task.WhenAll(
            Enumerable.Range(1, 8).Select(number => PutAsync(client, id, name: "Casa", price: 100m + number)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CrimoDbContext>();
        var history = await context.PropertyPriceChanges.Where(item => item.PropertyId == id).ToListAsync(CancellationToken);
        var current = (await context.Properties.SingleAsync(item => item.Id == id, CancellationToken)).Price;

        // Cada preço foi substituído uma vez só, menos o atual.
        Assert.Equal(8, history.Count);
        Assert.Equal(
            history.Select(change => change.NewPrice).Append(100m).Except([current]).Order(),
            history.Select(change => change.OldPrice).Order());
    }

    [Theory]
    [InlineData("""{"type":"Casa","neighborhood":"Centro","price":1,"isAvailable":true}""", "name")]
    [InlineData("""{"name":"  ","type":"Casa","neighborhood":"Centro","price":1,"isAvailable":true}""", "name")]
    [InlineData("""{"name":"A\u0000","type":"Casa","neighborhood":"Centro","price":1,"isAvailable":true}""", "name")]
    [InlineData("""{"name":"A","neighborhood":"Centro","price":1,"isAvailable":true}""", "type")]
    [InlineData("""{"name":"A","type":"Casa","price":1,"isAvailable":true}""", "neighborhood")]
    [InlineData("""{"name":"A","type":"Casa","neighborhood":"Centro","isAvailable":true}""", "price")]
    [InlineData("""{"name":"A","type":"Casa","neighborhood":"Centro","price":0,"isAvailable":true}""", "price")]
    [InlineData("""{"name":"A","type":"Casa","neighborhood":"Centro","price":-1,"isAvailable":true}""", "price")]
    [InlineData("""{"name":"A","type":"Casa","neighborhood":"Centro","price":1.001,"isAvailable":true}""", "price")]
    [InlineData("""{"name":"A","type":"Casa","neighborhood":"Centro","price":10000000000,"isAvailable":true}""", "price")]
    [InlineData("""{"name":"A","type":"Casa","neighborhood":"Centro","price":1}""", "isAvailable")]
    [InlineData("""{"name":"A","type":"Casa","neighborhood":"Centro","price":1,"isAvailable":true,"notes":"\u0000"}""", "notes")]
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
        using var created = await PostAsync(owner, name: "Casa");

        using var response = await PutAsync(stranger, IdOf(await ReadAsync(created)), name: "Trocado");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await ListAsync(stranger));
        Assert.Equal("Casa", (await ListAsync(owner))[0].GetProperty("name").GetString());
    }

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client, string name = "Casa Exemplo", decimal price = 100000m, string? notes = null) =>
        client.PostAsJsonAsync(
            Route, new { name, type = "Casa", neighborhood = "Bairro Exemplo", price, isAvailable = true, notes }, CancellationToken);

    private static Task<HttpResponseMessage> PutAsync(
        HttpClient client, Guid id, string name, decimal price = 100000m, bool isAvailable = true) =>
        client.PutAsJsonAsync(
            $"{Route}/{id}", new { name, type = "Casa", neighborhood = "Bairro Exemplo", price, isAvailable }, CancellationToken);

    private static async Task<List<JsonElement>> ListAsync(HttpClient client) =>
        [.. (await client.GetFromJsonAsync<JsonElement>(Route, CancellationToken)).GetProperty("items").EnumerateArray()];

    private static Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);

    private static Guid IdOf(JsonElement property) => property.GetProperty("id").GetGuid();
}
