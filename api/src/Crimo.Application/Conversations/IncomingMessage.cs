using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

/// <summary>Mensagem do cliente, já sem o formato do WhatsApp. Pode vir sem telefone (ADR-0008).</summary>
public record IncomingMessage(
    string ExternalId,
    WhatsAppSender Sender,
    MessageType Type,
    string? Body,
    DateTimeOffset? SentAt);

/// <summary>Quem escreveu. Pelo menos um entre o identificador e o telefone está preenchido.</summary>
public record WhatsAppSender(string? UserId, PhoneNumber? Phone, string? Name);

/// <summary>Mensagens recebidas em um mesmo número de corretor.</summary>
public record IncomingBatch(string PhoneNumberId, IReadOnlyList<IncomingMessage> Messages);
