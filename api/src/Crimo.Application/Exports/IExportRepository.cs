using Crimo.Domain.Contacts;

namespace Crimo.Application.Exports;

/// <summary>
/// Tudo o que é do corretor, uma linha por vez: o arquivo pode ser grande e não deve caber inteiro na memória.
/// </summary>
public interface IExportRepository
{
    /// <summary>Do cadastro mais novo para o mais antigo.</summary>
    IAsyncEnumerable<Contact> StreamContactsAsync(Guid brokerId);

    /// <summary>Um cliente depois do outro, na mesma ordem, e cada um do mais antigo para o mais novo.</summary>
    IAsyncEnumerable<HistoryItem> StreamHistoryAsync(Guid brokerId);
}
