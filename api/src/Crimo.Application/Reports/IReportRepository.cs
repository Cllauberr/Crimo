namespace Crimo.Application.Reports;

public interface IReportRepository
{
    Task<PilotReport> GetPilotAsync(Guid brokerId, CancellationToken cancellationToken);
}
