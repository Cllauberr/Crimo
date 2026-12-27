using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

public interface IConversationRepository
{
    /// <summary>
    /// Corretor que atende neste número do WhatsApp. Outro recebimento para ele espera até
    /// <see cref="CommitAsync"/>: dois eventos ao mesmo tempo não criam o cliente nem a mensagem em dobro.
    /// </summary>
    Task<Guid?> LockBrokerAsync(string phoneNumberId, CancellationToken cancellationToken);

    Task<bool> HasMessageAsync(string externalId, CancellationToken cancellationToken);

    Task<Contact?> FindContactByUserIdAsync(Guid brokerId, string userId, CancellationToken cancellationToken);

    Task<Contact?> FindContactByPhoneAsync(Guid brokerId, string phone, CancellationToken cancellationToken);

    /// <summary>Confira antes de quem é o cliente.</summary>
    Task<Conversation?> FindAsync(Guid contactId, CancellationToken cancellationToken);

    /// <summary>Da mais nova para a mais antiga, começando depois de <paramref name="after"/>.</summary>
    Task<IReadOnlyList<Message>> ListMessagesAsync(
        Guid contactId, Guid? after, int count, CancellationToken cancellationToken);

    /// <summary>
    /// Troca a situação de uma mensagem enviada, direto no banco, só se a atual estiver em
    /// <paramref name="replaced"/>. Assim, dois avisos ao mesmo tempo não se atropelam.
    /// </summary>
    Task UpdateStatusAsync(
        string externalId,
        MessageStatus status,
        IReadOnlyList<MessageStatus> replaced,
        CancellationToken cancellationToken);

    /// <summary>Confira antes de quem é o cliente.</summary>
    Task<Guid?> FindIdAsync(Guid contactId, CancellationToken cancellationToken);

    /// <summary>A conversa como está agora, só para leitura.</summary>
    Task<ConversationTarget?> FindTargetAsync(Guid conversationId, CancellationToken cancellationToken);

    /// <summary>
    /// Trava o corretor e o cliente até <see cref="CommitAsync"/>: nenhuma mensagem chega e ninguém muda o aceite
    /// ou o comando da conversa nesse meio-tempo.
    /// </summary>
    Task<ConversationTarget?> LockTargetAsync(Guid conversationId, CancellationToken cancellationToken);

    /// <summary>Trava o cliente e cria a conversa de quem nunca escreveu. Vazio se o cliente não existe mais.</summary>
    Task<ConversationTarget?> LockContactTargetAsync(
        Guid contactId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>
    /// Como <see cref="LockTargetAsync"/>, a partir de uma ação do cliente. Cria a conversa de quem nunca escreveu.
    /// </summary>
    Task<(ConversationTarget Target, NextAction Action)?> LockActionTargetAsync(
        Guid actionId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<Message?> FindMessageAsync(Guid messageId, CancellationToken cancellationToken);

    /// <summary>Modelos que o sistema enviou depois da última mensagem do cliente.</summary>
    Task<int> CountUnansweredTemplatesAsync(Guid conversationId, CancellationToken cancellationToken);

    /// <summary>
    /// As últimas mensagens, na ordem em que chegaram aqui. A hora do WhatsApp não serve para saber o que falta
    /// responder: uma mensagem pode chegar atrasada, depois da resposta.
    /// </summary>
    Task<IReadOnlyList<Message>> ListRecentAsync(Guid conversationId, int count, CancellationToken cancellationToken);

    /// <summary>Transferências abertas do corretor. Quem espera há mais tempo vem primeiro.</summary>
    Task<IReadOnlyList<WaitingContact>> ListOpenHandoffsAsync(Guid brokerId, CancellationToken cancellationToken);

    /// <summary>Confira antes de quem é a conversa.</summary>
    Task<Handoff?> FindOpenHandoffAsync(Guid conversationId, CancellationToken cancellationToken);

    Task MarkSentAsync(Guid messageId, string externalId, CancellationToken cancellationToken);

    /// <summary>Só muda o que ainda não saiu.</summary>
    Task MarkFailedAsync(Guid messageId, CancellationToken cancellationToken);

    /// <summary>Desiste das respostas da IA que ainda não saíram. Devolve quantas eram.</summary>
    Task<int> FailPendingRepliesAsync(Guid conversationId, CancellationToken cancellationToken);

    void Add(AiRun run);

    void Add(Handoff handoff);

    void Add(Contact contact);

    void Add(NextAction action);

    void Add(AuditEntry entry);

    void Add(Conversation conversation);

    void Add(Message message);

    Task SaveAsync(CancellationToken cancellationToken);

    Task CommitAsync(CancellationToken cancellationToken);
}
