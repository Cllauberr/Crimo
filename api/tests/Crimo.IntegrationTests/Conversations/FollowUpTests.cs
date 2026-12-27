using System.Globalization;
using System.Net.Http.Json;
using Crimo.Application.Assistant;
using Crimo.Domain;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Crimo.IntegrationTests.Conversations;

/// <summary>Retomada combinada com o cliente (RF-010, MC-07 e MC-08).</summary>
public sealed class FollowUpTests(CrimoApiFactory factory) : ConversationTestBase(factory)
{
    private DateOnly Today => BrokerCalendar.DayOf(Clock.GetUtcNow());

    [Fact]
    public async Task MC07_Confirmed_date_schedules_the_follow_up_with_consent()
    {
        await RunAsync(await ReceiveAsync("agora nao da. me chama daqui a 2 meses"));
        Assert.Empty(await FollowUpsAsync());
        Assert.Equal(ConsentStatus.Unknown, (await ContactAsync()).Consent);

        await RunAsync(await ReceiveAsync("pode sim"));

        var followUp = Assert.Single(await FollowUpsAsync());
        Assert.Equal(
            (BrokerCalendar.MorningOf(Today.AddMonths(2)), NextActionStatus.Pending, AuditActor.Ai),
            (followUp.DueAt, followUp.Status, followUp.CreatedBy));
        var contact = await ContactAsync();
        Assert.Equal(ConsentStatus.Granted, contact.Consent);
        await using var context = TestDatabase.CreateContext();
        var record = await context.ConsentRecords.SingleAsync(item => item.ContactId == contact.Id, CancellationToken);
        Assert.Equal("Confirmou a retomada no WhatsApp", record.Origin);
        Assert.Equal(2, Gateway.Sent.Count);
    }

    [Fact]
    public async Task MC08_Vague_date_without_confirmation_schedules_nothing()
    {
        await RunAsync(await ReceiveAsync("fala comigo depois do carnaval"));
        await RunAsync(await ReceiveAsync("vou pensar"));

        Assert.Empty(await FollowUpsAsync());
        Assert.Equal(ConsentStatus.Unknown, (await ContactAsync()).Consent);
    }

    [Fact]
    public async Task Another_agreed_date_moves_the_follow_up_instead_of_adding_one()
    {
        await AgreeAsync(Today.AddDays(40));
        await AgreeAsync(Today.AddDays(70));

        Assert.Equal(BrokerCalendar.MorningOf(Today.AddDays(70)), Assert.Single(await FollowUpsAsync()).DueAt);
    }

    [Fact]
    public async Task Follow_up_of_the_broker_is_not_moved()
    {
        var job = await ReceiveAsync("oi");
        await RunAsync(job);
        await ScheduleFollowUpAsync(job);

        await AgreeAsync(Today.AddDays(40));

        Assert.Equal([AuditActor.Broker, AuditActor.Ai], (await FollowUpsAsync()).Select(action => action.CreatedBy));
    }

    [Theory]
    [InlineData("não proposta")]
    [InlineData("sem aceite")]
    [InlineData("hoje")]
    [InlineData("longe demais")]
    [InlineData("resposta com outra data")]
    [InlineData("ano que não foi escrito")]
    public async Task Follow_up_that_the_contact_did_not_confirm_goes_to_the_broker(string problem)
    {
        var day = problem switch
        {
            "hoje" => Today,
            "longe demais" => Today.AddYears(6),
            "ano que não foi escrito" => Today.AddDays(40).AddYears(1),
            _ => Today.AddDays(40),
        };
        var format = problem == "ano que não foi escrito" ? "dd/MM" : "dd/MM/yyyy";
        var proposed = problem == "não proposta" ? day.AddDays(1) : day;
        var answered = problem == "resposta com outra data" ? day.AddDays(1) : day;
        Assistant.Reply = _ => new AssistantReply { Text = $"Posso te chamar em {proposed.ToString(format, CultureInfo.InvariantCulture)}?" };
        await RunAsync(await ReceiveAsync("me chama depois"));
        Assistant.Reply = _ => new AssistantReply
        {
            Text = $"Combinado! Te chamo em {answered.ToString(format, CultureInfo.InvariantCulture)}.",
            FollowUpOn = day,
            Consent = problem == "sem aceite" ? null : ConsentStatus.Granted,
        };
        var job = await ReceiveAsync("ok");

        await RunAsync(job);

        Assert.Empty(await FollowUpsAsync());
        Assert.Equal(ConsentStatus.Unknown, (await ContactAsync()).Consent);
        Assert.Equal(ConversationControl.WaitingBroker, await ControlAsync(job));
        Assert.DoesNotContain(Gateway.Sent, sent => sent.Text.Contains("Combinado", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handoff_in_the_same_reply_keeps_the_promise_that_was_sent(bool isSafe)
    {
        var day = Today.AddDays(40);
        Assistant.Reply = _ => new AssistantReply { Text = $"Posso te chamar em {day:dd/MM}?" };
        await RunAsync(await ReceiveAsync("me chama depois"));
        Assistant.Reply = _ => new AssistantReply
        {
            Text = $"Combinado! Te chamo em {day:dd/MM}. {(isSafe ? "" : "Custa R$ 987.654. ")}Sobre a permuta, vou ver com o corretor.",
            FollowUpOn = day,
            Consent = ConsentStatus.Granted,
            Handoff = new HandoffRequest(HandoffReason.Negotiation, "Perguntou se aceita permuta."),
        };
        var job = await ReceiveAsync("ok, e aceita permuta?");

        await RunAsync(job);

        Assert.Equal(isSafe ? 1 : 0, (await FollowUpsAsync()).Count);
        Assert.Equal(isSafe ? ConsentStatus.Granted : ConsentStatus.Unknown, (await ContactAsync()).Consent);
        Assert.Equal(isSafe, Gateway.Sent.Last().Text.Contains("Combinado", StringComparison.Ordinal));
        Assert.Equal(ConversationControl.WaitingBroker, await ControlAsync(job));
    }

    [Fact]
    public async Task Who_had_refused_and_agrees_again_gets_only_the_follow_up()
    {
        await RunAsync(await ReceiveAsync("oi"));
        var contactId = (await ContactAsync()).Id;
        using var client = await Broker.OpenSessionAsync(Factory.CreateClient());
        using var refused = await client.PutAsJsonAsync(
            $"/api/contacts/{contactId}/consent", new { status = "Revoked", origin = "Pediu por telefone" }, CancellationToken);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.NextActions.Where(action => action.ContactId == contactId).ExecuteUpdateAsync(
                set => set.SetProperty(action => action.Status, NextActionStatus.Done), CancellationToken);
        }

        await AgreeAsync(Today.AddDays(40));

        await using var final = TestDatabase.CreateContext();
        var pending = await final.NextActions
            .Where(action => action.ContactId == contactId && action.Status == NextActionStatus.Pending)
            .ToListAsync(CancellationToken);
        Assert.Equal(NextActionType.FollowUp, Assert.Single(pending).Type);
    }

    [Fact]
    public async Task With_the_broker_in_control_the_AI_schedules_nothing()
    {
        await RunAsync(await ReceiveAsync("me chama daqui a 2 meses"));
        var job = await ReceiveAsync("pode sim");
        await GiveControlAsync(job, ConversationControl.Broker);

        await RunAsync(job);

        Assert.Empty(await FollowUpsAsync());
        Assert.Equal(ConsentStatus.Unknown, (await ContactAsync()).Consent);
    }

    private async Task AgreeAsync(DateOnly day)
    {
        Assistant.Reply = _ => new AssistantReply { Text = $"Posso te chamar em {day:dd/MM}?" };
        await RunAsync(await ReceiveAsync("me chama depois"));
        Assistant.Reply = _ => new AssistantReply
        {
            Text = $"Combinado! Te chamo em {day:dd/MM}.",
            FollowUpOn = day,
            Consent = ConsentStatus.Granted,
        };
        await RunAsync(await ReceiveAsync("ok"));
    }

    private async Task<Contact> ContactAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Contacts.SingleAsync(contact => contact.BrokerId == Broker.Id, CancellationToken);
    }

    private async Task<List<NextAction>> FollowUpsAsync()
    {
        var contactId = (await ContactAsync()).Id;
        await using var context = TestDatabase.CreateContext();
        return await context.NextActions
            .Where(action => action.ContactId == contactId && action.Type == NextActionType.FollowUp)
            .OrderBy(action => action.CreatedAt).ToListAsync(CancellationToken);
    }
}
