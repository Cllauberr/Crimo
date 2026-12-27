using Crimo.Application.Conversations;
using Crimo.Domain.Audit;
using Crimo.Domain.Conversations;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Conversations;

internal class AiSettingsRepository(CrimoDbContext context) : IAiSettingsRepository
{
    public async Task<bool> IsEnabledAsync(Guid brokerId, CancellationToken cancellationToken) =>
        !await context.AiSettings.AnyAsync(
            settings => settings.BrokerId == brokerId && !settings.IsEnabled, cancellationToken);

    public async Task<AiSettings?> FindForUpdateAsync(Guid brokerId, CancellationToken cancellationToken)
    {
        await context.Database.BeginTransactionAsync(cancellationToken);

        // Trava o corretor, e não os ajustes, que podem ainda não existir.
        await context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM broker WHERE id = {brokerId} FOR NO KEY UPDATE", cancellationToken);
        return await context.AiSettings.SingleOrDefaultAsync(settings => settings.BrokerId == brokerId, cancellationToken);
    }

    public void Add(AiSettings settings) => context.AiSettings.Add(settings);

    public void Add(AuditEntry entry) => context.AuditEntries.Add(entry);

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        await context.SaveChangesAsync(cancellationToken);
        await context.Database.CommitTransactionAsync(cancellationToken);
    }
}
