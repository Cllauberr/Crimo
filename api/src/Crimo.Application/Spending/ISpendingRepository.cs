namespace Crimo.Application.Spending;

public interface ISpendingRepository
{
    Task<decimal> GetAsync(Guid brokerId, DateOnly day, CancellationToken cancellationToken);

    /// <summary>Soma ao que o dia já tem e grava na hora.</summary>
    Task AddAsync(Guid brokerId, DateOnly day, decimal amount, CancellationToken cancellationToken);
}
