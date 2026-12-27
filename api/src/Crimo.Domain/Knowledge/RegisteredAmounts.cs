using System.Globalization;
using System.Text.RegularExpressions;

namespace Crimo.Domain.Knowledge;

/// <summary>
/// Confere se um texto só cita valores e porcentagens do cadastro (RN-001). Na dúvida, recusa: chamar o corretor
/// sem precisar custa menos que informar um preço inventado.
/// </summary>
public static partial class RegisteredAmounts
{
    /// <summary>Um número solto deste tamanho pode ser um preço sem o "R$".</summary>
    private const decimal SmallestBarePrice = 1000;

    public static bool CoverAllIn(string text, IEnumerable<Property> properties, IEnumerable<Faq> faqs)
    {
        var known = new HashSet<Amount>();

        foreach (var property in properties)
        {
            known.Add(new Amount(property.Price, IsPercentage: false));
            known.UnionWith(FindIn($"{property.Name} {property.Notes}"));
        }

        foreach (var faq in faqs)
        {
            known.UnionWith(FindIn($"{faq.Question} {faq.Answer}"));
        }

        // Valor por extenso, como "cem mil", não dá para conferir.
        return FindIn(text).All(known.Contains) && !SpelledAmount().IsMatch(Number().Replace(text, " "));
    }

    private static IEnumerable<Amount> FindIn(string text)
    {
        foreach (Match match in Number().Matches(text))
        {
            var digits = match.Groups["whole"].Value.Replace(".", string.Empty, StringComparison.Ordinal);
            var unit = match.Groups["unit"].Value.ToLowerInvariant();

            if (!decimal.TryParse(
                $"{digits}.{match.Groups["cents"].Value}0", NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            {
                yield return new Amount(-1, IsPercentage: false); // grande demais: nunca está no cadastro
                continue;
            }

            value *= unit switch
            {
                "mil" or "k" => 1_000,
                "" or "%" or "reais" or "real" => 1,
                _ => 1_000_000,
            };
            var isYear = unit.Length == 0 && !match.Groups["currency"].Success && digits == match.Groups["whole"].Value
                && value is >= 1900 and <= 2100;

            if (unit.Length > 0 || match.Groups["currency"].Success || (value >= SmallestBarePrice && !isYear))
            {
                yield return new Amount(value, IsPercentage: unit == "%");
            }
        }
    }

    [GeneratedRegex(
        @"(?<currency>R\$\s*)?(?<whole>\d{1,3}(\.\d{3})+|\d+)(,(?<cents>\d+))?(\s*(?<unit>%|(mil|k|milh[aã]o|milh[oõ]es|reais|real)\b))?",
        RegexOptions.IgnoreCase)]
    private static partial Regex Number();

    [GeneratedRegex(@"R\$|%|\b(mil|milh[aã]o|milh[oõ]es|reais|por cento)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SpelledAmount();

    private readonly record struct Amount(decimal Value, bool IsPercentage);
}
