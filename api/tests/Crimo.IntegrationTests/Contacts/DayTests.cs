using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Domain;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.IntegrationTests.Auth;
using Xunit;

namespace Crimo.IntegrationTests.Contacts;

public class DayTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Day_shows_overdue_and_today_in_order_and_hides_the_rest()
    {
        using var client = await TestBroker.OpenSessionAsync(factory);
        var contactId = await CreateContactAsync(client); // já nasce com uma ação para amanhã
        var now = DateTimeOffset.UtcNow;
        var midnight = BrokerCalendar.EndOfToday(now);
        await AddActionsAsync(
            Pending(contactId, midnight.AddSeconds(-1), "hoje, fim"),
            Pending(contactId, midnight, "amanhã, começo"),
            Pending(contactId, midnight.AddDays(-1), "hoje, começo"),
            Pending(contactId, midnight.AddDays(-1).AddSeconds(-1), "ontem, fim"),
            Pending(contactId, midnight.AddDays(-9), "antiga"),
            Closed(contactId, midnight.AddDays(-2)));

        var day = await client.GetFromJsonAsync<JsonElement>("/api/day", CancellationToken);

        Assert.Equal(BrokerCalendar.DayOf(now).ToString("yyyy-MM-dd"), day.GetProperty("date").GetString());
        Assert.Empty(day.GetProperty("handoffs").EnumerateArray());
        Assert.Equal(
            [("antiga", true), ("ontem, fim", true), ("hoje, começo", false), ("hoje, fim", false)],
            day.GetProperty("actions").EnumerateArray().Select(item => (
                item.GetProperty("action").GetProperty("note").GetString()!, item.GetProperty("isOverdue").GetBoolean())));
        Assert.Equal("Maria Exemplo", day.GetProperty("actions")[0].GetProperty("contact").GetProperty("name").GetString());
    }

    [Fact]
    public async Task One_broker_does_not_see_the_day_of_another()
    {
        using var owner = await TestBroker.OpenSessionAsync(factory);
        using var other = await TestBroker.OpenSessionAsync(factory);
        await AddActionsAsync(Pending(await CreateContactAsync(owner), DateTimeOffset.UtcNow.AddDays(-1), "Ligar"));

        var day = await other.GetFromJsonAsync<JsonElement>("/api/day", CancellationToken);

        Assert.Empty(day.GetProperty("actions").EnumerateArray());
    }

    private static NextAction Pending(Guid contactId, DateTimeOffset dueAt, string note) => NextAction.Create(
        contactId, NextActionType.BrokerTask, dueAt, note, AuditActor.Broker, DateTimeOffset.UtcNow);

    private static NextAction Closed(Guid contactId, DateTimeOffset dueAt)
    {
        var action = Pending(contactId, dueAt, "concluída");
        action.Update(dueAt: null, note: null, NextActionStatus.Done);
        return action;
    }

    /// <summary>Grava direto no banco, porque a API recusa data passada.</summary>
    private static async Task AddActionsAsync(params NextAction[] actions)
    {
        await using var context = TestDatabase.CreateContext();
        context.NextActions.AddRange(actions);
        await context.SaveChangesAsync(CancellationToken);
    }

    private static async Task<Guid> CreateContactAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/contacts", new { name = "Maria Exemplo", phone = "88999990001" }, CancellationToken);
        var contact = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        return contact.GetProperty("id").GetGuid();
    }
}
