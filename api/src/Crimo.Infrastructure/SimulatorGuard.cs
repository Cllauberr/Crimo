using Crimo.Application.Assistant;
using Crimo.Application.Conversations;
using Crimo.Application.Notifications;
using Crimo.Infrastructure.Assistant;
using Crimo.Infrastructure.Notifications;
using Crimo.Infrastructure.WhatsApp;
using Microsoft.Extensions.Hosting;

namespace Crimo.Infrastructure;

/// <summary>
/// Fora do desenvolvimento, os simuladores fariam de conta que responderam, e ninguém perceberia que o cliente
/// ficou sem resposta nem que o corretor ficou sem aviso. A API não inicia assim.
/// </summary>
internal class SimulatorGuard(
    IHostEnvironment environment, IAssistant assistant, IWhatsAppGateway whatsApp, IPushGateway push) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) =>
        !environment.IsDevelopment() && (assistant is SimulatedAssistant || whatsApp is SimulatedWhatsAppGateway || push is SimulatedPushGateway)
            ? throw new InvalidOperationException("O WhatsApp, a IA e os avisos ainda são simulados: a API só roda em desenvolvimento.")
            : Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
