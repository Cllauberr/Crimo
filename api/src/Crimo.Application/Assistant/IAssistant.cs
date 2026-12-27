namespace Crimo.Application.Assistant;

/// <summary>A IA que conversa com o cliente. Ela só propõe; quem decide se a proposta sai é o código (ADR-0004).</summary>
public interface IAssistant
{
    /// <summary>Modelo que responde. Fica gravado em cada consulta (RNF-015).</summary>
    string Model { get; }

    /// <summary>Muda a cada alteração das instruções dadas à IA.</summary>
    string PromptVersion { get; }

    Task<AssistantReply> ReplyAsync(AssistantRequest request, CancellationToken cancellationToken);
}
