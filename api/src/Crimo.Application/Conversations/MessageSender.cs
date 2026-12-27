using Crimo.Application.Spending;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

/// <summary>Entrega ao WhatsApp uma mensagem já gravada. Quem chama confere antes se ela pode sair.</summary>
public class MessageSender(IConversationRepository conversations, IWhatsAppGateway whatsApp, SpendingService spending)
{
    public async Task SendAsync(ConversationTarget target, Message message, CancellationToken cancellationToken)
    {
        var phoneNumberId = target.PhoneNumberId
            ?? throw new InvalidOperationException("O corretor não tem número do WhatsApp.");
        var recipient = new WhatsAppRecipient(target.Contact.WhatsAppUserId, target.Contact.Phone);
        var externalId = message.TemplateName is { } templateName
            ? await whatsApp.SendTemplateAsync(phoneNumberId, recipient, templateName, cancellationToken)
            : await whatsApp.SendTextAsync(phoneNumberId, recipient, message.Body!, cancellationToken);

        // Já saiu: nem o desligamento do servidor pode impedir que isso fique registrado.
        await conversations.MarkSentAsync(message.Id, externalId, CancellationToken.None);
        await spending.RegisterMessageAsync(target.Contact.BrokerId);
    }
}
