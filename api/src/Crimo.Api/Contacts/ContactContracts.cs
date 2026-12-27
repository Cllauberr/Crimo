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

/// <summary>Uma linha com erro não impede as outras: por isso a conferência é feita linha a linha.</summary>
public record ContactImportRequest(
    [property: Required(ErrorMessage = "Envie a lista de clientes.")]
    [property: Length(1, ContactImportRequest.MaxContacts, ErrorMessage = "Envie de 1 a 500 clientes por vez.")]
    IReadOnlyList<ContactImportLine?>? Contacts)
{
    public const int MaxContacts = 500;
}

public record ContactImportLine(string? Name, string? Phone, string? Source)
{
    /// <summary>As mesmas regras do cadastro à mão. Devolve o que corrigir, ou nada quando a linha está certa.</summary>
    public string? FindError(out PhoneNumber? phone)
    {
        phone = null;
        var request = new ContactCreateRequest(Name, Phone, Source);
        var errors = new List<ValidationResult>();

        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true))
        {
            return errors[0].ErrorMessage;
        }

        return PhoneNumber.TryParse(Phone, out phone) ? null : ContactEndpoints.InvalidPhoneMessage;
    }
}

/// <param name="Invalid">Uma frase por linha recusada, com a posição dela na lista, a partir de 1.</param>
public record ImportResultResponse(int Created, int AlreadyExisting, IReadOnlyList<string> Invalid);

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

public record HandoffResponse(Guid Id, HandoffReason Reason, string Summary, DateTimeOffset OpenedAt)
{
    public static HandoffResponse From(Handoff handoff) =>
        new(handoff.Id, handoff.Reason, handoff.Summary, handoff.OpenedAt);
}

public record ConversationResponse(
    ConversationControl Control, DateTimeOffset? WindowClosesAt, HandoffResponse? OpenHandoff)
{
    /// <summary>Quem ainda não escreveu não tem conversa; a primeira começa com a IA.</summary>
    public static ConversationResponse From(Conversation? conversation, Handoff? openHandoff) => new(
        conversation?.Control ?? ConversationControl.Ai,
        conversation?.WindowClosesAt,
        openHandoff is null ? null : HandoffResponse.From(openHandoff));
}

public record FactCorrectionRequest(
    [property: Required(ErrorMessage = "Informe o valor.")]
    [property: MaxLength(ContactFact.ValueMaxLength, ErrorMessage = "Valor longo demais.")]
    [property: PlainText]
    string? Value);

public record FactResponse(Guid Id, FactKind Kind, string Value, FactStatus Status, Guid? SourceMessageId)
{
    public static FactResponse From(ContactFact fact) =>
        new(fact.Id, fact.Kind, fact.Value, fact.Status, fact.SourceMessageId);
}

/// <summary>Ficha do cliente (RF-016).</summary>
public record ContactDetailResponse(
    ContactResponse Contact,
    ConversationResponse Conversation,
    IReadOnlyList<FactResponse> Facts,
    IReadOnlyList<NextActionResponse> NextActions)
{
    public static ContactDetailResponse From(
        Contact contact,
        Conversation? conversation,
        Handoff? openHandoff,
        IReadOnlyList<ContactFact> facts,
        IReadOnlyList<NextAction> actions) => new(
        ContactResponse.From(contact),
        ConversationResponse.From(conversation, openHandoff),
        // Na ordem das perguntas; a divergência vem logo depois do valor confirmado.
        [.. facts.OrderBy(fact => fact.Kind).ThenBy(fact => fact.Status).Select(FactResponse.From)],
        [.. actions.Select(NextActionResponse.From)]);
}
