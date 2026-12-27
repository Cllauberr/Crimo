using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

public record DueAction(Contact Contact, NextAction Action);
