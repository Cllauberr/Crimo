using Crimo.Api;
using Crimo.Api.Auth;
using Crimo.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemFormat.Apply);
// Pedido malformado é erro de quem chama: responde 400 sem lançar exceção nem encher o log.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddValidation();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddCrimoAuth(builder.Configuration, builder.Environment);

var app = builder.Build();

if (args is [CreateBrokerCommand.Name])
{
    return await CreateBrokerCommand.RunAsync(app.Services, Console.In, Console.Out);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<CsrfMiddleware>();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapAuthEndpoints();

await app.RunAsync();
return 0;
