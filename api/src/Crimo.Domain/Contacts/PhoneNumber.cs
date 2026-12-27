using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Crimo.Domain.Contacts;

/// <summary>
/// Telefone no formato internacional (E.164), que identifica o cliente (RN-003).
/// O mesmo número escrito de jeitos diferentes vira sempre o mesmo valor.
/// </summary>
public sealed partial record PhoneNumber
{
    private const string Brazil = "55";

    private PhoneNumber(string value) => Value = value;

    public string Value { get; }

    public static bool TryParse(string? text, [NotNullWhen(true)] out PhoneNumber? phone)
    {
        phone = null;
        var trimmed = text?.Trim() ?? string.Empty;

        if (!AllowedCharacters().IsMatch(trimmed))
        {
            return false;
        }

        var digits = string.Concat(trimmed.Where(char.IsAsciiDigit));
        var isInternational = trimmed.StartsWith('+');

        if (isInternational && !digits.StartsWith(Brazil, StringComparison.Ordinal))
        {
            phone = ForeignNumber().IsMatch(digits) ? new PhoneNumber($"+{digits}") : null;
            return phone is not null;
        }

        var national = ToNationalNumber(digits, isInternational);

        // O WhatsApp ainda identifica celulares antigos sem o nono dígito.
        if (MobileWithoutNinthDigit().IsMatch(national))
        {
            national = $"{national[..2]}9{national[2..]}";
        }

        phone = BrazilianNumber().IsMatch(national) ? new PhoneNumber($"+{Brazil}{national}") : null;
        return phone is not null;
    }

    public override string ToString() => Value;

    private static string ToNationalNumber(string digits, bool isInternational)
    {
        // Sem o "+", só o tamanho separa o código do país do DDD 55, no Rio Grande do Sul.
        if (isInternational || (digits.Length is 12 or 13 && digits.StartsWith(Brazil, StringComparison.Ordinal)))
        {
            return digits[Brazil.Length..];
        }

        return digits.StartsWith('0') ? digits[1..] : digits;
    }

    [GeneratedRegex(@"\A\+?[0-9 ().\-]+\z")]
    private static partial Regex AllowedCharacters();

    [GeneratedRegex(@"\A[1-9][0-9]{7,14}\z")]
    private static partial Regex ForeignNumber();

    [GeneratedRegex(@"\A[1-9]{2}[6-9][0-9]{7}\z")]
    private static partial Regex MobileWithoutNinthDigit();

    [GeneratedRegex(@"\A[1-9]{2}(9[0-9]{8}|[2-5][0-9]{7})\z")]
    private static partial Regex BrazilianNumber();
}
