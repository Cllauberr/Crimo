namespace Crimo.Application.Conversations;

/// <summary>Responder a uma mensagem recebida. Um por mensagem: a que chega durante a resposta não fica esquecida.</summary>
public record AnswerConversationJob(Guid ConversationId, Guid MessageId)
{
    public const string Type = "AnswerConversation";
}
