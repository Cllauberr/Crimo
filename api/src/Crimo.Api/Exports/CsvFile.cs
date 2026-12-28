using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Crimo.Api.Exports;

/// <summary>Arquivo que o Excel em português abre direto: UTF-8 com BOM e ponto e vírgula entre as colunas.</summary>
public static class CsvFile
{
    private const int BufferSize = 16 * 1024;

    /// <summary>Inclui as formas largas, que o Excel também pode ler como fórmula.</summary>
    private const string FormulaStarts = "=+-@＝＋－＠";

    /// <summary>Envia as linhas conforme elas chegam do banco.</summary>
    public static PushStreamHttpResult Create(
        string fileName,
        IReadOnlyList<string> header,
        IAsyncEnumerable<IReadOnlyList<string?>> rows,
        CancellationToken cancellationToken) =>
        TypedResults.Stream(
            async stream =>
            {
                // Sem "using" de propósito: num erro, fechar o texto enviaria o começo do arquivo como se estivesse
                // certo. Assim, a resposta vira erro 500 ou, se já começou, é cortada, e o navegador acusa a falha.
                var writer = new StreamWriter(
                    stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), BufferSize, leaveOpen: true);
                await writer.WriteAsync(ToLine(header));

                await foreach (var row in rows.WithCancellation(cancellationToken))
                {
                    await writer.WriteAsync(ToLine(row));
                }

                await writer.FlushAsync(cancellationToken);
            },
            "text/csv; charset=utf-8",
            fileName);

    public static string ToLine(IEnumerable<string?> values) => $"{string.Join(';', values.Select(ToField))}\r\n";

    private static string ToField(string? value) =>
        $"\"{Protect(value ?? string.Empty).Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    /// <summary>
    /// Nome e mensagem são escritos pelo cliente: sem o apóstrofo, a planilha executaria um texto começado por "=".
    /// </summary>
    private static string Protect(string value)
    {
        var text = value.TrimStart();
        var isRisky = value.StartsWith('\t') || value.StartsWith('\r') || value.StartsWith('\n')
            || (text.Length > 0 && FormulaStarts.Contains(text[0]));

        return isRisky ? $"'{value}" : value;
    }
}
