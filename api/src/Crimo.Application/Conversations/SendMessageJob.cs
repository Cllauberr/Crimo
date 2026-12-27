namespace Crimo.Application.Conversations;

/// <summary>Enviar uma mensagem escrita pelo corretor.</summary>
public record SendMessageJob(Guid ConversationId, Guid MessageId)
{
    public const string Type = "SendMessage";
}
