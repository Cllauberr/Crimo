using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

/// <summary>Aviso do WhatsApp sobre uma mensagem que enviamos.</summary>
public record DeliveryUpdate(string ExternalId, MessageStatus Status);
