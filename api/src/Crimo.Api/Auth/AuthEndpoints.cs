using System.ComponentModel.DataAnnotations;
using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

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
        group.MapPost("/logout", (Delegate)LogoutAsync).WithMetadata(new AcceptsSessionWithoutDatabase());
        group.MapGet("/me", GetSessionAsync);
    }

    private static async Task<Results<Ok<SessionResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        HttpContext context,
        UserManager<Broker> users,
        SignInManager<Broker> signIn,
        CrimoDbContext database,
        IPasswordHasher<Broker> passwordHasher,
        IAntiforgery antiforgery)
    {
        var broker = await users.FindByEmailAsync(request.Email!);

        if (broker is null)
        {
            SpendPasswordCheckTime(passwordHasher, request.Password!);
            return InvalidCredentials();
        }

        var wasLockedOut = await users.IsLockedOutAsync(broker);
        var result = await CheckPasswordAsync(signIn, database, broker, request.Password!);

        if (!result.Succeeded)
        {
            if (result.IsLockedOut && wasLockedOut)
            {
                SpendPasswordCheckTime(passwordHasher, request.Password!);
            }

            return InvalidCredentials();
        }

        await signIn.SignInAsync(broker, isPersistent: true);
        context.User = await signIn.CreateUserPrincipalAsync(broker);

        return TypedResults.Ok(CreateSession(broker, context, antiforgery));
    }

    /// <summary>
    /// Na entrada certa com hash antigo, o Identity troca o hash e o carimbo de segurança, mas não avisa quando outra
    /// gravação no corretor o impede de salvar. A sessão nasceria com um carimbo que o banco não tem e cairia em seguida;
    /// por isso a senha é conferida de novo contra o que ficou gravado.
    /// </summary>
    private static async Task<SignInResult> CheckPasswordAsync(
        SignInManager<Broker> signIn, CrimoDbContext database, Broker broker, string password)
    {
        while (true)
        {
            var previousHash = broker.PasswordHash;
            var result = await signIn.CheckPasswordSignInAsync(broker, password, lockoutOnFailure: true);

            if (broker.PasswordHash == previousHash)
            {
                return result;
            }

            var newStamp = broker.SecurityStamp;
            await database.Entry(broker).ReloadAsync();

            if (broker.SecurityStamp == newStamp)
            {
                return result;
            }
        }
    }

    private static async Task<NoContent> LogoutAsync(HttpContext context)
    {
        await context.SignOutAsync(IdentityConstants.ApplicationScheme);
        return TypedResults.NoContent();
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

    /// <summary>
    /// Sem isto, a resposta sairia mais rápida quando o e-mail não existe ou está bloqueado,
    /// e o tempo revelaria quais e-mails têm cadastro.
    /// </summary>
    private static void SpendPasswordCheckTime(IPasswordHasher<Broker> passwordHasher, string password) =>
        passwordHasher.HashPassword(new Broker { Name = string.Empty }, password);

    private static ProblemHttpResult InvalidCredentials() => TypedResults.Problem(
        title: "E-mail ou senha incorretos.",
        detail: "Depois de 5 erros seguidos, o acesso fica bloqueado por 15 minutos.",
        statusCode: StatusCodes.Status401Unauthorized);
}
