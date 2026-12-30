using Crimo.Domain.Contacts;
using Crimo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace Crimo.Api.Auth;

/// <summary>
/// Recusa a senha fácil de adivinhar. Desconta o que é previsível (nome, e-mail, palavra comum, sequência e repetição)
/// e confere quantas letras sobram, para uma frase longa não ser recusada só por ter uma palavra comum.
/// O Identity só chama este validador ao gravar uma senha nova, e não na entrada.
/// </summary>
public sealed class PredictablePasswordValidator : IPasswordValidator<Broker>
{
    public const string ErrorCode = "PredictablePassword";

    private const string Personal = "A senha é baseada no seu nome, no seu e-mail ou no nome do sistema.";
    private const string Common = "A senha é baseada em palavras muito usadas em senhas.";
    private const string Sequence = "A senha é baseada em uma sequência de números, de letras ou do teclado.";
    private const string Repetition = "A senha repete os mesmos caracteres.";
    private const string NoLetters = "A senha não tem letras.";
    private const string Advice = "Use uma frase com três ou mais palavras incomuns e sem ligação entre si; pode ter espaços.";

    private const int MinOtherLetters = 8;
    private const int MinDistinctCharacters = 5;
    private const int MinPersonalTermLength = 3;
    private const int MinRunLength = 3;
    private const int MinDigitSequence = 3;

    /// <summary>Com três, "certo" e "outrem" já teriam uma sequência do teclado, e muita senha sorteada também.</summary>
    private const int MinSequenceWithLetters = 4;

    private static readonly string[] SystemNames = ["crimo"];

    private static readonly string[] CommonWords = [.. CommonPasswordWords.All.Select(Fold)];

    private static readonly string[] Sequences = WithReversed(
        "012345678901234567890",
        "abcdefghijklmnopqrstuvwxyz",
        "qwertyuiop",
        "asdfghjklc",
        "zxcvbnm",
        "qweasdzxc",
        "qazwsxedcrfvtgbyhnujm",
        "1qaz2wsx3edc4rfv5tgb6yhn7ujm",
        "1q2w3e4r5t6y7u8i9o0p",
        "q1w2e3r4t5y6u7i8o9p0",
        "a1b2c3d4e5f6g7h8i9",
        "1a2b3c4d5e6f7g8h9i");

    public Task<IdentityResult> ValidateAsync(UserManager<Broker> manager, Broker user, string? password)
    {
        var reason = FindReason(password ?? string.Empty, user, manager.Options.Password.RequiredLength);

        return Task.FromResult(reason is null
            ? IdentityResult.Success
            : IdentityResult.Failed(new IdentityError { Code = ErrorCode, Description = $"{reason} {Advice}" }));
    }

    private static string? FindReason(string password, Broker broker, int minLength)
    {
        var text = Compact(password);

        if (!text.Any(char.IsLetter))
        {
            return NoLetters;
        }

        if (password.Distinct().Count() < MinDistinctCharacters || RepeatsShortPiece(text, minLength))
        {
            return Repetition;
        }

        return FindPredictableBase(text, GetPersonalTerms(broker));
    }

    private static string? FindPredictableBase(string text, string[] personalTerms)
    {
        var folded = Fold(text);
        var reasons = new HashSet<string>();
        var otherPieces = new HashSet<string>();
        var pieceStart = 0;
        var position = 0;

        while (position < text.Length)
        {
            var (length, reason) = FindLongestMatch(text, folded, position, personalTerms);

            if (length == 0 && char.IsLetter(text[position]))
            {
                position++;
                continue;
            }

            KeepPiece(text[pieceStart..position]);

            if (reason is not null)
            {
                reasons.Add(reason);
            }

            position += Math.Max(length, 1);
            pieceStart = position;
        }

        KeepPiece(text[pieceStart..]);

        return otherPieces.Sum(piece => piece.Length) >= MinOtherLetters
            ? null
            : new[] { Personal, Common, Sequence, Repetition }.FirstOrDefault(reasons.Contains);

        void KeepPiece(string piece)
        {
            if (piece.Length > 0 && !otherPieces.Add(piece) && piece.Length >= MinRunLength)
            {
                reasons.Add(Repetition);
            }
        }
    }

    private static (int Length, string? Reason) FindLongestMatch(
        string text, string folded, int position, string[] personalTerms)
    {
        (int Length, string? Reason)[] matches =
        [
            (LongestTermAt(folded, position, personalTerms), Personal),
            (LongestTermAt(folded, position, CommonWords), Common),
            (SequenceLengthAt(text, position), Sequence),
            (RunLengthAt(text, position), Repetition),
        ];
        var longest = matches.MaxBy(match => match.Length);
        return longest.Length == 0 ? (0, null) : longest;
    }

    private static int LongestTermAt(string folded, int position, string[] terms)
    {
        var longest = 0;

        foreach (var term in terms)
        {
            if (term.Length > longest && folded.AsSpan(position).StartsWith(term, StringComparison.Ordinal))
            {
                longest = term.Length;
            }
        }

        return longest;
    }

    private static int SequenceLengthAt(string text, int position)
    {
        var rest = text.AsSpan(position);
        var startsWithDigits = rest.Length >= MinDigitSequence && !rest[..MinDigitSequence].ContainsAnyExceptInRange('0', '9');
        var length = startsWithDigits ? MinDigitSequence : MinSequenceWithLetters;
        var longest = 0;

        foreach (var sequence in Sequences)
        {
            while (length <= rest.Length && sequence.AsSpan().Contains(rest[..length], StringComparison.Ordinal))
            {
                longest = length++;
            }
        }

        return longest;
    }

    private static int RunLengthAt(string text, int position)
    {
        var end = position + 1;

        while (end < text.Length && text[end] == text[position])
        {
            end++;
        }

        return end - position >= MinRunLength ? end - position : 0;
    }

    /// <summary>Um trecho menor que a senha mínima não vira senha boa por ser repetido, nem com enfeite nas pontas.</summary>
    private static bool RepeatsShortPiece(string text, int minLength)
    {
        var first = Array.FindIndex(text.ToCharArray(), char.IsLetter);
        var last = Array.FindLastIndex(text.ToCharArray(), char.IsLetter);
        return IsRepetition(text, minLength) || IsRepetition(text[first..(last + 1)], minLength);
    }

    private static bool IsRepetition(string text, int minLength)
    {
        for (var period = 1; period < minLength && period * 2 <= text.Length; period++)
        {
            if (text.AsSpan(period).SequenceEqual(text.AsSpan(0, text.Length - period)))
            {
                return true;
            }
        }

        return false;
    }

    private static string[] GetPersonalTerms(Broker broker)
    {
        var email = broker.Email ?? string.Empty;
        // O e-mail inteiro e a parte antes do @ entram também sem dividir, porque podem ter números e pedaços curtos.
        string[] terms = [email, email.Split('@')[0], .. SplitWords(broker.Name), .. SplitWords(email), .. SystemNames];

        return [.. terms
            .Select(term => Fold(Compact(term)))
            .Where(term => term.Length >= MinPersonalTermLength)
            .Distinct()];
    }

    private static string[] SplitWords(string text) =>
        string.Concat(text.Select(character => char.IsLetter(character) || char.IsSurrogate(character) ? character : ' '))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Sem acento, maiúscula nem separador, para "S-e-n-h-a" ser igual a "senha".</summary>
    private static string Compact(string text)
    {
        // Metade de um emoji, que sobra ao apagar no terminal, faria a retirada dos acentos lançar exceção.
        var valid = string.Concat(text.EnumerateRunes());
        return string.Concat(SearchText.From(valid).Where(character =>
            char.IsLetterOrDigit(character) || ReplaceSymbol(character) != character));
    }

    private static string Fold(string text) => string.Concat(text.Select(ReplaceSymbol));

    /// <summary>Desfaz a troca de letra por número ou símbolo. O "l" vira "i" porque o 1 serve para os dois.</summary>
    private static char ReplaceSymbol(char character) => character switch
    {
        '0' => 'o',
        '1' or '!' or '|' or 'l' => 'i',
        '3' => 'e',
        '4' or '@' => 'a',
        '5' or '$' => 's',
        '7' => 't',
        '8' => 'b',
        '9' => 'g',
        _ => character,
    };

    private static string[] WithReversed(params string[] sequences) =>
        [.. sequences, .. sequences.Select(sequence => string.Concat(sequence.Reverse()))];
}
