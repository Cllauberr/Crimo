namespace Crimo.Domain.Conversations;

/// <summary>Uma consulta à IA: com quais instruções e com quais dados do cadastro (RNF-015).</summary>
public record AiRun
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public required Guid ConversationId { get; init; }

    public required string Model { get; init; }

    public required string PromptVersion { get; init; }

    /// <summary>Imóveis e perguntas usados na resposta.</summary>
    public required IReadOnlyList<Guid> UsedSources { get; init; }

    public required AiRunOutcome Outcome { get; init; }

    public required int DurationMs { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
