using Crimo.Domain.Contacts;

namespace Crimo.Domain.Conversations;

/// <summary>
/// Diz se uma mensagem pode sair agora (RN-004, RN-005 e RN-008). Vazio quer dizer que pode.
/// Confira logo antes do envio: a situação muda enquanto a IA escreve.
/// </summary>
public static class SendingPolicy
{
    /// <summary>Texto livre, em resposta ao cliente. Não depende de aceite, porque foi ele quem escreveu.</summary>
    /// <param name="receivedAt">Quando a última mensagem do cliente chegou ao sistema.</param>
    public static SendingRefusal? CheckReply(
        MessageAuthor author, Contact contact, Conversation conversation, DateTimeOffset receivedAt, DateTimeOffset now)
    {
        return IsAiOutOfControl(author, conversation)
            ? SendingRefusal.AiNotInControl
            : CheckWindow(author, contact, conversation, receivedAt, now);
    }

    /// <summary>
    /// Resposta da IA que ficou por enviar. Enquanto se espera o corretor ela ainda vale, porque pode ser o próprio
    /// aviso de que ele foi chamado; depois que ele assume, não.
    /// </summary>
    public static SendingRefusal? CheckPendingReply(
        Contact contact, Conversation conversation, DateTimeOffset receivedAt, DateTimeOffset now) =>
        conversation.Control == ConversationControl.Broker
            ? SendingRefusal.AiNotInControl
            : CheckWindow(MessageAuthor.Ai, contact, conversation, receivedAt, now);

    private static SendingRefusal? CheckWindow(
        MessageAuthor author, Contact contact, Conversation conversation, DateTimeOffset receivedAt, DateTimeOffset now)
    {
        if (!conversation.IsWindowOpen(now))
        {
            return SendingRefusal.WindowClosed;
        }

        // O próprio pedido para parar abre a janela, mas a IA só volta a responder se o cliente escrever depois dele.
        // Vale a hora de chegada: a do WhatsApp vem só em segundos e pareceria anterior à recusa.
        var hasWrittenSinceRefusal = receivedAt > contact.ConsentRecordedAt;

        return author == MessageAuthor.Ai && contact.Consent == ConsentStatus.Revoked && !hasWrittenSinceRefusal
            ? SendingRefusal.ConsentRevoked
            : null;
    }

    /// <summary>Modelo aprovado, para iniciar ou retomar a conversa. Vale também para o corretor.</summary>
    /// <param name="conversation">Vazia para quem nunca escreveu.</param>
    public static SendingRefusal? CheckTemplate(MessageAuthor author, Contact contact, Conversation? conversation)
    {
        if (IsAiOutOfControl(author, conversation))
        {
            return SendingRefusal.AiNotInControl;
        }

        return contact.Consent switch
        {
            ConsentStatus.Granted => null,
            ConsentStatus.Revoked => SendingRefusal.ConsentRevoked,
            _ => SendingRefusal.ConsentMissing,
        };
    }

    private static bool IsAiOutOfControl(MessageAuthor author, Conversation? conversation) =>
        author == MessageAuthor.Ai && conversation is not (null or { Control: ConversationControl.Ai });
}
