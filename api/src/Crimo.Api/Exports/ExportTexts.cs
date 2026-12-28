using System.Globalization;
using Crimo.Domain;
using Crimo.Domain.Contacts;

namespace Crimo.Api.Exports;

/// <summary>Os valores do sistema em palavras, como na tela.</summary>
public static class ExportTexts
{
    private const string Brazil = "+55";

    public static string Of(Stage stage) => stage switch
    {
        Stage.New => "Novo",
        Stage.InService => "Em atendimento",
        Stage.Qualified => "Qualificado",
        Stage.Visit => "Visita",
        Stage.Negotiation => "Negociação",
        Stage.Won => "Venda concluída",
        Stage.Lost => "Perdido",
        _ => stage.ToString(),
    };

    public static string Of(ConsentStatus consent) => consent switch
    {
        ConsentStatus.Unknown => "Sem resposta",
        ConsentStatus.Granted => "Aceitou",
        ConsentStatus.Revoked => "Recusou",
        _ => consent.ToString(),
    };

    /// <summary>No horário do corretor, com segundos: é um formato que a planilha reconhece como data.</summary>
    public static string? Of(DateTimeOffset? moment) => moment is { } value
        ? BrokerCalendar.LocalTimeOf(value).ToString("dd'/'MM'/'yyyy HH':'mm':'ss", CultureInfo.InvariantCulture)
        : null;

    /// <summary>
    /// "+5588999990001" vira "(88) 99999-0001": o "+" pareceria fórmula, e só os dígitos virariam um número como
    /// 5,59E+12. O número de outro país fica inteiro, com o apóstrofo de <see cref="CsvFile"/>.
    /// </summary>
    public static string? OfPhone(string? phone) =>
        phone is not null && phone.StartsWith(Brazil, StringComparison.Ordinal)
            ? $"({phone[3..5]}) {phone[5..^4]}-{phone[^4..]}"
            : phone;
}
