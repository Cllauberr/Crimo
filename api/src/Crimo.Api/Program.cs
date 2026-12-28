using Crimo.Api;
using Crimo.Api.Auth;
using Crimo.Api.Contacts;
using Crimo.Api.Conversations;
using Crimo.Api.Exports;
using Crimo.Api.Knowledge;
using Crimo.Api.Reactivation;
using Crimo.Api.Reports;
using Crimo.Api.Settings;
using Crimo.Api.Simulation;
using Crimo.Application.Contacts;
using Crimo.Application.Conversations;
using Crimo.Application.Jobs;
using Crimo.Application.Knowledge;
using Crimo.Application.Notifications;
using Crimo.Application.Reactivation;
using Crimo.Application.Spending;
using Crimo.Infrastructure;

// Antes de tudo, porque a configuração lê os argumentos e poderia mostrar em um erro a senha posta ali.
if (args is [ChangePasswordCommand.Name, ..] && (args.Length > 1 || Console.IsInputRedirected))
{
    await Console.Out.WriteLineAsync(ChangePasswordCommand.TerminalOnly);
    return 1;
}

if (args is [CreateBrokerCommand.Name, _, ..])
{
    await Console.Out.WriteLineAsync(CreateBrokerCommand.NoArguments);
    return 1;
}

var builder = WebApplication.CreateBuilder(args);

// O registro padrão de cada pedido inclui o endereço, e a busca leva nome e telefone de cliente.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
// A fila de trabalhos é lida a cada segundo; registrar cada consulta esconderia o resto.
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);

if (args is [ChangePasswordCommand.Name] || (args is [CreateBrokerCommand.Name] && !Console.IsInputRedirected))
{
    // Com o banco fora do ar, o erro técnico encheria a tela e esconderia o aviso do comando.
    // Na automação, que redireciona a entrada, ele fica para ajudar a achar a causa.
    builder.Logging.ClearProviders();
}

builder.Services.AddSafeLogging();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemFormat.Apply);
// Pedido malformado é erro de quem chama: responde 400 sem lançar exceção nem encher o log.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new EnumNameConverter());
    options.SerializerOptions.Converters.Add(new DateTimeWithOffsetConverter());
});
builder.Services.AddSingleton(builder.IsClockChangeAllowed() ? new SimulatedClock() : TimeProvider.System);
builder.Services.AddScoped<ContactService>();
builder.Services.AddScoped<ContactImportService>();
builder.Services.AddScoped<FactService>();
builder.Services.AddScoped<NextActionService>();
builder.Services.AddScoped<ConversationService>();
builder.Services.AddScoped<AnswerService>();
builder.Services.AddScoped<BrokerConversationService>();
builder.Services.AddScoped<MessageSender>();
builder.Services.AddScoped<AiSettingsService>();
builder.Services.AddScoped<TemplateService>();
builder.Services.AddScoped<FollowUpService>();
builder.Services.AddScoped<ReactivationService>();
builder.Services.AddScoped<ReactivationBatchService>();
builder.Services.AddScoped<IJobHandler, ReactivationHandler>();
builder.Services.AddSingleton(new ReactivationRules(
    builder.Configuration.GetValue("Reactivation:MonthsWithoutContact", ReactivationRules.DefaultMonths)));
builder.Services.AddScoped<SpendingService>();
builder.Services.AddSingleton(new SpendingRules(
    builder.Configuration.GetValue("Spending:DailyLimit", SpendingRules.DefaultDailyLimit),
    builder.Configuration.GetValue("Spending:MessageCost", 0m)));
builder.Services.AddScoped<IJobHandler, AnswerConversationHandler>();
builder.Services.AddScoped<IJobHandler, SendMessageHandler>();
builder.Services.AddScoped<IJobHandler, NotifyHandoffHandler>();
builder.Services.AddScoped<IJobHandler, FollowUpHandler>();
builder.Services.AddScoped<IJobHandler, SendTemplateHandler>();
builder.Services.AddScoped<KnowledgeService>();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddCrimoAuth(builder.Configuration, builder.Environment);

var app = builder.Build();

if (args is [CreateBrokerCommand.Name])
{
    return await CreateBrokerCommand.RunAsync(
        app.Services, Console.In, Console.Out, Console.IsInputRedirected ? null : ReadPassword);
}

if (args is [ChangePasswordCommand.Name])
{
    return await ChangePasswordCommand.RunAsync(app.Services, Console.In, ReadPassword, Console.Out);
}

if (args is [SimulateContactCommand.Name])
{
    using var api = new HttpClient { BaseAddress = new Uri("http://localhost:5080") };
    return await SimulateContactCommand.RunAsync(app.Services, api, Console.In, Console.Out);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<CsrfMiddleware>();

app.MapHealthChecks("/health").AllowAnonymous().WithMetadata(new IgnoresSession());
app.MapAuthEndpoints();
app.MapContactEndpoints();
app.MapNextActionEndpoints();
app.MapDayEndpoints();
app.MapMessageEndpoints();
app.MapWebhookEndpoints();
app.MapKnowledgeEndpoints();
app.MapSettingsEndpoints();
app.MapReactivationEndpoints();
app.MapExportEndpoints();
app.MapReportEndpoints();
app.MapClockEndpoints();

await app.RunAsync();
return 0;

static string ReadPassword()
{
    var password = HiddenInput.ReadLine(() => Console.ReadKey(intercept: true));
    Console.WriteLine();
    return password;
}
