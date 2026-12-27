using Crimo.Application.Assistant;
using Crimo.Application.Conversations;
using Crimo.Application.Spending;
using Crimo.Domain;
using Crimo.Domain.Conversations;
using Crimo.Domain.Spending;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Conversations;

/// <summary>Limite diário de gasto (RNF-012 e T-12).</summary>
public sealed class SpendingTests(CrimoApiFactory factory) : ConversationTestBase(factory)
{
    [Fact]
    public async Task When_the_limit_is_reached_the_AI_calls_the_broker_and_spends_nothing()
    {
        Assistant.Reply = _ => new AssistantReply { Text = "Oi!", Cost = SpendingRules.DefaultDailyLimit };
        var first = await ReceiveAsync("Oi");
        await RunAsync(first);
        var second = await ReceiveAsync("Tem casa?");

        await RunAsync(second);

        Assert.Single(Assistant.Requests);
        Assert.Equal("Oi!", Assert.Single(Gateway.Sent).Text);
        Assert.Equal(ConversationControl.WaitingBroker, await ControlAsync(second));
        var handoff = await HandoffAsync(second);
        Assert.Equal(HandoffReason.SpendLimit, handoff.Reason);
        Assert.Contains("limite de gasto", handoff.Summary);
        Assert.Equal(SpendingRules.DefaultDailyLimit, Assert.Single(await SpendsAsync()).Amount);
    }

    [Fact]
    public async Task On_the_next_day_the_AI_answers_again()
    {
        await ReachSpendLimitAsync();
        Clock.Advance(TimeSpan.FromDays(1));

        await RunAsync(await ReceiveAsync("Oi"));

        Assert.Single(Assistant.Requests);
        Assert.Single(Gateway.Sent);
    }

    [Fact]
    public async Task Each_query_adds_to_the_day_even_when_the_answer_does_not_leave()
    {
        Assistant.Reply = _ => new AssistantReply { Text = "Custa R$ 1,00.", Cost = 0.000125m };

        await RunAsync(await ReceiveAsync("Quanto custa?"));

        var spend = Assert.Single(await SpendsAsync());
        Assert.Equal((0.000125m, BrokerCalendar.DayOf(Clock.GetUtcNow())), (spend.Amount, spend.Day));
    }

    [Fact]
    public async Task Messages_have_a_cost_and_the_broker_always_can_write()
    {
        await using var paid = Factory.WithWebHostBuilder(builder => builder.UseSetting("Spending:MessageCost", "0.25"));
        var job = await ReceiveAsync("Oi");
        await RunAsync(job);
        Assert.Empty(await SpendsAsync());
        await ReachSpendLimitAsync();
        await using var context = TestDatabase.CreateContext();
        var contactId = (await context.Conversations.SingleAsync(item => item.Id == job.ConversationId, CancellationToken)).ContactId;

        await using var scope = paid.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<BrokerConversationService>();
        var sent = Assert.IsType<BrokerActionResult.MessageQueued>(
            await service.SendAsync(Broker.Id, contactId, "Oi, aqui é o corretor", CancellationToken));
        await service.DeliverAsync(new SendMessageJob(job.ConversationId, sent.Message.Id), CancellationToken);

        Assert.Equal("Oi, aqui é o corretor", Gateway.Sent.Last().Text);
        Assert.Equal(SpendingRules.DefaultDailyLimit + 0.25m, Assert.Single(await SpendsAsync()).Amount);
    }

    [Fact]
    public async Task Costs_registered_at_the_same_time_are_all_added()
    {
        await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<SpendingService>().RegisterAsync(Broker.Id, 0.1m);
        }));

        Assert.Equal(1m, Assert.Single(await SpendsAsync()).Amount);
    }

    private async Task<List<DailySpend>> SpendsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.DailySpends.Where(spend => spend.BrokerId == Broker.Id).ToListAsync(CancellationToken);
    }
}
