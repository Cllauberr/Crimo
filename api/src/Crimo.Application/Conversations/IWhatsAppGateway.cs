namespace Crimo.Application.Conversations;

/// <summary>Saída para o WhatsApp. O provedor real ainda não foi escolhido (ADR-0005).</summary>
public interface IWhatsAppGateway
{
    /// <summary>
    /// Entrega o texto ao WhatsApp e devolve o identificador da mensagem. Lança erro quando ele não a aceita.
    /// Só envia: quem chama confere antes se o envio é permitido.
    /// </summary>
    Task<string> SendTextAsync(
        string phoneNumberId, WhatsAppRecipient recipient, string text, CancellationToken cancellationToken);
}

/// <summary>Pelo menos um dos dois está preenchido (ADR-0008).</summary>
public record WhatsAppRecipient(string? UserId, string? Phone);
