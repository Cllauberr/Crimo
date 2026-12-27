using Crimo.Application.Conversations;

namespace Crimo.Infrastructure.WhatsApp;

/// <summary>Faz de conta que enviou. Nenhuma mensagem sai do computador (D-24).</summary>
internal class SimulatedWhatsAppGateway : IWhatsAppGateway
{
    public Task<string> SendTextAsync(
        string phoneNumberId, WhatsAppRecipient recipient, string text, CancellationToken cancellationToken) =>
        Task.FromResult($"wamid.simulado.{Guid.NewGuid():N}");
}
