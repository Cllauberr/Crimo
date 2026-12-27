using Crimo.Domain.Contacts;

namespace Crimo.Application.Reactivation;

/// <param name="MonthsWithoutContact">A partir de quantos meses sem conversa o cliente é antigo (RN-014).</param>
public record ReactivationRules(int MonthsWithoutContact)
{
    /// <summary>Hipótese da RN-014.</summary>
    public const int DefaultMonths = 6;

    public DateTimeOffset QuietSince(DateTimeOffset now) => now.AddMonths(-MonthsWithoutContact);
}

/// <summary>Vazio traz todos, menos quem recusou.</summary>
public record CandidateFilter(ConsentStatus? Consent, Guid? After);
