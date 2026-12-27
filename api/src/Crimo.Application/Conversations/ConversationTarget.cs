using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

/// <summary>A conversa, o cliente e o número do corretor por onde ela acontece.</summary>
public record ConversationTarget(Contact Contact, Conversation Conversation, string? PhoneNumberId, bool IsAiEnabled);
