namespace Crimo.Application.Exports;

/// <summary>Algo que aconteceu com um cliente. O que cada campo guarda depende de <see cref="Kind"/>.</summary>
/// <param name="Type">
/// O tipo da mensagem ou da ação, o dado da ficha ou, na mudança de etapa, a etapa anterior.
/// </param>
/// <param name="Status">A situação ou, na mudança de etapa, a etapa nova.</param>
/// <param name="Author">Vazio quando não há registro de quem fez.</param>
/// <param name="DueAt">Só nas ações: para quando foram marcadas.</param>
public record HistoryItem(
    Guid ContactId,
    string? ContactName,
    string? ContactPhone,
    DateTimeOffset OccurredAt,
    string Kind,
    string? Type,
    string? Status,
    string? Author,
    string? Text,
    DateTimeOffset? DueAt)
{
    public const string Message = "Message";
    public const string Handoff = "Handoff";
    public const string Fact = "Fact";
    public const string Consent = "Consent";
    public const string StageChange = "StageChange";
    public const string NextAction = "NextAction";
}
