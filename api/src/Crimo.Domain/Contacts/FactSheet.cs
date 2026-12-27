namespace Crimo.Domain.Contacts;

/// <summary>Os fatos atuais de um cliente. O que o corretor confirmou só ele troca (RN-011).</summary>
/// <param name="current">Todos os que não foram substituídos.</param>
public class FactSheet(Guid contactId, IEnumerable<ContactFact> current)
{
    private readonly List<ContactFact> _current = [.. current];

    /// <summary>O cliente disse algo. Devolve o fato novo, ou nada quando ele já era conhecido.</summary>
    public ContactFact? Declare(FactKind kind, string value, Guid messageId, DateTimeOffset now)
    {
        value = TextLimit.Cut(value.Trim(), ContactFact.ValueMaxLength);
        var confirmed = Of(kind).SingleOrDefault(fact => fact.Status == FactStatus.Confirmed);

        if (Of(kind).Any(fact => fact != confirmed && IsSame(fact.Value, value)))
        {
            return null;
        }

        // Sai o declarado antes ou a divergência anterior.
        Supersede(Of(kind).Where(fact => fact != confirmed));

        return confirmed is not null && IsSame(confirmed.Value, value)
            ? null
            : Add(kind, value, messageId, confirmed is null ? FactStatus.Declared : FactStatus.Conflict, now);
    }

    /// <summary>
    /// O corretor confirma um fato, ou o corrige quando o valor é outro. Devolve nada quando o fato já tinha sido
    /// substituído.
    /// </summary>
    public ContactFact? Confirm(Guid factId, string value, DateTimeOffset now)
    {
        if (_current.SingleOrDefault(fact => fact.Id == factId) is not { } chosen)
        {
            return null;
        }

        value = value.Trim();
        Supersede(Of(chosen.Kind).Where(fact => fact != chosen));

        if (chosen.Value == value)
        {
            chosen.Status = FactStatus.Confirmed;
            return chosen;
        }

        Supersede([chosen]);
        return Add(chosen.Kind, value, messageId: null, FactStatus.Confirmed, now);
    }

    private static bool IsSame(string first, string second) => SearchText.From(first) == SearchText.From(second);

    private List<ContactFact> Of(FactKind kind) => [.. _current.Where(fact => fact.Kind == kind)];

    private void Supersede(IEnumerable<ContactFact> facts)
    {
        foreach (var fact in facts.ToList())
        {
            fact.Status = FactStatus.Superseded;
            _current.Remove(fact);
        }
    }

    private ContactFact Add(FactKind kind, string value, Guid? messageId, FactStatus status, DateTimeOffset now)
    {
        var fact = new ContactFact
        {
            ContactId = contactId,
            Kind = kind,
            Value = value,
            SourceMessageId = messageId,
            Status = status,
            CreatedAt = now,
        };
        _current.Add(fact);
        return fact;
    }
}
