namespace Crimo.Domain.Conversations;

/// <summary>Os avisos de entrega podem chegar fora de ordem, e um atrasado não faz a situação voltar.</summary>
public static class DeliveryProgress
{
    /// <summary>Situações que a nova substitui.</summary>
    public static IReadOnlyList<MessageStatus> ReplacedBy(MessageStatus status) => status switch
    {
        MessageStatus.Sent => [MessageStatus.Queued],
        MessageStatus.Delivered => [MessageStatus.Queued, MessageStatus.Sent],
        MessageStatus.Read => [MessageStatus.Queued, MessageStatus.Sent, MessageStatus.Delivered],
        MessageStatus.Failed => [MessageStatus.Queued, MessageStatus.Sent],
        _ => [],
    };
}
