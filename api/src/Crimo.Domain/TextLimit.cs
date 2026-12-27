namespace Crimo.Domain;

public static class TextLimit
{
    /// <summary>Corta sem partir um emoji ao meio: o banco recusa metade de um.</summary>
    public static string Cut(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        return text[..(char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength)];
    }
}
