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

    /// <summary>Modelos que a Meta já aprovou para este número. Quem sabe disso é o WhatsApp: guardar aqui envelheceria.</summary>
    Task<IReadOnlyList<MessageTemplate>> ListApprovedTemplatesAsync(
        string phoneNumberId, CancellationToken cancellationToken);

    /// <summary>Como <see cref="SendTextAsync"/>, mas vale também fora da janela de 24 horas (RN-004).</summary>
    Task<string> SendTemplateAsync(
        string phoneNumberId, WhatsAppRecipient recipient, string templateName, CancellationToken cancellationToken);
}

/// <param name="Body">Texto que o cliente vai ler.</param>
public record MessageTemplate(string Name, string Body)
{
    /// <summary>Continua a conversa com quem aceitou ser chamado.</summary>
    public const string FollowUp = "retomar_conversa";

    /// <summary>Para o cliente antigo que o corretor escolheu retomar (RF-012).</summary>
    public const string Reactivation = "retomar_cliente_antigo";
}

/// <summary>Pelo menos um dos dois está preenchido (ADR-0008).</summary>
public record WhatsAppRecipient(string? UserId, string? Phone);
