using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Crimo.Api.Auth;
using Crimo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Crimo.IntegrationTests.Contacts;

public class ContactTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string Route = "/api/contacts";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Name_and_phone_are_enough_to_register()
    {
        using var client = await LogInAsync();

        using var response = await client.PostAsJsonAsync(
            Route, new { name = " Maria Exemplo ", phone = "(88) 99999-0001" }, CancellationToken);
        var contact = await ReadAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Maria Exemplo", contact.GetProperty("name").GetString());
        Assert.Equal("+5588999990001", contact.GetProperty("phone").GetString());
        Assert.Equal("Cadastro manual", contact.GetProperty("source").GetString());
        Assert.Equal("New", contact.GetProperty("stage").GetString());

        var detail = await client.GetFromJsonAsync<JsonElement>(response.Headers.Location, CancellationToken);
        Assert.Equal(contact.GetRawText(), detail.GetProperty("contact").GetRawText());
    }

    [Fact]
    public async Task Repeated_phone_points_to_the_existing_contact()
    {
        using var client = await LogInAsync();
        var existingId = await CreateAsync(client, "Maria Exemplo", "88999990001");

        using var response = await client.PostAsJsonAsync(
            Route, new { name = "Outra Maria", phone = "+55 88 9999-0001" }, CancellationToken);
        var problem = await ReadAsync(response);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Este telefone já está cadastrado.", problem.GetProperty("title").GetString());
        Assert.Equal(existingId, problem.GetProperty("contactId").GetGuid());
    }

    [Fact]
    public async Task Simultaneous_registrations_of_one_phone_create_a_single_contact()
    {
        using var client = await LogInAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => client.PostAsJsonAsync(
            Route, new { name = "Maria Exemplo", phone = "88999990001" }, CancellationToken)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(7, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Single(await ListNamesAsync(client));
    }

    [Theory]
    [InlineData("""{"phone":"88999990001"}""", "name")]
    [InlineData("""{"name":"   ","phone":"88999990001"}""", "name")]
    [InlineData("""{"name":"a\u0000","phone":"88999990001"}""", "name")]
    [InlineData("""{"name":"a\ufffe","phone":"88999990001"}""", "name")]
    [InlineData("""{"name":"Maria"}""", "phone")]
    [InlineData("""{"name":"Maria","phone":"123"}""", "phone")]
    [InlineData("""{"name":"Maria","phone":"88999990001","source":"a\u0000"}""", "source")]
    public async Task Invalid_field_is_explained(string body, string field)
    {
        using var client = await LogInAsync();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(Route, content, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(CancellationToken);
        Assert.Equal("Confira os dados enviados.", problem!.Title);
        Assert.Equal([field], problem.Errors.Keys);
    }

    [Fact]
    public async Task Edit_changes_only_the_given_field()
    {
        using var client = await LogInAsync();
        var id = await CreateAsync(client, "Maria Exemplo", "88999990001");

        using var response = await client.PatchAsJsonAsync($"{Route}/{id}", new { source = "Indicação" }, CancellationToken);
        var contact = await ReadAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Maria Exemplo", contact.GetProperty("name").GetString());
        Assert.Equal("+5588999990001", contact.GetProperty("phone").GetString());
        Assert.Equal("Indicação", contact.GetProperty("source").GetString());
    }

    [Theory]
    [InlineData("""{"name":""}""")]
    [InlineData("""{"name":"  "}""")]
    [InlineData("""{"phone":""}""")]
    [InlineData("""{"source":""}""")]
    public async Task Edit_cannot_erase_a_field(string body)
    {
        using var client = await LogInAsync();
        var id = await CreateAsync(client, "Maria Exemplo", "88999990001");
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PatchAsync($"{Route}/{id}", content, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Edit_cannot_take_the_phone_of_another_contact()
    {
        using var client = await LogInAsync();
        var mariaId = await CreateAsync(client, "Maria Exemplo", "88999990001");
        var joaoId = await CreateAsync(client, "João Exemplo", "88999990002");

        using var response = await client.PatchAsJsonAsync($"{Route}/{joaoId}", new { phone = "88999990001" }, CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(mariaId, (await ReadAsync(response)).GetProperty("contactId").GetGuid());
    }

    [Fact]
    public async Task One_broker_never_reaches_the_contact_of_another()
    {
        using var owner = await LogInAsync();
        using var other = await LogInAsync();
        var id = await CreateAsync(owner, "Maria Exemplo", "88999990001");

        using var read = await other.GetAsync($"{Route}/{id}", CancellationToken);
        using var edit = await other.PatchAsJsonAsync($"{Route}/{id}", new { name = "Invasão" }, CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        Assert.Empty(await ListNamesAsync(other));
        await CreateAsync(other, "Maria do outro corretor", "88999990001");
        Assert.Equal(["Maria Exemplo"], await ListNamesAsync(owner));
    }

    [Theory]
    [InlineData("joao", "João Exemplo")]
    [InlineData("MÁRIA", "Maria Exemplo")]
    [InlineData("99999-0002", "João Exemplo")]
    [InlineData("8899990002", "João Exemplo")]
    [InlineData("+55 88 9999-0002", "João Exemplo")]
    [InlineData("088999990002", "João Exemplo")]
    [InlineData("%")]
    [InlineData("0")]
    public async Task Search_ignores_accents_and_finds_by_phone(string search, params string[] expected)
    {
        using var client = await LogInAsync();
        await CreateAsync(client, "Maria Exemplo", "88999990001");
        await CreateAsync(client, "João Exemplo", "88999990002");

        Assert.Equal(expected, await ListNamesAsync(client, $"?search={Uri.EscapeDataString(search)}"));
    }

    [Fact]
    public async Task List_goes_from_newest_to_oldest_page_by_page()
    {
        using var client = await LogInAsync();

        for (var number = 1; number <= 5; number++)
        {
            await CreateAsync(client, $"Cliente {number}", $"8899999000{number}");
            await Task.Delay(2, CancellationToken);
        }

        var names = new List<string>();
        string? cursor = null;

        for (var pages = 0; pages == 0 || (cursor is not null && pages < 5); pages++)
        {
            var page = await client.GetFromJsonAsync<JsonElement>(
                $"{Route}?limit=2{(cursor is null ? "" : $"&cursor={cursor}")}", CancellationToken);
            names.AddRange(ReadNames(page));
            cursor = page.GetProperty("nextCursor").GetString();
        }

        Assert.Equal(["Cliente 5", "Cliente 4", "Cliente 3", "Cliente 2", "Cliente 1"], names);
    }

    [Fact]
    public async Task Search_uses_the_name_after_the_edit()
    {
        using var client = await LogInAsync();
        var id = await CreateAsync(client, "Maria Exemplo", "88999990001");

        using var response = await client.PatchAsJsonAsync($"{Route}/{id}", new { name = "Júlia Exemplo" }, CancellationToken);

        Assert.Equal(["Júlia Exemplo"], await ListNamesAsync(client, "?search=julia"));
        Assert.Empty(await ListNamesAsync(client, "?search=maria"));
    }

    [Theory]
    [InlineData("?stage=New", 1)]
    [InlineData("?stage=Won", 0)]
    public async Task List_filters_by_stage(string query, int expected)
    {
        using var client = await LogInAsync();
        await CreateAsync(client, "Maria Exemplo", "88999990001");

        Assert.Equal(expected, (await ListNamesAsync(client, query)).Length);
    }

    [Theory]
    [InlineData("?limit=0")]
    [InlineData("?limit=101")]
    [InlineData("?cursor=abc")]
    [InlineData("?stage=abc")]
    [InlineData("?stage=99")]
    [InlineData("?search=%00")]
    [InlineData("?search=%EF%BF%BE")]
    public async Task Invalid_list_parameter_is_refused(string query)
    {
        using var client = await LogInAsync();

        using var response = await client.GetAsync(Route + query, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Registration_and_correction_are_audited_without_content()
    {
        using var client = await LogInAsync();
        var id = await CreateAsync(client, "Maria Exemplo", "88999990001");
        using var changed = await client.PatchAsJsonAsync($"{Route}/{id}", new { name = "Maria Silva Exemplo" }, CancellationToken);
        using var unchanged = await client.PatchAsJsonAsync($"{Route}/{id}", new { name = "Maria Silva Exemplo" }, CancellationToken);

        await using var context = TestDatabase.CreateContext();
        var entries = await context.AuditEntries.Where(entry => entry.EntityId == id)
            .OrderBy(entry => entry.OccurredAt).ToListAsync(CancellationToken);

        Assert.Equal(["Created", "Updated"], entries.Select(entry => entry.Action));
        Assert.DoesNotContain("Maria", JsonSerializer.Serialize(entries));
    }

    private async Task<HttpClient> LogInAsync()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        var client = factory.CreateClient();
        var session = await broker.LoginAsync(client);
        client.DefaultRequestHeaders.Add(CsrfMiddleware.HeaderName, session.CsrfToken);
        return client;
    }

    private static async Task<Guid> CreateAsync(HttpClient client, string name, string phone)
    {
        using var response = await client.PostAsJsonAsync(Route, new { name, phone }, CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    private static async Task<string[]> ListNamesAsync(HttpClient client, string query = "") =>
        ReadNames(await client.GetFromJsonAsync<JsonElement>(Route + query, CancellationToken));

    private static string[] ReadNames(JsonElement page) =>
        [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()!)];

    private static Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
}
