using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

/// <summary>Entrega ao WhatsApp uma mensagem já gravada. Quem chama confere antes se ela pode sair.</summary>
public class MessageSender(IConversationRepository conversations, IWhatsAppGateway whatsApp)
{
    public async Task SendAsync(ConversationTarget target, Message message, CancellationToken cancellationToken)
    {
        var externalId = await whatsApp.SendTextAsync(
            target.PhoneNumberId ?? throw new InvalidOperationException("O corretor não tem número do WhatsApp."),
            new WhatsAppRecipient(target.Contact.WhatsAppUserId, target.Contact.Phone),
            message.Body!,
            cancellationToken);

        // Já saiu: nem o desligamento do servidor pode impedir que isso fique registrado.
        await conversations.MarkSentAsync(message.Id, externalId, CancellationToken.None);
    }
}
