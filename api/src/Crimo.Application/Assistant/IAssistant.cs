namespace Crimo.Application.Assistant;

/// <summary>A IA que conversa com o cliente. Ela só propõe; quem decide se a proposta sai é o código (ADR-0004).</summary>
public interface IAssistant
{
    Task<AssistantReply> ReplyAsync(AssistantRequest request, CancellationToken cancellationToken);
}
