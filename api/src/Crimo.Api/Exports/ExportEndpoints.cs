using System.Security.Claims;
using Crimo.Api.Auth;
using Crimo.Application.Exports;
using Crimo.Domain.Contacts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Crimo.Api.Exports;

/// <summary>Os dados do corretor em arquivos para planilha (RF-025).</summary>
public static class ExportEndpoints
{
    /// <summary>As três primeiras são as que a importação de clientes recebe (RF-020).</summary>
    private static readonly string[] ContactHeader =
    [
        "Nome", "Telefone", "Origem", "Etapa", "Motivo da perda", "Aceite de mensagens", "Data do aceite ou da recusa",
        "Última mensagem", "Cadastrado em", "Código do cliente",
    ];

    private static readonly string[] HistoryHeader =
        ["Nome", "Telefone", "Data", "Tipo", "Quem", "Situação", "Texto", "Código do cliente"];

    public static void MapExportEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/exports");

        // O arquivo leva dados de todos os clientes e não pode ficar guardado no navegador nem no caminho.
        group.AddEndpointFilter((context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return next(context);
        });

        group.MapGet("/contacts", ExportContacts);
        group.MapGet("/history", ExportHistory);
    }

    private static PushStreamHttpResult ExportContacts(
        ClaimsPrincipal user, IExportRepository exports, CancellationToken cancellationToken) =>
        CsvFile.Create(
            "clientes.csv",
            ContactHeader,
            exports.StreamContactsAsync(user.GetBrokerId()).Select(ToRow),
            cancellationToken);

    private static PushStreamHttpResult ExportHistory(
        ClaimsPrincipal user, IExportRepository exports, CancellationToken cancellationToken) =>
        CsvFile.Create(
            "historico.csv",
            HistoryHeader,
            exports.StreamHistoryAsync(user.GetBrokerId()).Select(ToRow),
            cancellationToken);

    private static IReadOnlyList<string?> ToRow(Contact contact) =>
    [
        contact.Name,
        ExportTexts.OfPhone(contact.Phone),
        contact.Source,
        ExportTexts.Of(contact.Stage),
        contact.LostReason,
        ExportTexts.Of(contact.Consent),
        ExportTexts.Of(contact.ConsentRecordedAt),
        ExportTexts.Of(contact.LastMessageAt),
        ExportTexts.Of(contact.CreatedAt),
        contact.Id.ToString(),
    ];

    private static IReadOnlyList<string?> ToRow(HistoryItem item)
    {
        var (type, status, text) = HistoryTexts.Describe(item);

        return
        [
            item.ContactName,
            ExportTexts.OfPhone(item.ContactPhone),
            ExportTexts.Of(item.OccurredAt),
            type,
            HistoryTexts.OfAuthor(item.Author),
            status,
            text,
            item.ContactId.ToString(),
        ];
    }
}
