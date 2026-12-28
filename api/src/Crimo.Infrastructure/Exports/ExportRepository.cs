using Crimo.Application.Exports;
using Crimo.Domain.Contacts;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Exports;

internal class ExportRepository(CrimoDbContext context) : IExportRepository
{
    public IAsyncEnumerable<Contact> StreamContactsAsync(Guid brokerId) =>
        context.Contacts
            .AsNoTracking()
            .Where(contact => contact.BrokerId == brokerId)
            .OrderByDescending(contact => contact.Id)
            .AsAsyncEnumerable();
}
