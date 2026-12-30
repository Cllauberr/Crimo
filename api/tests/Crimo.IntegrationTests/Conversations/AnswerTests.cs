using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Crimo.Application.Assistant;
using Crimo.Application.Contacts;
using Crimo.Application.Conversations;
using Crimo.Application.Jobs;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Domain.Knowledge;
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

/// <summary>Da mensagem recebida até a resposta enviada, com a IA e o WhatsApp simulados.</summary>
public sealed class AnswerTests(CrimoApiFactory factory) : ConversationTestBase(factory)
{
    private const string AskPrice = "qnto ta a casa do residencial exemplo?";

    [Fact]
    public async Task New_contact_gets_one_answer_for_what_was_written_in_pieces()
    {
        var first = await ReceiveAsync("oi bom dia, vi o anuncio de vcs, to querendo comprar uma casa");
        var second = await ReceiveAsync("pago aluguel hj e queria sair disso");

        await RunAsync(first);
        await RunAsync(second);
        await RunAsync(second);

        var sent = Assert.Single(Gateway.Sent);
        Assert.Equal((Broker.PhoneNumberId, "+5588999990001"), (sent.PhoneNumberId, sent.Recipient.Phone));
        Assert.Contains("região", sent.Text);
        var answer = (await MessagesAsync(first))[^1];
        Assert.Equal((MessageAuthor.Ai, MessageStatus.Sent, sent.Text, sent.Id), (answer.Author, answer.Status, answer.Body, answer.ExternalId));
        Assert.Equal(ConversationControl.Ai, await ControlAsync(first));
    }

    [Fact]
    public async Task Answer_keeps_the_instructions_and_the_data_it_used()
    {
        var property = await AddPropertyAsync();
        var job = await ReceiveAsync(AskPrice);

        await RunAsync(job);

        Assert.Contains("R$ 100.000,00", Assert.Single(Gateway.Sent).Text);
        await using var context = TestDatabase.CreateContext();
        var run = await context.AiRuns.SingleAsync(run => run.ConversationId == job.ConversationId, CancellationToken);
        Assert.Equal((await MessagesAsync(job))[^1].AiRunId, run.Id);
        Assert.Equal(("simulado", "1", AiRunOutcome.Answered), (run.Model, run.PromptVersion, run.Outcome));
        Assert.Equal([property.Id], run.UsedSources);
    }

    [Fact]
    public async Task Document_card_and_account_numbers_never_reach_the_AI()
    {
        string[] bodies =
        [
            "meu cpf é 111.444.777-35 e o cartão 4111 1111 1111 1111",
            "minha conta é",
            "12345-6",
            "tenho R$ 45.500,00 de entrada, me liga 88999990001 dia 10/12",
        ];
        var job = await ReceiveAsync(bodies[0]);
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var contact = (await scope.ServiceProvider.GetRequiredService<IConversationRepository>()
                .FindTargetAsync(job.ConversationId, CancellationToken))!.Contact;
            await using var facts = TestDatabase.CreateContext();
            facts.Add(new ContactFact
            {
                ContactId = contact.Id,
                Kind = FactKind.IncomeType,
                Value = "Autônomo, cnpj 11.222.333/0001-81",
                Status = FactStatus.Declared,
                CreatedAt = Clock.GetUtcNow(),
            });
            await facts.SaveChangesAsync(CancellationToken);
        }

        foreach (var body in bodies[1..])
        {
            job = await ReceiveAsync(body);
        }

        await RunAsync(job);

        var request = Assert.Single(Assistant.Requests);
        Assert.Equal(
            ["meu cpf é [documento] e o cartão [cartão]", bodies[1], "[conta]", bodies[3]],
            request.History.Select(message => message.Body));
        Assert.Equal("Autônomo, cnpj [documento]", Assert.Single(request.KnownFacts).Value);
        Assert.Equal(HandoffReason.SensitiveData, (await HandoffAsync(job)).Reason);
        Assert.Equal(bodies, (await MessagesAsync(job)).Take(bodies.Length).Select(message => message.Body));
        Assert.Contains((FactKind.IncomeType, "Autônomo, cnpj 11.222.333/0001-81", null), await FactsAsync(job));
    }

    [Fact]
    public async Task New_attempt_sends_the_same_answer_without_asking_again()
    {
        var job = await ReceiveAsync("oi");
        Gateway.Fails = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => RunAsync(job));
        Assert.Equal(MessageStatus.Queued, (await MessagesAsync(job))[^1].Status);

        Gateway.Fails = false;
        await RunAsync(job);
        await RunAsync(job);

        Assert.Single(Gateway.Sent);
        Assert.Single(Assistant.Requests);
        Assert.Equal([MessageStatus.Received, MessageStatus.Sent], (await MessagesAsync(job)).Select(message => message.Status));
    }

    [Fact]
    public async Task Pending_answer_does_not_go_after_the_broker_takes_over()
    {
        var job = await ReceiveAsync("oi");
        Gateway.Fails = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => RunAsync(job));
        await GiveControlAsync(job, ConversationControl.Broker);

        Gateway.Fails = false;
        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        Assert.Equal(MessageStatus.Failed, (await MessagesAsync(job))[^1].Status);
        Assert.Equal(ConversationControl.Broker, await ControlAsync(job));
    }

    [Theory]
    [InlineData("A casa sai por R$ 90.000,00.", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("LONGA", null)]
    [InlineData("Olá!", "11111111-1111-1111-1111-111111111111")]
    public async Task Answer_that_fails_the_check_never_reaches_the_contact(string? text, string? source)
    {
        await AddPropertyAsync();
        var job = await ReceiveAsync("quanto fica?");
        Assistant.Reply = _ => new AssistantReply
        {
            Text = text == "LONGA" ? new string('a', 4097) : text,
            Sources = source is null ? [] : [Guid.Parse(source)],
        };

        await RunAsync(job);

        Assert.Equal(AnswerService.HandoffNotice, Assert.Single(Gateway.Sent).Text);
        Assert.Equal(ConversationControl.WaitingBroker, await ControlAsync(job));
        Assert.Equal(AiRunOutcome.Blocked, await OutcomeAsync(job));
        Assert.Equal(HandoffReason.AiFailure, (await HandoffAsync(job)).Reason);
    }

    [Fact]
    public async Task After_calling_the_broker_the_AI_is_silent()
    {
        var first = await ReceiveAsync("isso é robo? quero falar com o corretor");
        await RunAsync(first);
        var second = await ReceiveAsync("oi?");
        await RunAsync(second);

        Assert.Contains("assistente virtual", Assert.Single(Gateway.Sent).Text);
        Assert.Equal(ConversationControl.WaitingBroker, await ControlAsync(first));
        Assert.Equal([AiRunOutcome.HandedOff, AiRunOutcome.ReadOnly], await OutcomesAsync(first));
        var handoff = await HandoffAsync(first);
        Assert.Equal((HandoffReason.RequestedHuman, "Pediu para falar com o corretor."), (handoff.Reason, handoff.Summary));
    }

    [Fact]
    public async Task Message_that_arrives_while_the_AI_writes_is_answered_together()
    {
        var first = await ReceiveAsync("oi");
        AnswerConversationJob? second = null;
        Assistant.BeforeReply = async () => second ??= await ReceiveAsync("to querendo comprar uma casa");

        await RunAsync(first);
        Assert.Empty(Gateway.Sent);
        Assert.Equal(AiRunOutcome.Discarded, await OutcomeAsync(first));
        await RunAsync(second!);

        Assert.Contains("região", Assert.Single(Gateway.Sent).Text);
    }

    [Fact]
    public async Task Broker_who_takes_over_while_the_AI_writes_is_not_interrupted()
    {
        var job = await ReceiveAsync("oi");
        Assistant.BeforeReply = () => GiveControlAsync(job, ConversationControl.Broker);

        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        Assert.Single(await MessagesAsync(job));
        Assert.Equal(ConversationControl.Broker, await ControlAsync(job));
    }

    [Fact]
    public async Task Request_to_stop_is_registered_in_silence_until_the_contact_writes_again()
    {
        var job = await ReceiveAsync("oi");
        await RunAsync(job);
        var contactId = await ScheduleFollowUpAsync(job);

        await RunAsync(await ReceiveAsync("para de me mandar msg por favor"));

        Assert.Single(Gateway.Sent);
        await using (var context = TestDatabase.CreateContext())
        {
            var record = await context.ConsentRecords.SingleAsync(record => record.ContactId == contactId, CancellationToken);
            Assert.Equal((ConsentStatus.Revoked, "Pediu no WhatsApp"), (record.Status, record.Origin));
            Assert.Equal(ConsentStatus.Revoked, (await context.Contacts.SingleAsync(contact => contact.Id == contactId, CancellationToken)).Consent);
            var followUp = await context.NextActions.SingleAsync(
                action => action.ContactId == contactId && action.Type == NextActionType.FollowUp, CancellationToken);
            Assert.Equal(NextActionStatus.Canceled, followUp.Status);
            Assert.Equal(AuditActor.Ai, (await context.AuditEntries.SingleAsync(
                entry => entry.EntityId == contactId && entry.Action == AuditAction.ConsentRegistered, CancellationToken)).Actor);
        }

        await RunAsync(await ReceiveAsync("mudei de ideia, to querendo comprar uma casa"));
        Assert.Equal(2, Gateway.Sent.Count);
    }

    [Theory]
    [InlineData(MessageType.Audio)]
    [InlineData(MessageType.Image)]
    [InlineData(MessageType.Unsupported)]
    public async Task Media_goes_to_the_broker_without_the_AI_seeing_it(MessageType type)
    {
        var job = await ReceiveAsync(null, type);

        await RunAsync(job);

        Assert.Empty(Assistant.Requests);
        Assert.Equal(AnswerService.HandoffNotice, Assert.Single(Gateway.Sent).Text);
        Assert.Equal(ConversationControl.WaitingBroker, await ControlAsync(job));
        Assert.Equal(HandoffReason.Media, (await HandoffAsync(job)).Reason);
    }

    [Fact]
    public async Task Refused_text_does_not_lose_the_reason_of_the_transfer()
    {
        var job = await ReceiveAsync("faz por 90?");
        var summary = new string('a', Handoff.SummaryMaxLength + 1);
        Assistant.Reply = _ => new AssistantReply
        {
            Text = "Fechado por 90 mil!",
            Handoff = new HandoffRequest(HandoffReason.Negotiation, summary),
        };

        await RunAsync(job);

        Assert.Equal(AnswerService.HandoffNotice, Assert.Single(Gateway.Sent).Text);
        var handoff = await HandoffAsync(job);
        Assert.Equal((HandoffReason.Negotiation, Handoff.SummaryMaxLength), (handoff.Reason, handoff.Summary.Length));
    }

    [Fact]
    public async Task Long_summary_is_not_cut_in_the_middle_of_an_emoji()
    {
        var job = await ReceiveAsync("faz por 90?");
        // O limite, menos as reticências, cai no meio do emoji.
        var text = new string('a', Handoff.SummaryMaxLength - 2);
        Assistant.Reply = _ => new AssistantReply
        {
            Text = "Vou chamar o corretor.",
            Handoff = new HandoffRequest(HandoffReason.Negotiation, $"{text}😀 fim"),
        };

        await RunAsync(job);

        Assert.Equal($"{text}…", (await HandoffAsync(job)).Summary);
    }

    [Fact]
    public async Task Media_does_not_hide_why_the_AI_called_the_broker()
    {
        await ReceiveAsync(null, MessageType.Audio);
        var job = await ReceiveAsync("quero falar com o corretor, e urgente");

        await RunAsync(job);

        var handoff = await HandoffAsync(job);
        Assert.Equal(HandoffReason.RequestedHuman, handoff.Reason);
        Assert.Contains("áudio", handoff.Summary);
        Assert.Contains("Pediu para falar com o corretor", handoff.Summary);
    }

    [Fact]
    public async Task Facts_are_kept_once_with_the_message_they_came_from()
    {
        var first = await ReceiveAsync("aqui em crateus msm, uns 6 meses. trabalho por conta propria, tiro uns 3 mil, tenho um fgts antigo mas nem sei qnto");
        await RunAsync(first);
        await RunAsync(await ReceiveAsync("é aqui em crateus"));

        Assert.Equal(
            [
                (FactKind.Region, "Crateús", first.MessageId),
                (FactKind.PurchaseTimeframe, "Cerca de 6 meses", first.MessageId),
                (FactKind.DeclaredIncome, "Cerca de R$ 3.000", first.MessageId),
                (FactKind.IncomeType, "Autônomo", first.MessageId),
                (FactKind.Fgts, "Tem, sem saber o valor", first.MessageId),
            ],
            await FactsAsync(first));
        Assert.Contains(new KnownFact(FactKind.Region, "Crateús"), Assistant.Requests.Last().KnownFacts);
    }

    [Fact]
    public async Task Fact_without_a_message_of_the_contact_is_dropped()
    {
        await RunAsync(await ReceiveAsync("oi"));
        var job = await ReceiveAsync("tudo bem?");
        Assistant.Reply = request => new AssistantReply
        {
            Text = "Tudo!",
            Facts =
            [
                new ExtractedFact(FactKind.Region, "Inventada", Guid.NewGuid()),
                new ExtractedFact(FactKind.Interest, "Dito pela IA", request.History.First(item => item.Author == MessageAuthor.Ai).Id),
                new ExtractedFact(FactKind.PropertyType, " ", job.MessageId),
                new ExtractedFact((FactKind)99, "Tipo inexistente", job.MessageId),
            ],
        };

        await RunAsync(job);

        Assert.Empty(await FactsAsync(job));
    }

    [Theory]
    [InlineData(ConversationControl.Broker)]
    [InlineData(ConversationControl.WaitingBroker)]
    public async Task MC16_While_the_broker_is_in_control_the_AI_only_reads(ConversationControl control)
    {
        var job = await ReceiveAsync("pago aluguel, vc faz por 90?");
        await GiveControlAsync(job, control);

        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        Assert.Single(await MessagesAsync(job));
        Assert.Equal((FactKind.PaysRent, "Sim", job.MessageId), Assert.Single(await FactsAsync(job)));
        Assert.Equal(control, await ControlAsync(job));
        Assert.Equal(AiRunOutcome.ReadOnly, await OutcomeAsync(job));
    }

    [Fact]
    public async Task Request_to_stop_is_registered_even_with_the_broker_in_control()
    {
        var job = await ReceiveAsync("para de me mandar msg por favor");
        await GiveControlAsync(job, ConversationControl.Broker);

        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        await using var context = TestDatabase.CreateContext();
        var conversation = await context.Conversations.SingleAsync(item => item.Id == job.ConversationId, CancellationToken);
        Assert.Equal(
            ConsentStatus.Revoked, (await context.Contacts.SingleAsync(item => item.Id == conversation.ContactId, CancellationToken)).Consent);
        Assert.Equal(ConversationControl.Broker, conversation.Control);
    }

    [Fact]
    public async Task Broker_corrects_a_fact_and_the_AI_does_not_change_it()
    {
        var job = await ReceiveAsync("aqui em crateus");
        await RunAsync(job);
        using var client = await Broker.OpenSessionAsync(Factory.CreateClient());
        using var other = await (await TestBroker.CreateAsync(Factory.Services)).OpenSessionAsync(Factory.CreateClient());
        var contacts = await client.GetFromJsonAsync<JsonElement>("/api/contacts", CancellationToken);
        var route = $"/api/contacts/{contacts.GetProperty("items")[0].GetProperty("id").GetGuid()}";
        async Task<string[]> ListAsync() => [.. (await client.GetFromJsonAsync<JsonElement>(route, CancellationToken))
            .GetProperty("facts").EnumerateArray()
            .Select(fact => $"{fact.GetProperty("value").GetString()} {fact.GetProperty("status").GetString()}")];
        var detail = await client.GetFromJsonAsync<JsonElement>(route, CancellationToken);
        var factRoute = $"{route}/facts/{detail.GetProperty("facts")[0].GetProperty("id").GetGuid()}";

        using var stolen = await other.PatchAsJsonAsync(factRoute, new { value = "Sobral" }, CancellationToken);
        using var blank = await client.PatchAsJsonAsync(factRoute, new { value = " " }, CancellationToken);
        using var unknown = await client.PatchAsJsonAsync($"{route}/facts/{Guid.NewGuid()}", new { value = "Sobral" }, CancellationToken);
        Assert.Equal(["Crateús Declared"], await ListAsync());
        using var corrected = await client.PatchAsJsonAsync(factRoute, new { value = "Novo Oriente" }, CancellationToken);
        using var late = await client.PatchAsJsonAsync(factRoute, new { value = "Sobral" }, CancellationToken);
        await RunAsync(await ReceiveAsync("aqui em crateus"));

        Assert.Equal(
            [HttpStatusCode.NotFound, HttpStatusCode.BadRequest, HttpStatusCode.NotFound, HttpStatusCode.OK, HttpStatusCode.Conflict],
            new[] { stolen, blank, unknown, corrected, late }.Select(response => response.StatusCode));
        Assert.Equal(["Novo Oriente Confirmed", "Crateús Conflict"], await ListAsync());
    }

    [Fact]
    public async Task Fact_confirmed_while_the_AI_writes_is_not_replaced()
    {
        await RunAsync(await ReceiveAsync("aqui em crateus"));
        var job = await ReceiveAsync("mudei, quero sobral");
        using var client = await Broker.OpenSessionAsync(Factory.CreateClient());
        Assistant.BeforeReply = () => ConfirmAsync(client, job, "Crateús");
        Assistant.Reply = _ => new AssistantReply
        {
            Text = "Certo!",
            Facts = [new ExtractedFact(FactKind.Region, "Sobral", job.MessageId)],
        };

        await RunAsync(job);

        Assert.Equal([("Crateús", FactStatus.Confirmed), ("Sobral", FactStatus.Conflict)], await FactHistoryAsync(job));
    }

    [Fact]
    public async Task Request_to_stop_that_was_undone_is_not_obeyed_again()
    {
        var job = await ReceiveAsync("para de me mandar msg por favor");
        await RunAsync(job);
        using var client = await Broker.OpenSessionAsync(Factory.CreateClient());
        await using var context = TestDatabase.CreateContext();
        var contactId = (await context.Contacts.SingleAsync(item => item.BrokerId == Broker.Id, CancellationToken)).Id;
        Clock.Advance(TimeSpan.FromSeconds(1));
        using var consent = await client.PutAsJsonAsync(
            $"/api/contacts/{contactId}/consent", new { status = "Granted", origin = "Falou por telefone" }, CancellationToken);
        consent.EnsureSuccessStatusCode();

        await RunAsync(await ReceiveAsync("oi"));

        Assert.Single(Gateway.Sent);
        Assert.Equal(
            ConsentStatus.Granted,
            (await context.Contacts.AsNoTracking().SingleAsync(item => item.Id == contactId, CancellationToken)).Consent);
    }

    [Fact]
    public async Task Old_message_does_not_contradict_the_correction_of_the_broker()
    {
        var job = await ReceiveAsync("aqui em crateus");
        await GiveControlAsync(job, ConversationControl.Broker);
        await RunAsync(job);
        using var client = await Broker.OpenSessionAsync(Factory.CreateClient());
        await ConfirmAsync(client, job, "Novo Oriente");

        await RunAsync(await ReceiveAsync("blz"));

        Assert.Equal(
            [("Crateús", FactStatus.Superseded), ("Novo Oriente", FactStatus.Confirmed)], await FactHistoryAsync(job));
    }

    [Fact]
    public async Task Fact_is_declared_only_once_while_the_AI_only_reads()
    {
        var job = await ReceiveAsync("tiro uns 3 mil");
        await GiveControlAsync(job, ConversationControl.Broker);
        // Lê a conversa inteira toda vez, como um modelo de verdade faria.
        Assistant.Reply = request => new AssistantReply
        {
            Facts = [.. request.History
                .Where(message => message.Body!.Any(char.IsDigit))
                .Select(message => new ExtractedFact(FactKind.DeclaredIncome, message.Body!, message.Id))],
        };

        await RunAsync(job);
        await RunAsync(await ReceiveAsync("na vdd ganho 2500"));
        await RunAsync(await ReceiveAsync("blz"));
        await RunAsync(await ReceiveAsync("ok"));

        Assert.Equal(
            [("tiro uns 3 mil", FactStatus.Superseded), ("na vdd ganho 2500", FactStatus.Declared)],
            await FactHistoryAsync(job));
    }

    [Fact]
    public async Task Reading_that_was_discarded_does_not_lose_the_facts()
    {
        var first = await ReceiveAsync("aqui em crateus");
        AnswerConversationJob? second = null;
        Assistant.BeforeReply = async () => second ??= await ReceiveAsync("oi");

        await RunAsync(first);
        Assert.Empty(await FactHistoryAsync(first));
        await RunAsync(second!);

        Assert.Equal([("Crateús", FactStatus.Declared)], await FactHistoryAsync(first));
    }

    [Fact]
    public async Task Broker_sees_who_waits_in_the_day_and_in_the_contact()
    {
        var job = await ReceiveAsync("se eu der 40 mil de entrada vc faz por 90?");
        await RunAsync(job);
        using var client = await Broker.OpenSessionAsync(Factory.CreateClient());
        using var other = await (await TestBroker.CreateAsync(Factory.Services)).OpenSessionAsync(Factory.CreateClient());

        var day = await client.GetFromJsonAsync<JsonElement>("/api/day", CancellationToken);
        var waiting = Assert.Single(day.GetProperty("handoffs").EnumerateArray());
        var contactId = waiting.GetProperty("contact").GetProperty("id").GetGuid();
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/contacts/{contactId}", CancellationToken);
        var othersDay = await other.GetFromJsonAsync<JsonElement>("/api/day", CancellationToken);

        Assert.Equal("Negotiation", waiting.GetProperty("handoff").GetProperty("reason").GetString());
        Assert.Contains("por 90", waiting.GetProperty("handoff").GetProperty("summary").GetString());
        var conversation = detail.GetProperty("conversation");
        Assert.Equal("WaitingBroker", conversation.GetProperty("control").GetString());
        Assert.Equal(
            waiting.GetProperty("handoff").GetProperty("id").GetGuid(),
            conversation.GetProperty("openHandoff").GetProperty("id").GetGuid());
        Assert.Empty(othersDay.GetProperty("handoffs").EnumerateArray());
    }

    [Fact]
    public async Task Text_beside_media_does_not_make_the_AI_answer()
    {
        await ReceiveAsync(null, MessageType.Audio);
        var job = await ReceiveAsync("to querendo comprar uma casa");

        await RunAsync(job);

        Assert.Equal(AnswerService.HandoffNotice, Assert.Single(Gateway.Sent).Text);
        Assert.Equal(ConversationControl.WaitingBroker, await ControlAsync(job));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(25)]
    public async Task Request_to_stop_is_obeyed_even_beside_media_or_when_it_is_old(int hours)
    {
        var audio = await ReceiveAsync(null, MessageType.Audio);
        await ScheduleFollowUpAsync(audio);
        var job = await ReceiveAsync("para de me mandar msg por favor");
        Clock.Advance(TimeSpan.FromHours(hours));

        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        await using var context = TestDatabase.CreateContext();
        var conversation = await context.Conversations.SingleAsync(item => item.Id == job.ConversationId, CancellationToken);
        Assert.Equal(ConversationControl.Ai, conversation.Control);
        var contact = await context.Contacts.SingleAsync(contact => contact.Id == conversation.ContactId, CancellationToken);
        Assert.Equal(ConsentStatus.Revoked, contact.Consent);
        Assert.False(await context.NextActions.AnyAsync(
            action => action.ContactId == contact.Id
                && action.Type == NextActionType.FollowUp
                && action.Status == NextActionStatus.Pending,
            CancellationToken));
    }

    [Theory]
    [InlineData("para de me mandar msg por favor", 0)]
    [InlineData("to querendo comprar uma casa", 1)]
    public async Task Late_answer_does_not_go_after_a_newer_message(string newer, int expectedAnswers)
    {
        var first = await ReceiveAsync("oi");
        Gateway.Fails = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => RunAsync(first));
        var second = await ReceiveAsync(newer);

        Gateway.Fails = false;
        await RunAsync(first);
        Assert.Empty(Gateway.Sent);
        await RunAsync(second);

        Assert.Equal(expectedAnswers, Gateway.Sent.Count);
        // A IA não considera como dito o que o cliente não recebeu.
        Assert.All(Assistant.Requests.Last().History, message => Assert.Equal(MessageAuthor.Contact, message.Author));
    }

    [Fact]
    public async Task Late_notice_of_transfer_may_be_lost_but_the_broker_was_called()
    {
        var first = await ReceiveAsync("quero falar com o corretor");
        Gateway.Fails = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => RunAsync(first));
        var second = await ReceiveAsync("para de me mandar msg por favor");

        Gateway.Fails = false;
        await RunAsync(first);
        await RunAsync(second);

        Assert.Empty(Gateway.Sent);
        Assert.Equal(ConversationControl.WaitingBroker, await ControlAsync(first));
    }

    [Fact]
    public async Task Old_message_is_not_answered_and_goes_to_the_broker()
    {
        var job = await ReceiveAsync("oi");
        Clock.Advance(TimeSpan.FromHours(24));

        await RunAsync(job);

        Assert.Empty(Gateway.Sent);
        Assert.Single(await MessagesAsync(job));
        Assert.Equal(ConversationControl.WaitingBroker, await ControlAsync(job));
        Assert.Contains("24 horas", (await HandoffAsync(job)).Summary);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task When_the_attempts_end_the_broker_is_called(bool assistantWorks)
    {
        var job = await ReceiveAsync("oi");
        Gateway.Fails = true;
        Assistant.BeforeReply = () => assistantWorks ? Task.CompletedTask : throw new HttpRequestException();
        await Assert.ThrowsAsync<HttpRequestException>(() => RunAsync(job));

        await UseHandlerAsync(handler => handler.GiveUpAsync(PayloadOf(job), CancellationToken));

        Assert.Equal(ConversationControl.WaitingBroker, await ControlAsync(job));
        Assert.DoesNotContain(await MessagesAsync(job), message => message.Status == MessageStatus.Queued);
        Assert.Equal(HandoffReason.AiFailure, (await HandoffAsync(job)).Reason);
    }

    [Fact]
    public async Task Assistant_receives_only_the_data_of_this_broker()
    {
        var own = await AddPropertyAsync();
        var other = await TestBroker.CreateAsync(Factory.Services);
        await AddPropertyAsync(other.Id);

        await RunAsync(await ReceiveAsync("oi"));

        Assert.Equal([own.Id], Assert.Single(Assistant.Requests).Properties.Select(property => property.Id));
    }

    /// <summary>Todos os registros, inclusive os substituídos, na ordem em que surgiram.</summary>
    private static async Task<List<(string Value, FactStatus Status)>> FactHistoryAsync(AnswerConversationJob job)
    {
        await using var context = TestDatabase.CreateContext();
        var facts = await (
            from fact in context.ContactFacts
            join conversation in context.Conversations on fact.ContactId equals conversation.ContactId
            where conversation.Id == job.ConversationId
            orderby fact.CreatedAt, fact.Id
            select fact).ToListAsync(CancellationToken);
        return [.. facts.Select(fact => (fact.Value, fact.Status))];
    }

    /// <summary>O corretor confirma ou corrige o único fato da ficha.</summary>
    private static async Task ConfirmAsync(HttpClient client, AnswerConversationJob job, string value)
    {
        await using var context = TestDatabase.CreateContext();
        var fact = await (
            from item in context.ContactFacts
            join conversation in context.Conversations on item.ContactId equals conversation.ContactId
            where conversation.Id == job.ConversationId
            select item).SingleAsync(CancellationToken);
        using var response = await client.PatchAsJsonAsync(
            $"/api/contacts/{fact.ContactId}/facts/{fact.Id}", new { value }, CancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
