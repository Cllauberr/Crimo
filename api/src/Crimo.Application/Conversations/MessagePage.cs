using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

public record MessagePage(IReadOnlyList<Message> Items, Guid? NextCursor);
