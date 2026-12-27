using Crimo.Application.Conversations;
using Crimo.Domain.Contacts;

namespace Crimo.Application.Reactivation;

/// <param name="LastTopic">O que ele procurava. Vazio quando nada foi registrado.</param>
/// <param name="Obstacle">Por que não dá para enviar, em palavras para o corretor. Vazio quando dá.</param>
public record Candidate(Contact Contact, string? LastTopic, string? Obstacle);

public record CandidatePage(IReadOnlyList<Candidate> Items, Guid? NextCursor);

/// <summary>Clientes antigos que o corretor pode retomar (RF-012).</summary>
public class ReactivationService(IReactivationRepository repository, ReactivationRules rules, TimeProvider clock)
{
    private static readonly FactKind[] TopicKinds = [FactKind.Interest, FactKind.PropertyType, FactKind.Region];

    public async Task<CandidatePage> ListCandidatesAsync(
        Guid brokerId, CandidateFilter filter, int limit, CancellationToken cancellationToken)
    {
        var quietSince = clock.GetUtcNow().AddMonths(-rules.MonthsWithoutContact);

        // Um a mais que o pedido mostra se existe outra página.
        var found = await repository.ListAsync(brokerId, quietSince, filter, limit + 1, cancellationToken);
        var items = found.Take(limit).Select(ToCandidate).ToList();

        return new CandidatePage(items, found.Count > limit ? items[^1].Contact.Id : null);
    }

    private static Candidate ToCandidate(OldContact item) => new(
        item.Target.Contact,
        DescribeTopic(item.Facts),
        TemplateService.FindObstacle(item.Target, MessageTemplate.Reactivation, item.UnansweredTemplates));

    private static string? DescribeTopic(IReadOnlyList<ContactFact> facts)
    {
        // O valor que espera a decisão do corretor não entra: vale o confirmado.
        var values = TopicKinds
            .Select(kind => facts.FirstOrDefault(fact => fact.Kind == kind && fact.Status != FactStatus.Conflict)?.Value)
            .OfType<string>()
            .ToList();

        return values.Count == 0 ? null : string.Join(", ", values);
    }
}
