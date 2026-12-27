using System.ComponentModel.DataAnnotations;
using Crimo.Domain.Knowledge;

namespace Crimo.Api.Knowledge;

public record PropertyRequest(
    [property: Required(ErrorMessage = "Informe o nome.")]
    [property: MaxLength(Property.NameMaxLength, ErrorMessage = "Nome longo demais.")]
    [property: PlainText]
    string? Name,
    [property: Required(ErrorMessage = "Informe o tipo.")]
    [property: MaxLength(Property.TypeMaxLength, ErrorMessage = "Tipo longo demais.")]
    [property: PlainText]
    string? Type,
    [property: Required(ErrorMessage = "Informe o bairro.")]
    [property: MaxLength(Property.NeighborhoodMaxLength, ErrorMessage = "Bairro longo demais.")]
    [property: PlainText]
    string? Neighborhood,
    [property: Required(ErrorMessage = "Informe o valor.")]
    [property: Price]
    decimal? Price,
    [property: Required(ErrorMessage = "Informe se está disponível.")]
    bool? IsAvailable,
    [property: MaxLength(Property.NotesMaxLength, ErrorMessage = "Observação longa demais.")]
    [property: PlainText(allowLineBreaks: true)]
    string? Notes)
{
    public PropertyDetails ToDetails() =>
        new(Name!, Type!, Neighborhood!, Price!.Value, IsAvailable!.Value, Notes);
}

public record PropertyResponse(
    Guid Id, string Name, string Type, string Neighborhood, decimal Price, bool IsAvailable, string? Notes)
{
    public static PropertyResponse From(Property property) => new(
        property.Id,
        property.Name,
        property.Type,
        property.Neighborhood,
        property.Price,
        property.IsAvailable,
        property.Notes);
}

public record PropertyListResponse(IReadOnlyList<PropertyResponse> Items);

public record FaqRequest(
    [property: Required(ErrorMessage = "Informe a pergunta.")]
    [property: MaxLength(Faq.QuestionMaxLength, ErrorMessage = "Pergunta longa demais.")]
    [property: PlainText]
    string? Question,
    [property: Required(ErrorMessage = "Informe a resposta.")]
    [property: MaxLength(Faq.AnswerMaxLength, ErrorMessage = "Resposta longa demais.")]
    [property: PlainText(allowLineBreaks: true)]
    string? Answer,
    [property: Required(ErrorMessage = "Informe se está ativa.")]
    bool? IsActive);

public record FaqResponse(Guid Id, string Question, string Answer, bool IsActive)
{
    public static FaqResponse From(Faq faq) => new(faq.Id, faq.Question, faq.Answer, faq.IsActive);
}

public record FaqListResponse(IReadOnlyList<FaqResponse> Items);
