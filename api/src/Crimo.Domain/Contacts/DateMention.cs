using System.Globalization;
using System.Text.RegularExpressions;

namespace Crimo.Domain.Contacts;

/// <summary>
/// Procura uma data escrita em português, como "11 de março" ou "11/03". Serve para conferir em código que a data
/// foi mesmo proposta ao cliente, sem confiar só na IA (RN-006).
/// </summary>
public static partial class DateMention
{
    private static readonly string[] Months =
    [
        "janeiro", "fevereiro", "marco", "abril", "maio", "junho",
        "julho", "agosto", "setembro", "outubro", "novembro", "dezembro",
    ];

    /// <summary>Sem o ano no texto, vale o dia e o mês. Com outro ano, não é a mesma data.</summary>
    public static bool IsIn(string? text, DateOnly date) =>
        text is not null && Written().Matches(SearchText.From(text)).Any(match => IsSame(match, date));

    private static bool IsSame(Match match, DateOnly date)
    {
        var month = match.Groups["name"] is { Success: true } name
            ? Array.IndexOf(Months, name.Value) + 1
            : Number(match.Groups["month"]);
        var year = match.Groups["year"] is { Success: true } written ? Number(written) : date.Year;

        return Number(match.Groups["day"]) == date.Day
            && month == date.Month
            && (year < 100 ? year + 2000 : year) == date.Year;
    }

    private static int Number(Group group) => int.Parse(group.ValueSpan, CultureInfo.InvariantCulture);

    [GeneratedRegex(
        @"(?<![\d/])(?<day>[0-9]{1,2})(?:[º°o]? de (?<name>[a-z]+)(?: de (?<year>[0-9]{4})(?!\d))?|/(?<month>[0-9]{1,2})(?:/(?<year>[0-9]{4}|[0-9]{2}))?(?![\d/]))")]
    private static partial Regex Written();
}
