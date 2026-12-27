using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

public record WaitingContact(Contact Contact, Handoff Handoff);
