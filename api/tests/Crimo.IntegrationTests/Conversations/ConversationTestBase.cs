using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Application.Assistant;
using Crimo.Application.Contacts;
using Crimo.Application.Conversations;
using Crimo.Application.Jobs;
using Crimo.Application.Notifications;
using Crimo.Application.Spending;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Domain.Knowledge;
using Crimo.Domain.Notifications;
using Crimo.Infrastructure.Persistence;
using Crimo.IntegrationTests.Auth;
using Crimo.IntegrationTests.Jobs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Conversations;

/// <summary>Um corretor, um cliente e a fila, com a IA e o WhatsApp simulados.</summary>
public abstract class ConversationTestBase : IClassFixture<CrimoApiFactory>, IAsyncLifetime
{
    protected ManualClock Clock { get; } = new();
    protected TestAssistant Assistant { get; }
    protected TestGateway Gateway { get; } = new();
    protected TestPush Push { get; } = new();
    protected WebApplicationFactory<Program> Factory { get; }
    protected TestBroker Broker { get; private set; } = null!;

    protected ConversationTestBase(CrimoApiFactory factory, Action<IServiceCollection>? configure = null)
    {
        Assistant = new TestAssistant(factory.Services.GetRequiredService<IAssistant>());
        Factory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IAssistant>(Assistant);
            services.AddSingleton<IWhatsAppGateway>(Gateway);
            services.AddSingleton<IPushGateway>(Push);
            configure?.Invoke(services);
        }));
    }

    protected static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => Broker = await TestBroker.CreateAsync(Factory.Services);

    public ValueTask DisposeAsync() => Factory.DisposeAsync();

    protected async Task<AnswerConversationJob> ReceiveAsync(string? body, MessageType type = MessageType.Text)
    {
        Clock.Advance(TimeSpan.FromSeconds(1));
        PhoneNumber.TryParse("88999990001", out var phone);
        var externalId = WhatsAppEvents.NewId();
        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ConversationService>().ReceiveAsync(
            new IncomingBatch(
                Broker.PhoneNumberId,
                [new IncomingMessage(externalId, new WhatsAppSender(null, phone, "Maria Exemplo"), type, body, Clock.GetUtcNow())]),
            CancellationToken);

        await using var context = TestDatabase.CreateContext();
        var message = await context.Messages.SingleAsync(message => message.ExternalId == externalId, CancellationToken);
        // Com a mesma hora, a ordem entre esta mensagem e a resposta seria sorteada.
        Clock.Advance(TimeSpan.FromSeconds(1));
        return new AnswerConversationJob(message.ConversationId, message.Id);
    }

    protected Task RunAsync(AnswerConversationJob job)
    {
        Clock.Advance(TimeSpan.FromSeconds(1));
        return UseHandlerAsync(handler => handler.HandleAsync(PayloadOf(job), CancellationToken));
    }

    protected async Task UseHandlerAsync(Func<IJobHandler, Task> use)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await use(scope.ServiceProvider.GetServices<IJobHandler>().Single(handler => handler.Type == AnswerConversationJob.Type));
    }

    protected static JsonElement PayloadOf(AnswerConversationJob job) =>
        JsonSerializer.SerializeToElement(job, JsonSerializerOptions.Web);

    protected async Task<Property> AddPropertyAsync(Guid? brokerId = null)
    {
        var property = Property.Create(
            brokerId ?? Broker.Id,
            new PropertyDetails("Residencial Exemplo", "Casa", "Bairro Exemplo", 100_000m, true, "2 quartos."),
            Clock.GetUtcNow());
        await using var context = TestDatabase.CreateContext();
        context.Add(property);
        await context.SaveChangesAsync(CancellationToken);
        return property;
    }

    protected async Task<Guid> ScheduleFollowUpAsync(AnswerConversationJob job)
    {
        await using var context = TestDatabase.CreateContext();
        var conversation = await context.Conversations.SingleAsync(item => item.Id == job.ConversationId, CancellationToken);
        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<NextActionService>().CreateAsync(
            Broker.Id, conversation.ContactId, NextActionType.FollowUp, Clock.GetUtcNow().AddDays(7), null, CancellationToken);
        return conversation.ContactId;
    }

    /// <summary>O corretor já gastou hoje tudo o que podia.</summary>
    protected async Task ReachSpendLimitAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SpendingService>()
            .RegisterAsync(Broker.Id, SpendingRules.DefaultDailyLimit);
    }

    protected static async Task GiveControlAsync(AnswerConversationJob job, ConversationControl control)
    {
        await using var context = TestDatabase.CreateContext();
        var conversation = await context.Conversations.SingleAsync(item => item.Id == job.ConversationId, CancellationToken);

        if (control == ConversationControl.Broker)
        {
            conversation.TakeOver();
        }
        else
        {
            conversation.CallBroker(HandoffReason.RequestedHuman, "Teste", DateTimeOffset.UtcNow);
        }

        await context.SaveChangesAsync(CancellationToken);
    }

    protected static async Task<ConversationControl> ControlAsync(AnswerConversationJob job)
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.Conversations.SingleAsync(item => item.Id == job.ConversationId, CancellationToken)).Control;
    }

    protected static async Task<Handoff> HandoffAsync(AnswerConversationJob job)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Handoffs.SingleAsync(handoff => handoff.ConversationId == job.ConversationId, CancellationToken);
    }

    protected static async Task<AiRunOutcome> OutcomeAsync(AnswerConversationJob job) =>
        Assert.Single(await OutcomesAsync(job));

    protected static async Task<List<AiRunOutcome>> OutcomesAsync(AnswerConversationJob job)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.AiRuns.Where(run => run.ConversationId == job.ConversationId)
            .OrderBy(run => run.CreatedAt).Select(run => run.Outcome).ToListAsync(CancellationToken);
    }

    protected async Task<List<(FactKind Kind, string Value, Guid? MessageId)>> FactsAsync(AnswerConversationJob job)
    {
        await using var context = TestDatabase.CreateContext();
        var contactId = (await context.Conversations.SingleAsync(item => item.Id == job.ConversationId, CancellationToken)).ContactId;
        var facts = await context.ContactFacts.Where(fact => fact.ContactId == contactId).ToListAsync(CancellationToken);
        return [.. facts.OrderBy(fact => fact.Kind).Select(fact => (fact.Kind, fact.Value, fact.SourceMessageId))];
    }

    protected static async Task<List<Message>> MessagesAsync(AnswerConversationJob job)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Messages.Where(message => message.ConversationId == job.ConversationId)
            .OrderBy(message => message.CreatedAt).ToListAsync(CancellationToken);
    }

    /// <summary>Responde como o simulador, a não ser que o teste diga outra coisa.</summary>
    protected sealed class TestAssistant(IAssistant simulator) : IAssistant
    {
        public ConcurrentQueue<AssistantRequest> Requests { get; } = [];

        public Func<Task> BeforeReply { get; set; } = () => Task.CompletedTask;

        public Func<AssistantRequest, AssistantReply>? Reply { get; set; }

        public string Model => simulator.Model;

        public string PromptVersion => simulator.PromptVersion;

        public async Task<AssistantReply> ReplyAsync(AssistantRequest request, CancellationToken cancellationToken)
        {
            Requests.Enqueue(request);
            await BeforeReply();
            return Reply?.Invoke(request) ?? await simulator.ReplyAsync(request, cancellationToken);
        }
    }

    protected sealed class TestPush : IPushGateway
    {
        public ConcurrentQueue<(string Endpoint, PushNotification Notification)> Sent { get; } = [];

        /// <summary>O que o serviço do navegador responde para cada endereço.</summary>
        public Func<string, bool> Answer { get; set; } = _ => true;

        public Task<bool> SendAsync(
            PushSubscription subscription, PushNotification notification, CancellationToken cancellationToken)
        {
            var isAccepted = Answer(subscription.Endpoint);
            Sent.Enqueue((subscription.Endpoint, notification));
            return Task.FromResult(isAccepted);
        }
    }

    protected sealed class TestGateway : IWhatsAppGateway
    {
        public ConcurrentQueue<(string Id, string PhoneNumberId, WhatsAppRecipient Recipient, string Text)> Sent { get; } = [];

        public bool Fails { get; set; }

        /// <summary>O WhatsApp não responde quando perguntam os modelos.</summary>
        public bool FailsToList { get; set; }

        public List<MessageTemplate> Templates { get; } =
        [
            new(MessageTemplate.FollowUp, "Podemos continuar nossa conversa?"),
            new(MessageTemplate.Reactivation, "Ainda procura imóvel?"),
        ];

        public Task<IReadOnlyList<MessageTemplate>> ListApprovedTemplatesAsync(
            string phoneNumberId, CancellationToken cancellationToken) =>
            FailsToList ? throw new HttpRequestException() : Task.FromResult<IReadOnlyList<MessageTemplate>>(Templates);

        public Task<string> SendTemplateAsync(
            string phoneNumberId, WhatsAppRecipient recipient, string templateName, CancellationToken cancellationToken) =>
            SendTextAsync(phoneNumberId, recipient, $"modelo {templateName}", cancellationToken);

        public Task<string> SendTextAsync(
            string phoneNumberId, WhatsAppRecipient recipient, string text, CancellationToken cancellationToken)
        {
            if (Fails)
            {
                throw new HttpRequestException();
            }

            var id = WhatsAppEvents.NewId();
            Sent.Enqueue((id, phoneNumberId, recipient, text));
            return Task.FromResult(id);
        }
    }
}
