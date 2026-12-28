using Crimo.Application.Spending;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Spending;

internal class SpendingRepository(CrimoDbContext context) : ISpendingRepository
{
    public Task<decimal> GetAsync(Guid brokerId, DateOnly day, CancellationToken cancellationToken) =>
        context.DailySpends
            .Where(spend => spend.BrokerId == brokerId && spend.Day == day)
            .Select(spend => spend.Amount)
            .SingleOrDefaultAsync(cancellationToken);

    public Task AddAsync(Guid brokerId, DateOnly day, decimal amount, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO daily_spend (broker_id, day, amount) VALUES ({brokerId}, {day}, {amount})
            ON CONFLICT (broker_id, day) DO UPDATE SET amount = daily_spend.amount + excluded.amount
            """,
            cancellationToken);
}
