using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Crimo.Domain.Audit;
using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Api.Auth;

public record LoginRequest(
    [property: Required(ErrorMessage = "Informe o e-mail.")]
    [property: MaxLength(LoginRequest.MaxLength, ErrorMessage = "E-mail longo demais.")]
    [property: RegularExpression(@"[\x20-\x7E]*", ErrorMessage = "E-mail inválido.")]
    string? Email,
    [property: Required(ErrorMessage = "Informe a senha.")]
    [property: MaxLength(LoginRequest.MaxLength, ErrorMessage = "Senha longa demais.")]
    string? Password)
{
    public const int MaxLength = 256;
}

public record SessionResponse(Guid BrokerId, string Name, string CsrfToken);

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/auth");

        group.MapPost("/login", LoginAsync).AllowAnonymous().RequireRateLimiting(AuthSetup.LoginRateLimit);
        group.MapPost("/logout", LogoutAsync).WithMetadata(new AcceptsSessionWithoutDatabase());
        group.MapGet("/me", GetSessionAsync);
    }

    private static async Task<Results<Ok<SessionResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        HttpContext context,
        PasswordCheck passwordCheck,
        SignInManager<Broker> signIn,
        IAntiforgery antiforgery)
    {
        if (await passwordCheck.FindBrokerAsync(request.Email!, request.Password!) is not { } broker)
        {
            return InvalidCredentials();
        }

        await signIn.SignInAsync(broker, isPersistent: true);
        context.User = await signIn.CreateUserPrincipalAsync(broker);

        return TypedResults.Ok(CreateSession(broker, context, antiforgery));
    }

    /// <summary>Encerra a sessão em todos os aparelhos, para uma cópia do cookie não continuar valendo (ADR-0007).</summary>
    private static async Task<NoContent> LogoutAsync(
        HttpContext context, UserManager<Broker> users, CrimoDbContext database, TimeProvider clock)
    {
        try
        {
            var stamp = context.User.FindFirstValue(users.Options.ClaimsIdentity.SecurityStampClaimType);
            await EndSessionsAsync(database, clock, context.User.GetBrokerId(), stamp);
        }
        catch (Exception exception) when (DatabaseErrors.IsDatabaseError(exception))
        {
            // Sem o banco, só dá para apagar o cookie deste navegador.
        }

        await context.SignOutAsync(IdentityConstants.ApplicationScheme);
        return TypedResults.NoContent();
    }

    private static async Task EndSessionsAsync(
        CrimoDbContext database, TimeProvider clock, Guid brokerId, string? currentStamp)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();

        if (await ReplaceSecurityStampAsync(database, brokerId, currentStamp) == 0)
        {
            return;
        }

        database.AuditEntries.Add(AccessRecord.Create(brokerId, AuditAction.LoggedOut, clock));

        try
        {
            await database.SaveChangesAsync();
        }
        catch (Exception exception) when (DatabaseErrors.IsDatabaseError(exception))
        {
            // Encerrar as sessões importa mais que o registro. O EF já desfez só a parte dele e pôs o erro no log.
        }

        await transaction.CommitAsync();
    }

    /// <summary>
    /// Só troca se o carimbo ainda for o da sessão que está saindo: uma sessão já encerrada não derruba as atuais.
    /// É um comando único porque o Identity desiste, sem lançar exceção, quando outra gravação no corretor chega antes.
    /// </summary>
    private static Task<int> ReplaceSecurityStampAsync(CrimoDbContext database, Guid brokerId, string? currentStamp)
    {
        var newStamp = Guid.NewGuid().ToString();
        // Muda junto para uma gravação do Identity que já tinha lido o corretor não devolver o carimbo antigo.
        var newVersion = Guid.NewGuid().ToString();

        return database.Users
            .Where(broker => broker.Id == brokerId && broker.SecurityStamp == currentStamp)
            .ExecuteUpdateAsync(broker => broker
                .SetProperty(item => item.SecurityStamp, newStamp)
                .SetProperty(item => item.ConcurrencyStamp, newVersion));
    }

    private static async Task<Results<Ok<SessionResponse>, UnauthorizedHttpResult>> GetSessionAsync(
        HttpContext context,
        UserManager<Broker> users,
        IAntiforgery antiforgery)
    {
        var broker = await users.GetUserAsync(context.User);

        return broker is null
            ? TypedResults.Unauthorized()
            : TypedResults.Ok(CreateSession(broker, context, antiforgery));
    }

    private static SessionResponse CreateSession(Broker broker, HttpContext context, IAntiforgery antiforgery) =>
        new(broker.Id, broker.Name, antiforgery.GetAndStoreTokens(context).RequestToken!);

    private static ProblemHttpResult InvalidCredentials() => TypedResults.Problem(
        title: "E-mail ou senha incorretos.",
        detail: "Depois de 5 erros seguidos, o acesso fica bloqueado por 15 minutos.",
        statusCode: StatusCodes.Status401Unauthorized);
}
