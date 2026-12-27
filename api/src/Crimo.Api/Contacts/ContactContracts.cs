using System.ComponentModel.DataAnnotations;
using Crimo.Domain.Contacts;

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

public record ContactResponse(
    Guid Id,
    string? Name,
    string? Phone,
    string Source,
    Stage Stage,
    string? LostReason,
    string Consent,
    DateTimeOffset? LastMessageAt)
{
    // Aceite e mensagens chegam com T-020 e T-016.
    public static ContactResponse From(Contact contact) =>
        new(contact.Id, contact.Name, contact.Phone, contact.Source, contact.Stage, contact.LostReason, "Unknown", null);
}

public record ContactPageResponse(IReadOnlyList<ContactResponse> Items, Guid? NextCursor);

public record ConversationResponse(string Control, DateTimeOffset? WindowClosesAt, object? OpenHandoff);

/// <summary>Ficha do cliente. Conversa e fatos ficam vazios até as tarefas que os criam.</summary>
public record ContactDetailResponse(
    ContactResponse Contact,
    ConversationResponse Conversation,
    IReadOnlyList<object> Facts,
    IReadOnlyList<NextActionResponse> NextActions)
{
    public static ContactDetailResponse From(Contact contact, IReadOnlyList<NextAction> actions) => new(
        ContactResponse.From(contact),
        new ConversationResponse("Ai", null, null),
        [],
        [.. actions.Select(NextActionResponse.From)]);
}
