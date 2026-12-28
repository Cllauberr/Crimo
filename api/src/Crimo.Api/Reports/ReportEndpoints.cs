using System.Security.Claims;
using Crimo.Api.Auth;
using Crimo.Application.Reports;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Crimo.Api.Reports;

public static class ReportEndpoints
{
    public static void MapReportEndpoints(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/api/reports/pilot", GetPilotAsync);

    private static async Task<Ok<PilotReport>> GetPilotAsync(
        ClaimsPrincipal user, IReportRepository reports, CancellationToken cancellationToken) =>
        TypedResults.Ok(await reports.GetPilotAsync(user.GetBrokerId(), cancellationToken));
}
