using Crimo.Api.Auth;
using Crimo.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddCrimoAuth(builder.Configuration, builder.Environment);

var app = builder.Build();

if (args is [CreateBrokerCommand.Name])
{
    return await CreateBrokerCommand.RunAsync(app.Services, Console.In, Console.Out);
}

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException badRequest
        ? badRequest.StatusCode
        : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<CsrfMiddleware>();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapAuthEndpoints();

await app.RunAsync();
return 0;
