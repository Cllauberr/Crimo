using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Crimo.Infrastructure.Jobs;

/// <summary>Segundo plano dentro da própria API (ADR-0002).</summary>
internal partial class JobWorker(JobRunner runner, TimeProvider clock, ILogger<JobWorker> logger) : BackgroundService
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan FailureDelay = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = IdleDelay;

            try
            {
                while (await runner.RunNextAsync(stoppingToken))
                {
                }
            }
            catch (Exception) when (stoppingToken.IsCancellationRequested)
            {
                // Desligando: o trabalho volta à fila. Se o erro saísse daqui, o .NET registraria a mensagem
                // dele, que pode citar dados do cliente (RNF-010).
                return;
            }
            catch (Exception exception)
            {
                // Banco fora do ar, por exemplo. O segundo plano espera e continua, em vez de parar de vez.
                LogFailure(logger, exception.GetType().Name);
                delay = FailureDelay;
            }

            await Task.Delay(delay, clock, stoppingToken);
        }
    }

    [LoggerMessage(LogLevel.Error, "A fila de trabalhos não pôde ser lida: {Error}")]
    private static partial void LogFailure(ILogger logger, string error);
}
