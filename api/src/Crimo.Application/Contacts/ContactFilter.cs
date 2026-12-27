using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

public record ContactFilter(string? Search, Stage? Stage, Guid? After);

public record ContactPage(IReadOnlyList<Contact> Items, Guid? NextCursor);
