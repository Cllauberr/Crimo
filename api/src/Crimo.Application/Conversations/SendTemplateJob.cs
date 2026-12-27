namespace Crimo.Application.Conversations;

/// <summary>Enviar um modelo aprovado, já gravado como mensagem.</summary>
public record SendTemplateJob(Guid ConversationId, Guid MessageId)
{
    public const string Type = "SendTemplate";
}
