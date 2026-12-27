using System.ComponentModel.DataAnnotations;
using Crimo.Domain.Contacts;

namespace Crimo.Api.Contacts;

public record NextActionCreateRequest(
    [property: Required(ErrorMessage = "Informe o tipo.")]
    NextActionType? Type,
    [property: Required(ErrorMessage = "Informe a data.")]
    DateTimeOffset? DueAt,
    [property: MaxLength(NextAction.NoteMaxLength, ErrorMessage = "Observação longa demais.")]
    [property: PlainText]
    string? Note);

/// <summary>Campo ausente fica como está; observação vazia apaga a atual.</summary>
public record NextActionUpdateRequest(
    DateTimeOffset? DueAt,
    [property: MaxLength(NextAction.NoteMaxLength, ErrorMessage = "Observação longa demais.")]
    [property: PlainText]
    string? Note,
    NextActionStatus? Status);

public record NextActionResponse(
    Guid Id, Guid ContactId, NextActionType Type, DateTimeOffset DueAt, string? Note, NextActionStatus Status)
{
    public static NextActionResponse From(NextAction action) =>
        new(action.Id, action.ContactId, action.Type, action.DueAt, action.Note, action.Status);
}
