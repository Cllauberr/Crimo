using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Xunit;

namespace Crimo.UnitTests.Conversations;

public class SendingPolicyTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2027-01-11T10:00:00-03:00");
    private static readonly DateTimeOffset Received = Now.AddSeconds(-1);

    [Theory]
    [InlineData("00:00:01", null)]
    [InlineData("23:59:59", null)]
    [InlineData("24:00:00", SendingRefusal.WindowClosed)]
    [InlineData("48:00:00", SendingRefusal.WindowClosed)]
    public void Free_text_goes_only_within_24_hours_of_the_last_message(string elapsed, SendingRefusal? expected)
    {
        var parts = elapsed.Split(':').Select(int.Parse).ToArray();
        var conversation = Conversation(lastInboundAt: Now - new TimeSpan(parts[0], parts[1], parts[2]));

        Assert.Equal(expected, SendingPolicy.CheckReply(MessageAuthor.Ai, Contact(), conversation, Received, Now));
        Assert.Equal(expected, SendingPolicy.CheckReply(MessageAuthor.Broker, Contact(), conversation, Received, Now));
    }

    [Fact]
    public void Who_never_wrote_has_no_open_window() =>
        Assert.Equal(
            SendingRefusal.WindowClosed,
            SendingPolicy.CheckReply(MessageAuthor.Broker, Contact(), Conversation(lastInboundAt: null), Received, Now));

    [Theory]
    [InlineData(ConversationControl.WaitingBroker)]
    [InlineData(ConversationControl.Broker)]
    public void Ai_is_silent_while_the_broker_is_in_control(ConversationControl control)
    {
        var contact = Contact(ConsentStatus.Granted, Now.AddDays(-30));
        var conversation = Conversation(Now.AddMinutes(-1), control);

        Assert.Equal(SendingRefusal.AiNotInControl, SendingPolicy.CheckReply(MessageAuthor.Ai, contact, conversation, Received, Now));
        Assert.Equal(SendingRefusal.AiNotInControl, SendingPolicy.CheckTemplate(MessageAuthor.Ai, contact, conversation));
        Assert.Null(SendingPolicy.CheckReply(MessageAuthor.Broker, contact, conversation, Received, Now));
        Assert.Null(SendingPolicy.CheckTemplate(MessageAuthor.Broker, contact, conversation));
    }

    [Theory]
    [InlineData(ConversationControl.Ai, null)]
    [InlineData(ConversationControl.WaitingBroker, null)]
    [InlineData(ConversationControl.Broker, SendingRefusal.AiNotInControl)]
    public void Pending_reply_goes_until_the_broker_takes_over(ConversationControl control, SendingRefusal? expected)
    {
        var conversation = Conversation(Now.AddMinutes(-1), control);

        Assert.Equal(expected, SendingPolicy.CheckPendingReply(Contact(), conversation, Received, Now));
        Assert.Equal(
            expected ?? SendingRefusal.WindowClosed,
            SendingPolicy.CheckPendingReply(Contact(), conversation, Received, Now.AddDays(1)));
    }

    [Fact]
    public void Ai_does_not_answer_the_request_to_stop()
    {
        var contact = Contact(ConsentStatus.Revoked, Now);
        var conversation = Conversation(lastInboundAt: Now.AddSeconds(-5));

        Assert.Equal(
            SendingRefusal.ConsentRevoked, SendingPolicy.CheckReply(MessageAuthor.Ai, contact, conversation, Received, Now));
        Assert.Null(SendingPolicy.CheckReply(MessageAuthor.Broker, contact, conversation, Received, Now));
    }

    [Fact]
    public void Message_that_arrives_in_the_same_second_of_the_refusal_is_answered()
    {
        var contact = Contact(ConsentStatus.Revoked, Now.AddMilliseconds(300));
        var conversation = Conversation(lastInboundAt: Now); // o WhatsApp corta os milésimos

        Assert.Null(SendingPolicy.CheckReply(
            MessageAuthor.Ai, contact, conversation, receivedAt: Now.AddMilliseconds(600), Now.AddSeconds(4)));
    }

    [Fact]
    public void Writing_again_after_the_refusal_allows_an_answer_but_is_not_consent()
    {
        var contact = Contact(ConsentStatus.Revoked, Now.AddDays(-2));
        var conversation = Conversation(lastInboundAt: Now.AddMinutes(-1));

        Assert.Null(SendingPolicy.CheckReply(MessageAuthor.Ai, contact, conversation, Received, Now));
        Assert.Equal(
            SendingRefusal.ConsentRevoked, SendingPolicy.CheckTemplate(MessageAuthor.Ai, contact, conversation));
    }

    [Theory]
    [InlineData(ConsentStatus.Unknown, SendingRefusal.ConsentMissing)]
    [InlineData(ConsentStatus.Granted, null)]
    [InlineData(ConsentStatus.Revoked, SendingRefusal.ConsentRevoked)]
    public void Starting_a_conversation_needs_consent(ConsentStatus consent, SendingRefusal? expected)
    {
        var contact = Contact(consent, Now.AddDays(-30));

        Assert.Equal(expected, SendingPolicy.CheckTemplate(MessageAuthor.Ai, contact, conversation: null));
        Assert.Equal(expected, SendingPolicy.CheckTemplate(MessageAuthor.Broker, contact, conversation: null));
    }

    private static Contact Contact(ConsentStatus consent = ConsentStatus.Unknown, DateTimeOffset consentAt = default)
    {
        var contact = Domain.Contacts.Contact.Create(Guid.NewGuid(), "Maria Exemplo", phone: null, source: null, Now);

        if (consent != ConsentStatus.Unknown)
        {
            contact.RegisterConsent(consent, "Teste", consentAt);
        }

        return contact;
    }

    private static Conversation Conversation(
        DateTimeOffset? lastInboundAt, ConversationControl control = ConversationControl.Ai)
    {
        var conversation = new Conversation { ContactId = Guid.NewGuid(), CreatedAt = Now };

        if (control == ConversationControl.Broker)
        {
            conversation.TakeOver();
        }
        else if (control == ConversationControl.WaitingBroker)
        {
            conversation.CallBroker(HandoffReason.RequestedHuman, "Teste", Now);
        }

        if (lastInboundAt is { } sentAt)
        {
            conversation.RegisterInbound(sentAt);
        }

        return conversation;
    }
}
