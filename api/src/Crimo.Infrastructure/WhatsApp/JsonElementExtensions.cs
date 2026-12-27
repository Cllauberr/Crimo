using System.Text.Json;

namespace Crimo.Infrastructure.WhatsApp;

/// <summary>Leitura tolerante: campo ausente ou de outro tipo vira vazio, em vez de erro.</summary>
internal static class JsonElementExtensions
{
    public static JsonElement Child(this JsonElement element, string name)
    {
        try
        {
            return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var child) ? child : default;
        }
        catch (InvalidOperationException)
        {
            // Há um nome de campo com caractere partido ao meio.
            return default;
        }
    }

    public static IEnumerable<JsonElement> Items(this JsonElement element, string name) =>
        element.Child(name) is { ValueKind: JsonValueKind.Array } list ? list.EnumerateArray() : [];

    public static string? Text(this JsonElement element, string name)
    {
        if (element.Child(name) is not { ValueKind: JsonValueKind.String } value)
        {
            return null;
        }

        try
        {
            // O PostgreSQL não grava o caractere nulo.
            var text = value.GetString()!.Replace("\0", string.Empty);
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch (InvalidOperationException)
        {
            // Texto com caractere partido ao meio.
            return null;
        }
    }
}
