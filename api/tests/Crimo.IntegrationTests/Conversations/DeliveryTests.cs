using System.Net;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Crimo.IntegrationTests.Conversations;

public class DeliveryTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("sent delivered read", MessageStatus.Read)]
    [InlineData("read delivered sent", MessageStatus.Read)]
    [InlineData("delivered played", MessageStatus.Read)]
    [InlineData("failed sent", MessageStatus.Failed)]
    [InlineData("delivered failed", MessageStatus.Delivered)]
    [InlineData("inventado", MessageStatus.Queued)]
    public async Task Late_notice_does_not_move_the_status_back(string notices, MessageStatus expected)
    {
        var externalId = await AddOutgoingAsync();
        using var client = factory.CreateClient();

        foreach (var notice in notices.Split(' '))
        {
            using var response = await SendStatusesAsync(client, new { id = externalId, status = notice });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        await using var context = TestDatabase.CreateContext();
        Assert.Equal(expected, (await context.Messages.SingleAsync(item => item.ExternalId == externalId, CancellationToken)).Status);
    }

    [Theory]
    [InlineData("sent")]
    [InlineData("delivered")]
    [InlineData("read")]
    [InlineData("failed")]
    public async Task Notice_never_changes_a_message_from_the_contact(string notice)
    {
        var externalId = await AddAsync(MessageAuthor.Contact, MessageStatus.Received);
        using var client = factory.CreateClient();

        using var response = await SendStatusesAsync(client, new { id = externalId, status = notice });

        await using var context = TestDatabase.CreateContext();
        Assert.Equal(MessageStatus.Received, (await context.Messages.SingleAsync(item => item.ExternalId == externalId, CancellationToken)).Status);
    }

    [Fact]
    public async Task Broken_or_unknown_notice_does_not_block_the_others()
    {
        var externalId = await AddOutgoingAsync();
        using var client = factory.CreateClient();

        using var response = await SendStatusesAsync(
            client, "nem objeto é", new { status = "sent" }, new { id = "desconhecida", status = "read" }, new { id = externalId, status = "sent" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var context = TestDatabase.CreateContext();
        Assert.Equal(MessageStatus.Sent, (await context.Messages.SingleAsync(item => item.ExternalId == externalId, CancellationToken)).Status);
    }

    private static Task<HttpResponseMessage> SendStatusesAsync(HttpClient client, params object[] statuses) =>
        WhatsAppEvents.SendAsync(client, new { field = "messages", value = new { statuses } });

    private Task<string> AddOutgoingAsync() => AddAsync(MessageAuthor.Ai, MessageStatus.Queued);

    private async Task<string> AddAsync(MessageAuthor author, MessageStatus status)
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        var now = DateTimeOffset.UtcNow;
        var contact = Contact.Create(broker.Id, "Maria Exemplo", phone: null, "WhatsApp", now);
        var conversation = new Conversation { ContactId = contact.Id, CreatedAt = now };
        var message = new Message
        {
            ConversationId = conversation.Id,
            Author = author,
            Type = MessageType.Text,
            Body = "Olá",
            ExternalId = WhatsAppEvents.NewId(),
            Status = status,
            SentAt = now,
            CreatedAt = now,
        };
        await using var context = TestDatabase.CreateContext();
        context.AddRange(contact, conversation, message);
        await context.SaveChangesAsync(CancellationToken);
        return message.ExternalId;
    }
}
