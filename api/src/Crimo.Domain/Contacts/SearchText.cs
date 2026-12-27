using System.Globalization;
using System.Text;

namespace Crimo.Domain.Contacts;

/// <summary>Texto sem acento e em minúsculas, para "joao" encontrar "João".</summary>
public static class SearchText
{
    public static string From(string text) =>
        string.Concat(text
            .Normalize(NormalizationForm.FormD)
            .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark))
        .ToLowerInvariant();
}
