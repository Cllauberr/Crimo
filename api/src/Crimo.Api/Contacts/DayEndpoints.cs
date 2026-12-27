using System.Security.Claims;
using Crimo.Api.Auth;
using Crimo.Application.Contacts;
using Crimo.Application.Conversations;
using Crimo.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Crimo.Api.Contacts;

public record DayActionResponse(ContactResponse Contact, NextActionResponse Action, bool IsOverdue);

public record DayHandoffResponse(ContactResponse Contact, HandoffResponse Handoff);

/// <summary>Lista do dia (RF-018).</summary>
public record DayResponse(
    DateOnly Date, IReadOnlyList<DayHandoffResponse> Handoffs, IReadOnlyList<DayActionResponse> Actions);

public static class DayEndpoints
{
    public static void MapDayEndpoints(this IEndpointRouteBuilder routes) => routes.MapGet("/api/day", GetAsync);

    private static async Task<Ok<DayResponse>> GetAsync(
        ClaimsPrincipal user,
        IContactRepository contacts,
        IConversationRepository conversations,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var today = BrokerCalendar.DayOf(now);
        var due = await contacts.ListDueActionsAsync(user.GetBrokerId(), BrokerCalendar.EndOfToday(now), cancellationToken);

        var waiting = await conversations.ListOpenHandoffsAsync(user.GetBrokerId(), cancellationToken);

        return TypedResults.Ok(new DayResponse(
            today,
            [.. waiting.Select(item => new DayHandoffResponse(
                ContactResponse.From(item.Contact), HandoffResponse.From(item.Handoff)))],
            [.. due.Select(item => new DayActionResponse(
                ContactResponse.From(item.Contact),
                NextActionResponse.From(item.Action),
                IsOverdue: BrokerCalendar.DayOf(item.Action.DueAt) < today))]));
    }
}
