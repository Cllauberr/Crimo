using System.Text.Json;
using Crimo.Application.Jobs;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Crimo.Infrastructure.Jobs;

/// <summary>Executa um trabalho por vez, do mais antigo para o mais novo (RNF-002).</summary>
public partial class JobRunner(IServiceScopeFactory scopes, TimeProvider clock, ILogger<JobRunner> logger)
{
    /// <summary>Espera antes de cada nova tentativa. Depois da última, o trabalho desiste.</summary>
    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(2),
        TimeSpan.FromMinutes(5),
    ];

    /// <summary>Um serviço externo que não responde não pode segurar a fila.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    /// <summary>Devolve falso quando não há nada para fazer agora.</summary>
    public async Task<bool> RunNextAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CrimoDbContext>();

        // Tipo sem quem o faça fica esperando, em vez de falhar.
        var types = scope.ServiceProvider.GetServices<IJobHandler>().Select(handler => handler.Type).ToArray();

        // A trava dura até o fim: outro executor pula este trabalho, e uma queda do servidor o devolve à fila.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var found = await context.Jobs
            .FromSql($"""
                SELECT * FROM job
                WHERE status = 'Pending' AND run_at <= {clock.GetUtcNow()} AND type = ANY ({types})
                ORDER BY run_at, created_at
                LIMIT 1
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        if (found is not [var job])
        {
            return false;
        }

        await RunAsync(job, cancellationToken);
        await context.SaveChangesAsync(CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        return true;
    }

    private async Task RunAsync(Job job, CancellationToken cancellationToken)
    {
        if (job.Attempts <= RetryDelays.Length)
        {
            if (await TryAsync(job, (handler, payload, token) => handler.HandleAsync(payload, token), cancellationToken))
            {
                job.Status = JobStatus.Done;
                job.LastError = null;
                return;
            }

            job.Attempts++;

            if (job.Attempts <= RetryDelays.Length)
            {
                job.RunAt = clock.GetUtcNow() + RetryDelays[job.Attempts - 1];
                return;
            }
        }

        if (await TryAsync(job, (handler, payload, token) => handler.GiveUpAsync(payload, token), cancellationToken))
        {
            job.Status = JobStatus.Failed;
        }
        else
        {
            // Sem isto, o cliente ficaria sem resposta e o corretor não saberia.
            job.RunAt = clock.GetUtcNow() + RetryDelays[^1];
        }
    }

    /// <summary>O trabalho tem o próprio escopo: o que ele deixar pela metade não vai junto com a fila.</summary>
    private async Task<bool> TryAsync(
        Job job, Func<IJobHandler, JsonElement, CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(Timeout, clock);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetServices<IJobHandler>().Single(item => item.Type == job.Type);
            using var payload = JsonDocument.Parse(job.Payload);
            await action(handler, payload.RootElement, either.Token);
            return true;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Só o tipo do erro: a mensagem dele pode citar dados do cliente (RNF-010).
            job.LastError = exception.GetType().Name;
            LogFailure(logger, job.Type, job.Id, job.Attempts + 1, job.LastError, exception.StackTrace);
            return false;
        }
    }

    [LoggerMessage(LogLevel.Error, "O trabalho {Type} {JobId} falhou na tentativa {Attempt}: {Error}\n{StackTrace}")]
    private static partial void LogFailure(
        ILogger logger, string type, Guid jobId, int attempt, string error, string? stackTrace);
}
