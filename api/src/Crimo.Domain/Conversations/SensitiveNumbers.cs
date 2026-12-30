using System.Text;
using System.Text.RegularExpressions;
using Crimo.Domain.Contacts;

namespace Crimo.Domain.Conversations;

/// <summary>
/// Esconde números de documento, cartão e conta que o cliente escreveu. Os dígitos verificadores bastam para
/// reconhecer CPF, CNPJ e cartão; os outros números dependem do assunto citado por perto. Na dúvida, esconde, mas
/// valor, data, CEP e medida continuam no texto, porque a conversa depende deles.
/// </summary>
/// <remarks>O texto vem de fora: toda repetição tem limite ou não volta atrás, e o tempo de cada busca também.</remarks>
public static partial class SensitiveNumbers
{
    private const string Document = "[documento]";
    private const string Card = "[cartão]";
    private const string Account = "[conta]";

    private const int TimeoutMs = 2000;

    /// <summary>Até onde se procura o assunto de um número, em caracteres.</summary>
    private const int CharactersBefore = 60;
    private const int CharactersAfter = 25;
    private const int CharactersOfEarlierText = 200;

    /// <summary>De 8 dígitos em diante o número já não parece um valor da conversa.</summary>
    private const int AmountMaxDigits = 7;

    /// <summary>Texto copiado traz hífens especiais e marcas invisíveis.</summary>
    private const string Hyphen = @"\-/\p{Pd}\p{Cf}\u2212";
    private const string Mark = $".{Hyphen}";
    private const string Separator = $@"[\s{Mark}]{{1,3}}";
    private const string MaybeSeparator = $@"[\s{Mark}]{{0,3}}";

    private enum Topic
    {
        Document,
        Card,
        Account,
        Bank,
        Balance,
        Amount,
        Other,
    }

    /// <param name="text">O que será mostrado à IA.</param>
    /// <param name="earlierText">O que veio logo antes: há quem escreva "minha conta é" e mande o número depois.</param>
    public static string Mask(string text, string earlierText = "")
    {
        text = Replace(text, Cnpj(), IsCnpj, Document);
        text = Replace(text, CardNumber(), match => HasCardCheckDigit(DigitsOf(match.Value)), Card);
        text = Replace(text, Cpf(), match => IsCpf(match, text), Document);

        text = AnyNumber().Replace(text, match => MarkByTopic(match, text, earlierText) ?? match.Value);

        return FormattedRg().Replace(text, Document);
    }

    /// <summary>
    /// Um trecho recusado pode esconder o começo do número certo, como o ano antes de um cartão. Por isso a busca
    /// recomeça no caractere seguinte, e não depois do trecho.
    /// </summary>
    private static string Replace(string text, Regex pattern, Func<Match, bool> isSensitive, string mark)
    {
        var masked = new StringBuilder();
        var copied = 0;

        for (var match = pattern.Match(text); match.Success;)
        {
            var next = match.Index + 1;

            if (isSensitive(match))
            {
                next = match.Index + match.Length;
                masked.Append(text, copied, match.Index - copied).Append(mark);
                copied = next;
            }

            match = pattern.Match(text, next);
        }

        return masked.Append(text, copied, text.Length - copied).ToString();
    }

    private static bool IsCpf(Match match, string text)
    {
        var digits = DigitsOf(match.Value);

        return HasCheckDigits(digits, maxWeight: 11)
            || (FormattedCpf().IsMatch(match.Value) && !AmountUnit().IsMatch(After(match, text)));
    }

    /// <summary>Desde julho de 2026, o CNPJ também pode ter letras.</summary>
    private static bool IsCnpj(Match match)
    {
        var characters = string.Concat(match.Value.Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();

        return characters[..^2].Any(char.IsAsciiDigit)
            && (HasCheckDigits(characters, maxWeight: 9) || FormattedCnpj().IsMatch(match.Value));
    }

    /// <summary>Módulo 11 da Receita Federal. A letra vale o código ASCII menos 48, como o algarismo.</summary>
    private static bool HasCheckDigits(string characters, int maxWeight) =>
        characters[^2] == CheckDigit(characters[..^2], maxWeight)
        && characters[^1] == CheckDigit(characters[..^1], maxWeight);

    private static char CheckDigit(string characters, int maxWeight)
    {
        var sum = characters.Reverse().Select((character, index) => (character - '0') * ((index % (maxWeight - 1)) + 2)).Sum();
        var rest = sum % 11;
        return (char)('0' + (rest < 2 ? 0 : 11 - rest));
    }

    /// <summary>Algoritmo de Luhn.</summary>
    private static bool HasCardCheckDigit(string digits) =>
        digits.Reverse()
            .Select((digit, index) => (digit - '0') * (index % 2 == 0 ? 1 : 2))
            .Sum(value => value > 9 ? value - 9 : value) % 10 == 0;

    private static string? MarkByTopic(Match match, string text, string earlierText)
    {
        var length = DigitsOf(match.Value).Length;
        var hasCheckDigit = NumberWithCheckDigit().IsMatch(match.Value);
        var canBeAmount = !hasCheckDigit && length <= AmountMaxDigits && match.Value[0] != '0';
        var isPhone = IsPhone(match.Value);
        var after = After(match, text);

        if ((!hasCheckDigit && length <= 4)
            || DateOrPostalCode().IsMatch(match.Value)
            || (canBeAmount && (RoundAmount().IsMatch(match.Value) || AmountUnit().IsMatch(after))))
        {
            return null;
        }

        var topic = TopicsIn(text[Math.Max(0, match.Index - CharactersBefore)..match.Index]).LastOrDefault();

        if (topic is null && !isPhone)
        {
            topic = (canBeAmount ? null : TopicsIn(after).FirstOrDefault())
                ?? TopicsIn(earlierText[Math.Max(0, earlierText.Length - CharactersOfEarlierText)..]).LastOrDefault();
        }

        return topic switch
        {
            Topic.Document => Document,
            Topic.Account or Topic.Bank or Topic.Balance => Account,
            Topic.Card => Card,
            _ => null,
        };

        // Um assunto que não combina com o número não pode encobrir outro que combina: em "o saldo da conta 12345-6",
        // o número é da conta, e não o saldo.
        IEnumerable<Topic?> TopicsIn(string excerpt) =>
            TopicWord().Matches(excerpt)
                .Select(word => (Topic?)Enum.GetValues<Topic>().First(name => word.Groups[name.ToString()].Success))
                .Select(name => name == Topic.Balance && canBeAmount ? Topic.Amount : name)
                .Where(name => name switch
                {
                    Topic.Card => length >= 12,
                    Topic.Bank => hasCheckDigit,
                    Topic.Amount => canBeAmount,
                    Topic.Other => !hasCheckDigit && (canBeAmount || isPhone || length == 8),
                    _ => true,
                });
    }

    private static bool IsPhone(string number) =>
        PhoneNumber.TryParse(number, out _) || PhoneWithoutAreaCode().IsMatch(number);

    private static string After(Match match, string text)
    {
        var end = match.Index + match.Length;
        return text[end..Math.Min(text.Length, end + CharactersAfter)];
    }

    private static string DigitsOf(string text) => string.Concat(text.Where(char.IsAsciiDigit));

    [GeneratedRegex(
        $@"(?<![0-9+])[0-9]{{3}}{MaybeSeparator}[0-9]{{3}}{MaybeSeparator}[0-9]{{3}}{MaybeSeparator}[0-9]{{2}}(?![0-9])",
        RegexOptions.None, TimeoutMs)]
    private static partial Regex Cpf();

    /// <summary>Tem cara de CPF, mesmo com um dígito trocado.</summary>
    [GeneratedRegex(
        $@"\A(?:[0-9]{{3}}{Separator}[0-9]{{3}}{Separator}[0-9]{{3}}{Separator}[0-9]{{2}}|[0-9]{{9}}[{Mark}][0-9]{{2}})\z",
        RegexOptions.None, TimeoutMs)]
    private static partial Regex FormattedCpf();

    /// <summary>O RG muda de estado para estado; este é o único formato que se reconhece sem a palavra por perto.</summary>
    [GeneratedRegex(@"(?<![0-9.+])[0-9]{2}\.[0-9]{3}\.[0-9]{3}-[0-9xX](?![0-9])", RegexOptions.None, TimeoutMs)]
    private static partial Regex FormattedRg();

    [GeneratedRegex(
        $@"(?<![0-9+])[0-9]{{2}}{MaybeSeparator}[0-9]{{3}}{MaybeSeparator}[0-9]{{3}}{MaybeSeparator}[0-9]{{4}}{MaybeSeparator}[0-9]{{2}}(?![0-9])"
        + @"|(?<![0-9A-Za-z+])[0-9A-Za-z]{2}\.?[0-9A-Za-z]{3}\.?[0-9A-Za-z]{3}/?[0-9A-Za-z]{4}-?[0-9]{2}(?![0-9A-Za-z])",
        RegexOptions.None, TimeoutMs)]
    private static partial Regex Cnpj();

    [GeneratedRegex(
        $@"\A[0-9A-Za-z]{{2}}{Separator}[0-9A-Za-z]{{3}}{Separator}[0-9A-Za-z]{{3}}\s?/\s?[0-9A-Za-z]{{4}}{Separator}[0-9]{{2}}\z",
        RegexOptions.None, TimeoutMs)]
    private static partial Regex FormattedCnpj();

    /// <summary>
    /// Só nos agrupamentos impressos nos cartões: em qualquer outro, uma lista de preços passaria por cartão. Com 13
    /// dígitos, só os que começam com 4, para não confundir com o telefone que começa com 55.
    /// </summary>
    [GeneratedRegex(
        $@"(?<![0-9+])(?:[0-9]{{4}}(?:{MaybeSeparator}[0-9]{{4}}){{3}}|3[0-9]{{3}}{MaybeSeparator}[0-9]{{6}}{MaybeSeparator}[0-9]{{4,5}}"
        + @"|4[0-9]{12}|[0-9]{14,19})(?![0-9])",
        RegexOptions.None, TimeoutMs)]
    private static partial Regex CardNumber();

    /// <summary>Espaço só une grupos de documento e de cartão: em "conta 12345-6 3 quartos", o 3 é outro número.</summary>
    [GeneratedRegex(
        $@"(?<![0-9+]|\$\s{{0,3}})(?:[0-9]{{4}}(?:{Separator}[0-9]{{4}}){{3}}(?![0-9])"
        + $@"|[0-9]{{2,3}}(?:{Separator}[0-9]{{3}}){{2,3}}(?:[{Mark}]?[0-9]{{1,2}})?(?![0-9])"
        + $@"|[0-9]+(?:[{Mark}][0-9]+)*)(?:[{Mark}]?[xX]\b)?",
        RegexOptions.None, TimeoutMs)]
    private static partial Regex AnyNumber();

    [GeneratedRegex($@"\A(?:[0-9.\s]{{3,}}(?:[{Hyphen}][0-9]|[{Mark}]?[xX])|[0-9.\s]{{5,}}[{Hyphen}][0-9]{{2}})\z", RegexOptions.None, TimeoutMs)]
    private static partial Regex NumberWithCheckDigit();

    [GeneratedRegex(
        @"\A(?:[0-9]{1,2}[/.\-][0-9]{1,2}[/.\-](?:[0-9]{2}|[0-9]{4})|[0-9]{4}-[0-9]{2}-[0-9]{2}|[0-9]{2}\.?[0-9]{3}-[0-9]{3})\z",
        RegexOptions.None, TimeoutMs)]
    private static partial Regex DateOrPostalCode();

    [GeneratedRegex(@"\A(?:[0-9]{1,3}(?:[.\s][0-9]{3})+|[0-9]+00)\z", RegexOptions.None, TimeoutMs)]
    private static partial Regex RoundAmount();

    [GeneratedRegex(
        @"\A(?:,[0-9]{1,2}(?![0-9])|\s{0,3}(?:%|(?:mil|mi|milh[aã]o|milh[oõ]es|k|reais|real|contos?|m2|m²|metros|km|h|ha|hectares)(?!\w)))",
        RegexOptions.IgnoreCase, TimeoutMs)]
    private static partial Regex AmountUnit();

    [GeneratedRegex(@"\A(?:9[0-9]{4}-?[0-9]{4}|[0-9]{4}-[0-9]{4})\z", RegexOptions.None, TimeoutMs)]
    private static partial Regex PhoneWithoutAreaCode();

    [GeneratedRegex(
        @"\b(?:(?<Balance>(?:saldo|tenho|tem|tinha|caiu|guardei|guardado|juntei)\s(?:da|na|em)\s(?:minha\s)?(?:conta|poupan[cç]a))"
        + @"|(?<Document>cpf|cnpj|rg|cnh|pis|nis|identidade|documentos?|t[ií]tulo de eleitor)"
        + @"|(?<Card>cart[aã]o|cart[oõ]es)"
        + @"|(?<Account>(?<!\b(?:fa[cç]o|fiz|fazer|fazendo)\s(?:as\s)?|\bpor\s(?=conta\s(?:pr[oó]pria|disso|disto)\b))contas?(?:\ssal[aá]rio)?|dados\sbanc[aá]rios|c/c|cc|poupan[cç]a|ag[eê]ncia|ag)"
        + @"|(?<Bank>banco|bradesco|ita[uú]|nubank|santander|caixa|inter|bb)"
        + @"|(?<Amount>renda|ganh\w{1,5}|entrada|valor|valores|pre[cç]o|sal[aá]rio|parcelas?|saldo|fgts|tenho|tiro|recebo|custa|pago|paguei|caiu)"
        + @"|(?<Other>tel|telefone|fone|cel|celular|zap|whats|whatsapp|lig[aou]\w{0,3}|cham[ae]\w{0,3}|cep|nasc\w{0,8}|protocolo))\b",
        RegexOptions.IgnoreCase, TimeoutMs)]
    private static partial Regex TopicWord();
}
