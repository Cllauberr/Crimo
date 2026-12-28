using System.Text;

namespace Crimo.Api.Auth;

/// <summary>Lê uma linha tecla por tecla, sem mostrar nada na tela.</summary>
public static class HiddenInput
{
    /// <param name="readKey">Devolve a próxima tecla, sem escrevê-la na tela.</param>
    public static string ReadLine(Func<ConsoleKeyInfo> readKey)
    {
        var text = new StringBuilder();

        while (readKey() is var key && key.Key != ConsoleKey.Enter)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                text.Length = Math.Max(0, text.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                text.Append(key.KeyChar);
            }
        }

        return text.ToString();
    }
}
