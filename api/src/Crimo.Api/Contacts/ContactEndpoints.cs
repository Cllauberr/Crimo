using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Security.Claims;
using Crimo.Api.Auth;
using Crimo.Application.Contacts;
using Crimo.Application.Conversations;
using Crimo.Domain.Contacts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Crimo.Api.Contacts;

public static class ContactEndpoints
{
    public const string InvalidPhoneMessage = "Informe o telefone com DDD.";

    private const string Route = "/api/contacts";

    public static void MapContactEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup(Route);

        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync);
        group.MapPost("/import", ImportAsync);
        group.MapGet("/{contactId:guid}", GetAsync);
        group.MapPatch("/{contactId:guid}", UpdateAsync);
        group.MapDelete("/{contactId:guid}", EraseAsync);
        group.MapPut("/{contactId:guid}/stage", ChangeStageAsync);
        group.MapPut("/{contactId:guid}/consent", RegisterConsentAsync);
        group.MapPatch("/{contactId:guid}/facts/{factId:guid}", ConfirmFactAsync);
    }

    private static async Task<Ok<ContactPageResponse>> ListAsync(
        ClaimsPrincipal user,
        ContactService service,
        CancellationToken cancellationToken,
        [MaxLength(200, ErrorMessage = "Busca longa demais.")][PlainText] string? search = null,
        [EnumDataType(typeof(Stage), ErrorMessage = "Etapa desconhecida.")] Stage? stage = null,
        Guid? cursor = null,
        [Range(1, 100, ErrorMessage = "Peça de 1 a 100 clientes.")] int limit = 30)
    {
        var page = await service.ListAsync(
            user.GetBrokerId(), new ContactFilter(search, stage, cursor), limit, cancellationToken);

        return TypedResults.Ok(new ContactPageResponse([.. page.Items.Select(ContactResponse.From)], page.NextCursor));
    }

    private static async Task<IResult> CreateAsync(
        ContactCreateRequest request, ClaimsPrincipal user, ContactService service, CancellationToken cancellationToken)
    {
        if (!PhoneNumber.TryParse(request.Phone, out var phone))
        {
            return InvalidPhone();
        }

        var result = await service.CreateAsync(
            user.GetBrokerId(), request.Name!, phone, request.Source, cancellationToken);

        return ToResponse(result, contact => TypedResults.Created($"{Route}/{contact.Id}", contact));
    }

    private static async Task<Ok<ImportResultResponse>> ImportAsync(
        ContactImportRequest request,
        ClaimsPrincipal user,
        ContactImportService service,
        CancellationToken cancellationToken)
    {
        var valid = new List<ImportedContact>();
        var invalid = new List<string>();

        foreach (var (index, sent) in request.Contacts!.Index())
        {
            var line = sent ?? new ContactImportLine(Name: null, Phone: null, Source: null);

            if (line.FindError(out var phone) is { } error)
            {
                invalid.Add($"Linha {index + 1}: {error}");
            }
            else
            {
                valid.Add(new ImportedContact(line.Name!, phone!, line.Source));
            }
        }

        var created = await service.ImportAsync(user.GetBrokerId(), valid, cancellationToken);
        return TypedResults.Ok(new ImportResultResponse(created, valid.Count - created, invalid));
    }

    private static async Task<Results<Ok<ContactDetailResponse>, NotFound>> GetAsync(
        Guid contactId,
        ClaimsPrincipal user,
        IContactRepository contacts,
        IConversationRepository conversations,
        CancellationToken cancellationToken)
    {
        var contact = await contacts.FindAsync(user.GetBrokerId(), contactId, cancellationToken);

        if (contact is null)
        {
            return TypedResults.NotFound();
        }

        var actions = await contacts.ListActionsAsync(contact.Id, cancellationToken);
        var conversation = await conversations.FindAsync(contact.Id, cancellationToken);
        var openHandoff = conversation is null
            ? null
            : await conversations.FindOpenHandoffAsync(conversation.Id, cancellationToken);
        var facts = await contacts.ListFactsAsync(contact.Id, cancellationToken);
        return TypedResults.Ok(ContactDetailResponse.From(contact, conversation, openHandoff, facts, actions));
    }

    private static async Task<IResult> UpdateAsync(
        Guid contactId,
        ContactUpdateRequest request,
        ClaimsPrincipal user,
        ContactService service,
        CancellationToken cancellationToken)
    {
        PhoneNumber? phone = null;

        if (request.Phone is not null && !PhoneNumber.TryParse(request.Phone, out phone))
        {
            return InvalidPhone();
        }

        var result = await service.UpdateAsync(
            user.GetBrokerId(), contactId, request.Name, phone, request.Source, cancellationToken);

        return ToResponse(result, TypedResults.Ok);
    }

    private static async Task<Results<NoContent, NotFound>> EraseAsync(
        Guid contactId, ClaimsPrincipal user, ContactService service, CancellationToken cancellationToken) =>
        await service.EraseAsync(user.GetBrokerId(), contactId, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();

    private static async Task<IResult> ChangeStageAsync(
        Guid contactId,
        StageChangeRequest request,
        ClaimsPrincipal user,
        ContactService service,
        CancellationToken cancellationToken)
    {
        if (request.Stage is Stage.Lost && string.IsNullOrWhiteSpace(request.LostReason))
        {
            return InvalidField("lostReason", "Informe o motivo da perda.");
        }

        var result = await service.ChangeStageAsync(
            user.GetBrokerId(), contactId, request.Stage!.Value, request.LostReason, cancellationToken);

        return ToResponse(result, TypedResults.Ok);
    }

    private static async Task<IResult> RegisterConsentAsync(
        Guid contactId,
        ConsentChangeRequest request,
        ClaimsPrincipal user,
        ContactService service,
        CancellationToken cancellationToken)
    {
        var result = await service.RegisterConsentAsync(
            user.GetBrokerId(), contactId, request.Status!.Value, request.Origin!, cancellationToken);

        return ToResponse(result, TypedResults.Ok);
    }

    private static async Task<IResult> ConfirmFactAsync(
        Guid contactId,
        Guid factId,
        FactCorrectionRequest request,
        ClaimsPrincipal user,
        FactService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ConfirmAsync(
            user.GetBrokerId(), contactId, factId, request.Value!, cancellationToken);

        return result switch
        {
            ConfirmFactResult.Saved saved => TypedResults.Ok(FactResponse.From(saved.Fact)),
            ConfirmFactResult.NotFound => TypedResults.NotFound(),
            ConfirmFactResult.Superseded => TypedResults.Problem(
                title: "Este dado já foi trocado.",
                detail: "Confira o valor atual.",
                statusCode: StatusCodes.Status409Conflict),
            _ => throw new UnreachableException(),
        };
    }

    private static IResult ToResponse(SaveContactResult result, Func<ContactResponse, IResult> onSaved) => result switch
    {
        SaveContactResult.Saved saved => onSaved(ContactResponse.From(saved.Contact)),
        SaveContactResult.PhoneInUse inUse => TypedResults.Problem(
            title: "Este telefone já está cadastrado.",
            statusCode: StatusCodes.Status409Conflict,
            extensions: new Dictionary<string, object?> { ["contactId"] = inUse.ContactId }),
        SaveContactResult.NotFound => TypedResults.NotFound(),
        _ => throw new UnreachableException(),
    };

    private static ValidationProblem InvalidPhone() => InvalidField("phone", InvalidPhoneMessage);

    private static ValidationProblem InvalidField(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
