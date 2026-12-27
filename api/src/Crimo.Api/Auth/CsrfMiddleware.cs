using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;

namespace Crimo.Api.Auth;

/// <summary>Exige o cabeçalho anti-CSRF em toda escrita feita com sessão.</summary>
public class CsrfMiddleware(RequestDelegate next, IAntiforgery antiforgery)
{
    public const string HeaderName = "X-CSRF-Token";

    public async Task InvokeAsync(HttpContext context)
    {
        if (RequiresToken(context) && !await antiforgery.IsRequestValidAsync(context))
        {
            await Results
                .Problem(title: "A sessão desta tela expirou. Atualize a página.", statusCode: StatusCodes.Status400BadRequest)
                .ExecuteAsync(context);
            return;
        }

        await next(context);
    }

    private static bool RequiresToken(HttpContext context)
    {
        var method = context.Request.Method;
        var isRead = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);

        return !isRead
            && context.GetEndpoint() is { } endpoint
            && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null;
    }
}
