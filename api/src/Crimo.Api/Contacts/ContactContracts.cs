using System.ComponentModel.DataAnnotations;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;

namespace Crimo.Api.Contacts;

public record ContactCreateRequest(
    [property: Required(ErrorMessage = "Informe o nome.")]
    [property: MaxLength(Contact.NameMaxLength, ErrorMessage = "Nome longo demais.")]
    [property: PlainText]
    string? Name,
    [property: Required(ErrorMessage = "Informe o telefone.")]
    string? Phone,
    [property: MaxLength(Contact.SourceMaxLength, ErrorMessage = "Origem longa demais.")]
    [property: PlainText]
    string? Source);

/// <summary>Campo ausente fica como está.</summary>
public record ContactUpdateRequest(
    [property: MinLength(1, ErrorMessage = "Informe o nome.")]
    [property: MaxLength(Contact.NameMaxLength, ErrorMessage = "Nome longo demais.")]
    [property: RegularExpression(@".*\S.*", ErrorMessage = "Informe o nome.")]
    [property: PlainText]
    string? Name,
    string? Phone,
    [property: MinLength(1, ErrorMessage = "Informe a origem.")]
    [property: MaxLength(Contact.SourceMaxLength, ErrorMessage = "Origem longa demais.")]
    [property: RegularExpression(@".*\S.*", ErrorMessage = "Informe a origem.")]
    [property: PlainText]
    string? Source);

public record StageChangeRequest(
    [property: Required(ErrorMessage = "Informe a etapa.")]
    Stage? Stage,
    [property: MaxLength(Contact.LostReasonMaxLength, ErrorMessage = "Motivo longo demais.")]
    [property: PlainText]
    string? LostReason);

public record ConsentChangeRequest(
    [property: AllowedValues(ConsentStatus.Granted, ConsentStatus.Revoked, ErrorMessage = "Informe se é aceite ou recusa.")]
    ConsentStatus? Status,
    [property: Required(ErrorMessage = "Informe como o cliente respondeu.")]
    [property: MaxLength(ConsentRecord.OriginMaxLength, ErrorMessage = "Origem longa demais.")]
    [property: PlainText]
    string? Origin);

public record ContactResponse(
    Guid Id,
    string? Name,
    string? Phone,
    string Source,
    Stage Stage,
    string? LostReason,
    ConsentStatus Consent,
    DateTimeOffset? LastMessageAt)
{
    public static ContactResponse From(Contact contact) =>
        new(
            contact.Id,
            contact.Name,
            contact.Phone,
            contact.Source,
            contact.Stage,
            contact.LostReason,
            contact.Consent,
            contact.LastMessageAt);
}

public record ContactPageResponse(IReadOnlyList<ContactResponse> Items, Guid? NextCursor);

public record ConversationResponse(
    ConversationControl Control, DateTimeOffset? WindowClosesAt, object? OpenHandoff)
{
    /// <summary>Quem ainda não escreveu não tem conversa; a primeira começa com a IA.</summary>
    public static ConversationResponse From(Conversation? conversation) =>
        new(conversation?.Control ?? ConversationControl.Ai, conversation?.WindowClosesAt, null);
}

/// <summary>Ficha do cliente. Transferência e fatos ficam vazios até as tarefas que os criam.</summary>
public record ContactDetailResponse(
    ContactResponse Contact,
    ConversationResponse Conversation,
    IReadOnlyList<object> Facts,
    IReadOnlyList<NextActionResponse> NextActions)
{
    public static ContactDetailResponse From(
        Contact contact, Conversation? conversation, IReadOnlyList<NextAction> actions) => new(
        ContactResponse.From(contact),
        ConversationResponse.From(conversation),
        [],
        [.. actions.Select(NextActionResponse.From)]);
}
