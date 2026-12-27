using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

public abstract record ConfirmFactResult
{
    public sealed record Saved(ContactFact Fact) : ConfirmFactResult;

    public sealed record NotFound : ConfirmFactResult;

    /// <summary>Outro valor já tomou o lugar deste fato.</summary>
    public sealed record Superseded : ConfirmFactResult;
}
