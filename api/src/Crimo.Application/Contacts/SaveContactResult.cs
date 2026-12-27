using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

public abstract record SaveContactResult
{
    public sealed record Saved(Contact Contact) : SaveContactResult;

    public sealed record PhoneInUse(Guid ContactId) : SaveContactResult;

    public sealed record NotFound : SaveContactResult;
}
