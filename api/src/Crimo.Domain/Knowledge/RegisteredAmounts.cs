using System.Globalization;
using System.Text.RegularExpressions;

namespace Crimo.Domain.Knowledge;

/// <summary>
/// Confere se um texto só cita valores e porcentagens do cadastro (RN-001). Todo número que não seja claramente
/// data, hora, contagem ou medida é tratado como valor. Na dúvida, recusa: chamar o corretor sem precisar custa
/// menos que informar um preço inventado. Promessa de prazo, como "em 6 meses", não é conferida aqui.
/// </summary>
public static partial class RegisteredAmounts
{
    private const string Months =
        "janeiro|fevereiro|março|abril|maio|junho|julho|agosto|setembro|outubro|novembro|dezembro";

    private const string Countables =
        "quartos?|su[ií]tes?|banheiros?|vagas?|salas?|unidades?|opç[aã]o|opções|im[oó]vel|im[oó]veis|casas?"
        + "|apartamentos?|terrenos?|lotes?|andar|andares|pessoas?|dias|semanas|meses|anos|horas|minutos"
        + "|m²|m2|metros|km";

    public static bool CoverAllIn(string text, IReadOnlyCollection<Property> properties, IEnumerable<Faq> faqs)
    {
        var known = new HashSet<Amount>();

        foreach (var property in properties)
        {
            known.Add(new Amount(property.Price, IsPercentage: false));
            known.UnionWith(FindIn(WithoutPlainNumbers(property.Notes ?? string.Empty)));

            // "Loteamento 2000" e "Cohab 2" não são valores. Os outros nomes ficam: sem "casa", "1 casa" viraria um 1 solto.
            foreach (var label in new[] { property.Name, property.Neighborhood, property.Type }.Where(HasNumber))
            {
                text = Regex.Replace(text, $@"(?<!\w){Regex.Escape(label)}(?!\w)", " ", RegexOptions.IgnoreCase);
            }
        }

        foreach (var faq in faqs)
        {
            known.UnionWith(FindIn(WithoutPlainNumbers(faq.Question)));
            known.UnionWith(FindIn(WithoutPlainNumbers(faq.Answer)));
        }

        text = WithoutPlainNumbers(text);

        // Valor por extenso, como "noventa mil", não dá para conferir.
        return FindIn(text).All(known.Contains) && !SpelledAmount().IsMatch(Number().Replace(text, " "));
    }

    private static bool HasNumber(string label) => label.Any(char.IsAsciiDigit) || SpelledAmount().IsMatch(label);

    private static string WithoutPlainNumbers(string text) => PlainNumber().Replace(text, " ");

    private static IEnumerable<Amount> FindIn(string text) => Number().Matches(text).Select(match =>
    {
        var digits = string.Concat(match.Groups["whole"].Value.Where(char.IsAsciiDigit));
        var unit = match.Groups["unit"].Value.ToLowerInvariant();

        // Grande demais para um preço: nunca está no cadastro.
        return digits.Length > 12 || match.Groups["cents"].Length > 12
            ? new Amount(-1, IsPercentage: false)
            : new Amount(
                decimal.Parse($"{digits}.{match.Groups["cents"].Value}0", CultureInfo.InvariantCulture) * unit switch
                {
                    "" or "%" => 1,
                    "mil" or "k" => 1_000,
                    _ => 1_000_000,
                },
                IsPercentage: unit == "%");
    });

    /// <summary>Data, hora, item de lista, contagem ou medida, desde que sem "R$" na frente.</summary>
    [GeneratedRegex(
        $@"(?<!\$\s*|\d[.,]|\d\s)(\b\d{{1,2}}º?\s+de\s+({Months})(\s+de\s+\d{{4}})?|\b(0?[1-9]|[12]\d|3[01])/(0?[1-9]|1[0-2])(/\d{{2,4}})?"
        + $@"|\b\d{{1,2}}(:\d{{2}}|h(\d{{2}})?)|(?<=\bdia\s+)\d{{1,2}}|^\s*\d[.)](?=\s)"
        + $@"|\b(\d{{1,2}}\s+(ou|a)\s+)?\d{{1,4}}\s*({Countables})|\b1\s+(dia|semana|m[eê]s|ano|hora|minuto|metro))(?!\w)",
        RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex PlainNumber();

    /// <summary>Aceita ponto, vírgula ou espaço entre os milhares.</summary>
    [GeneratedRegex(
        @"(?<whole>\d{1,3}([.,\s]\d{3})+(?!\d)|\d+)([.,](?<cents>\d+))?(\s*(?<unit>%|(mil|k|mi|milh[aã]o|milh[oõ]es)\b))?(\s*reais\b)?",
        RegexOptions.IgnoreCase)]
    private static partial Regex Number();

    [GeneratedRegex(
        @"%|\b(dez|onze|doze|treze|quatorze|catorze|quinze|dezesseis|dezessete|dezoito|dezenove|vinte|trinta|quarenta"
        + @"|cinquenta|sessenta|setenta|oitenta|noventa|cem|cento|\w+(centos|zentos)|quinhentos|mil|milh[aã]o|milh[oõ]es|reais)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex SpelledAmount();

    private readonly record struct Amount(decimal Value, bool IsPercentage);
}
