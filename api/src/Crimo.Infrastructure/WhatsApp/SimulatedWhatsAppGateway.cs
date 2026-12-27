using Crimo.Application.Conversations;

namespace Crimo.Infrastructure.WhatsApp;

/// <summary>Faz de conta que enviou. Nenhuma mensagem sai do computador (D-24).</summary>
internal class SimulatedWhatsAppGateway : IWhatsAppGateway
{
    private static readonly MessageTemplate[] Templates =
    [
        new(
            MessageTemplate.FollowUp,
            "Olá! Aqui é o assistente virtual do corretor. Podemos continuar nossa conversa sobre imóveis? "
            + "Se não quiser mais receber mensagens, é só avisar."),
        new(
            MessageTemplate.Reactivation,
            "Olá! Aqui é o assistente virtual do corretor. Há um tempo conversamos sobre imóveis. Você ainda está "
            + "procurando? Se não quiser mais receber mensagens, é só avisar."),
    ];

    public Task<IReadOnlyList<MessageTemplate>> ListApprovedTemplatesAsync(
        string phoneNumberId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<MessageTemplate>>(Templates);

    public Task<string> SendTemplateAsync(
        string phoneNumberId, WhatsAppRecipient recipient, string templateName, CancellationToken cancellationToken) =>
        SendTextAsync(phoneNumberId, recipient, templateName, cancellationToken);

    public Task<string> SendTextAsync(
        string phoneNumberId, WhatsAppRecipient recipient, string text, CancellationToken cancellationToken) =>
        Task.FromResult($"wamid.simulado.{Guid.NewGuid():N}");
}
