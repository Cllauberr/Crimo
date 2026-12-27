using System.Security.Claims;
using Crimo.Api.Auth;
using Crimo.Application.Contacts;
using Crimo.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Crimo.Api.Contacts;

public record DayActionResponse(ContactResponse Contact, NextActionResponse Action, bool IsOverdue);

/// <summary>Lista do dia (RF-018). As transferências ficam vazias até existirem conversas.</summary>
public record DayResponse(DateOnly Date, IReadOnlyList<object> Handoffs, IReadOnlyList<DayActionResponse> Actions);

public static class DayEndpoints
{
    public static void MapDayEndpoints(this IEndpointRouteBuilder routes) => routes.MapGet("/api/day", GetAsync);

    private static async Task<Ok<DayResponse>> GetAsync(
        ClaimsPrincipal user, IContactRepository contacts, TimeProvider clock, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var today = BrokerCalendar.DayOf(now);
        var due = await contacts.ListDueActionsAsync(user.GetBrokerId(), BrokerCalendar.EndOfToday(now), cancellationToken);

        return TypedResults.Ok(new DayResponse(today, [], [.. due.Select(item => new DayActionResponse(
            ContactResponse.From(item.Contact),
            NextActionResponse.From(item.Action),
            IsOverdue: BrokerCalendar.DayOf(item.Action.DueAt) < today))]));
    }
}
