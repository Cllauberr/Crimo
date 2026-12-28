using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Crimo.IntegrationTests.Exports;

/// <summary>Baixa um arquivo exportado e o lê como a planilha leria.</summary>
internal static partial class CsvReader
{
    /// <summary>As linhas, cada uma com os valores pelo nome da coluna.</summary>
    public static async Task<List<Dictionary<string, string>>> DownloadAsync(HttpClient client, string route)
    {
        using var response = await client.GetAsync(route, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        // Sem esta marca, o Excel troca os acentos.
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);

        var lines = Parse(new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes[3..]));
        return [.. lines.Skip(1).Select(line => lines[0].Zip(line).ToDictionary(pair => pair.First, pair => pair.Second))];
    }

    public static List<string[]> Parse(string text)
    {
        var lines = new List<string[]>();

        for (var position = 0; position < text.Length;)
        {
            var line = Line().Match(text, position);
            Assert.True(line.Success, $"Linha malformada na posição {position}.");
            lines.Add([.. line.Groups["value"].Captures.Select(value => value.Value.Replace("\"\"", "\""))]);
            position += line.Length;
        }

        Assert.All(lines, line => Assert.Equal(lines[0].Length, line.Length));
        return lines;
    }

    [GeneratedRegex("""\G"(?<value>([^"]|"")*)"(;"(?<value>([^"]|"")*)")*\r\n""", RegexOptions.ExplicitCapture)]
    private static partial Regex Line();
}
