using Crimo.Application.Exports;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;

namespace Crimo.Api.Exports;

/// <summary>O histórico em palavras. Um valor novo, ainda sem tradução, sai com o nome do sistema.</summary>
public static class HistoryTexts
{
    public static (string Type, string? Status, string? Text) Describe(HistoryItem item) => item.Kind switch
    {
        HistoryItem.Message => ("Mensagem", OfMessageStatus(item.Status), OfMessage(item.Type, item.Text)),
        HistoryItem.Handoff => (
            "Transferência para o corretor", item.Status == "Open" ? "Aberta" : "Encerrada", item.Text),
        HistoryItem.Fact => ("Dado do cliente", OfFactStatus(item.Status), $"{OfFact(item.Type)}: {item.Text}"),
        HistoryItem.Consent => (
            "Aceite de mensagens", ExportTexts.Of(Enum.Parse<ConsentStatus>(item.Status!)), item.Text),
        HistoryItem.StageChange => (
            "Mudança de etapa",
            null,
            $"De {ExportTexts.Of(Enum.Parse<Stage>(item.Type!))} para {ExportTexts.Of(Enum.Parse<Stage>(item.Status!))}"),
        HistoryItem.NextAction => (
            item.Type == nameof(NextActionType.FollowUp) ? "Retomar conversa" : "Tarefa",
            OfActionStatus(item.Status),
            $"Para {ExportTexts.Of(item.DueAt)}{(item.Text is null ? null : $": {item.Text}")}"),
        _ => (item.Kind, item.Status, item.Text),
    };

    public static string? OfAuthor(string? author) => author switch
    {
        nameof(MessageAuthor.Contact) => "Cliente",
        nameof(AuditActor.Ai) => "IA",
        nameof(AuditActor.Broker) => "Corretor",
        nameof(AuditActor.System) => "Sistema",
        _ => author,
    };

    /// <summary>Texto e modelo já se explicam pelo conteúdo. O arquivo recebido não vai junto.</summary>
    private static string? OfMessage(string? type, string? body)
    {
        var label = type switch
        {
            nameof(MessageType.Text) or nameof(MessageType.Template) => null,
            nameof(MessageType.Audio) => "Áudio",
            nameof(MessageType.Image) => "Imagem",
            nameof(MessageType.Video) => "Vídeo",
            nameof(MessageType.Document) => "Documento",
            nameof(MessageType.Unsupported) => "Mensagem de um tipo que o sistema não mostra",
            _ => type,
        };

        return label is null || string.IsNullOrEmpty(body) ? label ?? body : $"{label}: {body}";
    }

    private static string? OfMessageStatus(string? status) => status switch
    {
        nameof(MessageStatus.Received) => "Recebida",
        nameof(MessageStatus.Queued) => "Enviando",
        nameof(MessageStatus.Sent) => "Enviada",
        nameof(MessageStatus.Delivered) => "Entregue",
        nameof(MessageStatus.Read) => "Lida",
        nameof(MessageStatus.Failed) => "Não enviada",
        _ => status,
    };

    private static string? OfActionStatus(string? status) => status switch
    {
        nameof(NextActionStatus.Pending) => "Pendente",
        nameof(NextActionStatus.Done) => "Concluída",
        nameof(NextActionStatus.Canceled) => "Cancelada",
        _ => status,
    };

    private static string? OfFactStatus(string? status) => status switch
    {
        nameof(FactStatus.Declared) => "Dito pelo cliente",
        nameof(FactStatus.Confirmed) => "Confirmado pelo corretor",
        nameof(FactStatus.Conflict) => "Diferente do confirmado",
        nameof(FactStatus.Superseded) => "Substituído",
        _ => status,
    };

    private static string? OfFact(string? kind) => kind switch
    {
        nameof(FactKind.Interest) => "Interesse",
        nameof(FactKind.Region) => "Região",
        nameof(FactKind.PropertyType) => "Tipo de imóvel",
        nameof(FactKind.PurchaseTimeframe) => "Quando quer comprar",
        nameof(FactKind.DeclaredIncome) => "Renda",
        nameof(FactKind.FamilyIncome) => "Renda da família",
        nameof(FactKind.Occupation) => "Profissão",
        nameof(FactKind.IncomeType) => "Tipo de renda",
        nameof(FactKind.PaysRent) => "Paga aluguel",
        nameof(FactKind.FirstProperty) => "Primeiro imóvel",
        nameof(FactKind.Fgts) => "FGTS",
        nameof(FactKind.DownPayment) => "Entrada",
        _ => kind,
    };
}
