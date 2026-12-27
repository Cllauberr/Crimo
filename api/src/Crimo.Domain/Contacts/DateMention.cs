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

    /// <summary>
    /// Sem o ano no texto, só vale a próxima vez que aquele dia acontece depois de hoje. Um ano escrito de um jeito
    /// que não se entende conta como outra data: na dúvida, quem decide é o corretor.
    /// </summary>
    public static bool IsIn(string? text, DateOnly date, DateOnly today)
    {
        if (text is null)
        {
            return false;
        }

        var searched = SearchText.From(text);
        return Written().Matches(searched).Any(match => IsSame(match, searched, date, today));
    }

    private static bool IsSame(Match match, string text, DateOnly date, DateOnly today)
    {
        var month = match.Groups["name"] is { Success: true } name
            ? Array.IndexOf(Months, name.Value) + 1
            : Number(match.Groups["month"]);

        if (Number(match.Groups["day"]) != date.Day || month != date.Month)
        {
            return false;
        }

        if (match.Groups["year"] is { Success: true } written)
        {
            var year = Number(written);
            return (year < 100 ? year + 2000 : year) == date.Year;
        }

        return date > today
            && date <= today.AddYears(1)
            && !LooseYear().IsMatch(text[(match.Index + match.Length)..])
            && !YearInWords().IsMatch(text)
            && (date.Year == today.Year + 1 || !NextYear().IsMatch(text))
            && FullYear().Matches(text).All(year => Number(year) == date.Year);
    }

    private static int Number(Capture written) => int.Parse(written.ValueSpan, CultureInfo.InvariantCulture);

    [GeneratedRegex(
        @"(?<![\d/])(?<day>[0-9]{1,2})(?:[º°o]? de (?<name>[a-z]+)(?: de (?<year>[0-9]{4}|[0-9]{2})(?!\d))?|/(?<month>[0-9]{1,2})(?:/(?<year>[0-9]{4}|[0-9]{2}))?(?![\d/]))")]
    private static partial Regex Written();

    /// <summary>Dois números logo depois da data, como em "11 de março/28", se não forem a hora.</summary>
    [GeneratedRegex(@"\A[\s,.'’/()\-]*(?:d[eo] )?'?[0-9]{2}(?![0-9]|\s*(?:h|:))")]
    private static partial Regex LooseYear();

    [GeneratedRegex(@"\b20[0-9]{2}\b")]
    private static partial Regex FullYear();

    [GeneratedRegex(@"\bdois mil\b|\bdaqui a [a-z0-9]+ anos?\b")]
    private static partial Regex YearInWords();

    [GeneratedRegex(@"\b(?:proximo|outro) ano\b|\bano (?:que vem|seguinte)\b")]
    private static partial Regex NextYear();
}
