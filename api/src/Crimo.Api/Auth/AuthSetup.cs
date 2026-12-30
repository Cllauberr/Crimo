using System.Globalization;
using System.Threading.RateLimiting;
using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace Crimo.Api.Auth;

public static class AuthSetup
{
    public const string LoginRateLimit = "login";

    /// <summary>Guardado no cookie, em segundos Unix. A renovação pelo uso não muda este valor.</summary>
    public const string LoginTimeKey = "login_time";

    private static readonly TimeSpan MaxSessionAge = TimeSpan.FromDays(30);

    public static IServiceCollection AddCrimoAuth(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        // Em desenvolvimento a tela roda sem HTTPS; fora dele, o cookie só trafega com HTTPS.
        var securePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

        services
            .AddIdentityCore<Broker>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<CrimoDbContext>()
            .AddPasswordValidator<PredictablePasswordValidator>()
            .AddSignInManager();

        // O padrão são 100 mil, abaixo do que a OWASP recomenda para PBKDF2-HMAC-SHA512.
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 220_000);

        services
            .AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddIdentityCookies(cookies => cookies.ApplicationCookie!.Configure(options =>
            {
                options.Cookie.Name = "crimo_session";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = securePolicy;
                options.ExpireTimeSpan = TimeSpan.FromDays(7);
                options.SlidingExpiration = true;
                options.Events.OnSigningIn = SaveLoginTimeAsync;
                options.Events.OnValidatePrincipal = RefuseEndedSessionAsync;
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            }));

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.AddAntiforgery(options =>
        {
            options.HeaderName = CsrfMiddleware.HeaderName;
            options.Cookie.Name = "crimo_csrf";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = securePolicy;
        });

        var loginAttemptsPerMinute = configuration.GetValue("Auth:LoginAttemptsPerMinute", 10);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = loginAttemptsPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                }));
        });

        return services;
    }

    private static Task SaveLoginTimeAsync(CookieSigningInContext context)
    {
        var now = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
        context.Properties.SetString(LoginTimeKey, now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        return Task.CompletedTask;
    }

    /// <summary>Um cookie sem o instante da entrada é de antes desta regra e não há como saber a idade dele.</summary>
    private static bool IsTooOld(CookieValidatePrincipalContext context)
    {
        if (!long.TryParse(context.Properties.GetString(LoginTimeKey), CultureInfo.InvariantCulture, out var loginTime))
        {
            return true;
        }

        var now = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
        return now - DateTimeOffset.FromUnixTimeSeconds(loginTime) >= MaxSessionAge;
    }

    /// <summary>
    /// O padrão do Identity só confere o carimbo de segurança a cada 30 minutos e renova o cookie a cada conferência,
    /// o que poderia reabrir a sessão de quem acabou de sair. Aqui a conferência é em todo pedido e não renova o cookie:
    /// ele só é renovado pelo uso, depois da metade dos 7 dias, e nunca passa de 30 dias desde a entrada.
    /// </summary>
    private static async Task RefuseEndedSessionAsync(CookieValidatePrincipalContext context)
    {
        var metadata = context.HttpContext.GetEndpoint()?.Metadata;

        if (metadata?.GetMetadata<IgnoresSession>() is not null || IsTooOld(context))
        {
            context.RejectPrincipal();
            return;
        }

        var signIn = context.HttpContext.RequestServices.GetRequiredService<SignInManager<Broker>>();

        try
        {
            if (await signIn.ValidateSecurityStampAsync(context.Principal) is null)
            {
                context.RejectPrincipal();
            }
        }
        catch (Exception exception) when (
            metadata?.GetMetadata<AcceptsSessionWithoutDatabase>() is not null
            && DatabaseErrors.IsDatabaseError(exception))
        {
            // Sem o banco não há como conferir, e a pessoa precisa conseguir sair mesmo assim.
        }
    }
}
