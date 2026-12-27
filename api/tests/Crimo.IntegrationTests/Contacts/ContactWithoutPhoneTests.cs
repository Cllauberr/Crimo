using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Api.Auth;
using Crimo.Domain.Contacts;
using Crimo.Infrastructure.Persistence;
using Crimo.IntegrationTests.Auth;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Contacts;

/// <summary>Pelo WhatsApp, a pessoa pode escrever sem mostrar o número (ADR-0008).</summary>
public class ContactWithoutPhoneTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Broker_sees_finds_by_name_and_edits()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        var id = await AddWithoutPhoneAsync(broker.Id, "Maria Exemplo");
        await AddWithoutPhoneAsync(broker.Id, "Outra Pessoa");
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(CsrfMiddleware.HeaderName, (await broker.LoginAsync(client)).CsrfToken);

        var byName = await SearchAsync(client, "maria");
        var byPhone = await SearchAsync(client, "88999990001");
        using var renamed = await client.PatchAsJsonAsync($"/api/contacts/{id}", new { name = "Maria Silva" }, CancellationToken);
        using var withPhone = await client.PatchAsJsonAsync($"/api/contacts/{id}", new { phone = "88 99999-0001" }, CancellationToken);

        Assert.Equal(id, Assert.Single(byName).GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, byName[0].GetProperty("phone").ValueKind);
        Assert.Empty(byPhone);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, withPhone.StatusCode);
        Assert.Single(await SearchAsync(client, "88999990001"));
    }

    private async Task<Guid> AddWithoutPhoneAsync(Guid brokerId, string name)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CrimoDbContext>();
        var contact = Contact.Create(brokerId, name, phone: null, "WhatsApp", DateTimeOffset.UtcNow);
        context.Contacts.Add(contact);
        await context.SaveChangesAsync(CancellationToken);
        return contact.Id;
    }

    private static async Task<List<JsonElement>> SearchAsync(HttpClient client, string text) =>
        [.. (await client.GetFromJsonAsync<JsonElement>($"/api/contacts?search={text}", CancellationToken)).GetProperty("items").EnumerateArray()];
}
