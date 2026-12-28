using System.Text.Json;
using Crimo.Application.Contacts;
using Crimo.Application.Conversations;
using Crimo.Application.Jobs;
using Crimo.Domain;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Infrastructure.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Conversations;

/// <summary>Retomada na data marcada (RF-011, RN-004, RN-005 e RN-019).</summary>
public sealed class SendFollowUpTests(CrimoApiFactory factory) : ConversationTestBase(factory)
{
    private const string Sent = $"modelo {MessageTemplate.FollowUp}";

    [Fact]
    public async Task Follow_up_goes_out_on_the_day_with_the_approved_template()
    {
        var action = await PrepareAsync();
        Assert.Empty(await RunFollowUpAsync(action));
        Assert.Empty(Gateway.Sent);

        await ArriveAsync(action);
        await RunFollowUpAsync(action);
        await RunFollowUpAsync(action);
        await DeliverAsync();
        await DeliverAsync();

        Assert.Equal(Sent, Assert.Single(Gateway.Sent).Text);
        await using var context = TestDatabase.CreateContext();
        var message = await context.Messages.SingleAsync(item => item.TemplateName != null
            && context.Conversations.Any(c => c.Id == item.ConversationId && c.ContactId == action.ContactId), CancellationToken);
        Assert.Equal(
            (MessageAuthor.Ai, MessageType.Template, MessageStatus.Sent, "Podemos continuar nossa conversa?"),
            (message.Author, message.Type, message.Status, message.Body));
        var actions = await ActionsAsync(action.ContactId);
        Assert.Equal(NextActionStatus.Done, actions.Single(item => item.Id == action.Id).Status);
        Assert.Contains(actions, item => item.Status == NextActionStatus.Pending);
    }

    [Fact]
    public async Task Contact_who_never_wrote_can_be_called_with_consent()
    {
        var contact = Contact.Create(Broker.Id, "José Exemplo", null, null, Clock.GetUtcNow());
        PhoneNumber.TryParse("88999990003", out var phone);
        contact.Update(null, phone, null);
        contact.RegisterConsent(ConsentStatus.Granted, "Teste", Clock.GetUtcNow());
        await using (var context = TestDatabase.CreateContext())
        {
            context.Add(contact);
            await context.SaveChangesAsync(CancellationToken);
        }

        var action = await ScheduleAsync(contact.Id);
        await ArriveAsync(action);
        await RunFollowUpAsync(action);
        await DeliverAsync();

        Assert.Equal("+5588999990003", Assert.Single(Gateway.Sent).Recipient.Phone);
    }

    [Theory]
    [InlineData("sem aceite", "aceite")]
    [InlineData("com o corretor", "com você")]
    [InlineData("IA desligada", "desligada")]
    [InlineData("sem modelo", "modelo aprovado")]
    [InlineData("perdido", "Perdido")]
    [InlineData("venda concluída", "Venda concluída")]
    public async Task What_the_system_can_not_send_becomes_a_task_of_the_day(string problem, string reason)
    {
        var action = await PrepareAsync(withConsent: problem != "sem aceite");
        await ChangeAsync(problem, action.ContactId);
        await ArriveAsync(action);

        await RunFollowUpAsync(action);
        await DeliverAsync();

        Assert.Empty(Gateway.Sent);
        var task = (await ActionsAsync(action.ContactId)).Single(item => item.Id == action.Id);
        Assert.Equal((NextActionType.BrokerTask, NextActionStatus.Pending), (task.Type, task.Status));
        Assert.Contains(reason, task.Note);
        Assert.EndsWith("Ver casa", task.Note);
    }

    [Theory]
    [InlineData("recusa")]
    [InlineData("com o corretor")]
    [InlineData("IA desligada")]
    [InlineData("perdido")]
    [InlineData("limite de gasto")]
    public async Task Situation_is_checked_again_right_before_the_message_leaves(string problem)
    {
        var action = await PrepareAsync();
        await ArriveAsync(action);
        await RunFollowUpAsync(action);
        await ChangeAsync(problem, action.ContactId);

        await DeliverAsync();

        Assert.Empty(Gateway.Sent);
        var hasTask = (await ActionsAsync(action.ContactId)).Any(item => item.Note?.Contains("não saiu") == true);
        Assert.Equal(problem != "recusa", hasTask);
    }

    [Fact]
    public async Task When_the_attempts_end_the_broker_gets_a_task()
    {
        var action = await PrepareAsync();
        await ArriveAsync(action);
        await RunFollowUpAsync(action);
        Gateway.Fails = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => DeliverAsync());

        await DeliverAsync(giveUp: true);
        await DeliverAsync(giveUp: true);

        Assert.Single(await ActionsAsync(action.ContactId), item => item.Note?.Contains("não saiu") == true);
    }

    [Fact]
    public async Task After_two_messages_without_answer_the_system_stops()
    {
        var action = await PrepareAsync();

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await ArriveAsync(action);
            await RunFollowUpAsync(action);
            await DeliverAsync();
            action = attempt == 2 ? action : await ScheduleAsync(action.ContactId);
        }

        Assert.Equal(2, Gateway.Sent.Count);
        Assert.Contains("não respondeu", (await ActionsAsync(action.ContactId)).Single(item => item.Id == action.Id).Note);
    }

    [Fact]
    public async Task At_night_the_follow_up_waits_for_the_morning()
    {
        var action = await PrepareAsync();
        await ArriveAsync(action);
        Clock.Advance(TimeSpan.FromHours(12));

        var next = await RunFollowUpAsync(action);

        Assert.Empty(Gateway.Sent);
        Assert.Equal(BrokerCalendar.NextSendingTime(Clock.GetUtcNow()), Assert.Single(next));
        Assert.True(next[0] > Clock.GetUtcNow());
    }

    [Fact]
    public async Task Message_delayed_until_the_night_leaves_once_in_the_morning()
    {
        var action = await PrepareAsync();
        await ArriveAsync(action);
        await RunFollowUpAsync(action);
        Clock.Advance(TimeSpan.FromHours(14));

        await DeliverAsync();

        Assert.Empty(Gateway.Sent);
        var opening = BrokerCalendar.NextSendingTime(Clock.GetUtcNow());
        var conversationId = await ConversationIdAsync();
        var jobs = await JobsAsync(SendTemplateJob.Type, conversationId);
        Assert.Equal(2, jobs.Count);
        Assert.Contains(jobs, job => job.RunAt == opening);

        Clock.Advance(opening - Clock.GetUtcNow());
        await DeliverAsync();

        Assert.Single(Gateway.Sent);
    }

    [Fact]
    public async Task Message_that_waited_does_not_interrupt_who_came_back()
    {
        var action = await PrepareAsync();
        await ArriveAsync(action);
        await RunFollowUpAsync(action);
        Clock.Advance(TimeSpan.FromMinutes(1));
        await ReceiveAsync("oi, voltei");

        await DeliverAsync();

        Assert.Empty(Gateway.Sent);
        Assert.DoesNotContain(await ActionsAsync(action.ContactId), item => item.Note?.Contains("não saiu") == true);
    }

    [Fact]
    public async Task Contact_who_has_just_written_is_answered_first()
    {
        var action = await PrepareAsync();
        await ArriveAsync(action);
        await ReceiveAsync("oi");

        Assert.Single(await RunFollowUpAsync(action));
        await DeliverAsync();

        Assert.Empty(Gateway.Sent);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Moved_or_canceled_follow_up_does_not_go_out_on_the_old_date(bool isMoved)
    {
        var action = await PrepareAsync();
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<NextActionService>().UpdateAsync(
                Broker.Id,
                action.Id,
                isMoved ? action.DueAt.AddDays(5) : null,
                null,
                isMoved ? null : NextActionStatus.Canceled,
                CancellationToken);
        }

        await ArriveAsync(action);
        await RunFollowUpAsync(action);
        await DeliverAsync();

        Assert.Empty(Gateway.Sent);
        Assert.Equal(isMoved ? 2 : 1, (await JobsAsync(FollowUpJob.Type, action.Id)).Count);
    }

    /// <summary>Cliente que já escreveu, com uma retomada marcada para daqui a dez dias, às 9 horas.</summary>
    private async Task<NextAction> PrepareAsync(bool withConsent = true)
    {
        var job = await ReceiveAsync("oi");
        await RunAsync(job);
        Gateway.Sent.Clear();
        await using var context = TestDatabase.CreateContext();
        var contact = await context.Contacts.SingleAsync(item => item.BrokerId == Broker.Id, CancellationToken);

        if (withConsent)
        {
            context.Add(contact.RegisterConsent(ConsentStatus.Granted, "Teste", Clock.GetUtcNow()));
            await context.SaveChangesAsync(CancellationToken);
        }

        return await ScheduleAsync(contact.Id);
    }

    private async Task<NextAction> ScheduleAsync(Guid contactId)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var dueAt = BrokerCalendar.MorningOf(BrokerCalendar.DayOf(Clock.GetUtcNow()).AddDays(10));
        var result = await scope.ServiceProvider.GetRequiredService<NextActionService>().CreateAsync(
            Broker.Id, contactId, NextActionType.FollowUp, dueAt, "Ver casa", CancellationToken);
        return Assert.IsType<SaveNextActionResult.Saved>(result).Action;
    }

    private Task ArriveAsync(NextAction action)
    {
        Clock.Advance(action.DueAt - Clock.GetUtcNow());
        return Task.CompletedTask;
    }

    private async Task ChangeAsync(string problem, Guid contactId)
    {
        await using var context = TestDatabase.CreateContext();

        switch (problem)
        {
            case "com o corretor":
                (await context.Conversations.SingleAsync(item => item.ContactId == contactId, CancellationToken)).TakeOver();
                break;
            case "IA desligada":
                context.Add(new AiSettings { BrokerId = Broker.Id, IsEnabled = false });
                break;
            case "limite de gasto":
                await ReachSpendLimitAsync();
                break;
            case "sem modelo":
                Gateway.Templates.Clear();
                break;
            case "perdido":
            case "venda concluída":
                (await context.Contacts.SingleAsync(item => item.Id == contactId, CancellationToken)).MoveTo(
                    problem == "perdido" ? Stage.Lost : Stage.Won, "Teste", AuditActor.Broker, Clock.GetUtcNow());
                break;
            case "recusa":
                (await context.Contacts.SingleAsync(item => item.Id == contactId, CancellationToken))
                    .RegisterConsent(ConsentStatus.Revoked, "Teste", Clock.GetUtcNow());
                break;
        }

        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>Roda a retomada e devolve para quando ela foi adiada, se foi.</summary>
    private async Task<List<DateTimeOffset>> RunFollowUpAsync(NextAction action)
    {
        var before = (await JobsAsync(FollowUpJob.Type, action.Id)).Select(job => job.Id).ToHashSet();
        await UseAsync(FollowUpJob.Type, handler => handler.HandleAsync(
            JsonSerializer.SerializeToElement(new FollowUpJob(action.Id), JsonSerializerOptions.Web), CancellationToken));
        return [.. (await JobsAsync(FollowUpJob.Type, action.Id)).Where(job => !before.Contains(job.Id)).Select(job => job.RunAt)];
    }

    private async Task<Guid> ConversationIdAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await (
            from conversation in context.Conversations
            join contact in context.Contacts on conversation.ContactId equals contact.Id
            where contact.BrokerId == Broker.Id
            select conversation.Id).SingleAsync(CancellationToken);
    }

    private async Task DeliverAsync(bool giveUp = false)
    {
        foreach (var job in await JobsAsync(SendTemplateJob.Type, await ConversationIdAsync()))
        {
            var payload = JsonSerializer.Deserialize<JsonElement>(job.Payload);
            await UseAsync(SendTemplateJob.Type, handler => giveUp
                ? handler.GiveUpAsync(payload, CancellationToken)
                : handler.HandleAsync(payload, CancellationToken));
        }
    }

    private async Task UseAsync(string type, Func<IJobHandler, Task> use)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await use(scope.ServiceProvider.GetServices<IJobHandler>().Single(handler => handler.Type == type));
    }

    private static async Task<List<Job>> JobsAsync(string type, Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        var jobs = await context.Jobs.Where(job => job.Type == type).OrderBy(job => job.CreatedAt).ToListAsync(CancellationToken);
        return [.. jobs.Where(job => job.Payload.Contains(id.ToString(), StringComparison.Ordinal))];
    }

    private static async Task<List<NextAction>> ActionsAsync(Guid contactId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.NextActions.Where(action => action.ContactId == contactId).ToListAsync(CancellationToken);
    }
}
