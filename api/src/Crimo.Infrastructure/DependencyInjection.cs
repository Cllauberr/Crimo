using Crimo.Application.Assistant;
using Crimo.Application.Contacts;
using Crimo.Application.Conversations;
using Crimo.Application.Exports;
using Crimo.Application.Jobs;
using Crimo.Application.Knowledge;
using Crimo.Application.Notifications;
using Crimo.Application.Reactivation;
using Crimo.Application.Reports;
using Crimo.Application.Spending;
using Crimo.Infrastructure.Assistant;
using Crimo.Infrastructure.Contacts;
using Crimo.Infrastructure.Conversations;
using Crimo.Infrastructure.Exports;
using Crimo.Infrastructure.Jobs;
using Crimo.Infrastructure.Knowledge;
using Crimo.Infrastructure.Notifications;
using Crimo.Infrastructure.Persistence;
using Crimo.Infrastructure.Reactivation;
using Crimo.Infrastructure.Reports;
using Crimo.Infrastructure.Spending;
using Crimo.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Crimo.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Crimo");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Configure ConnectionStrings:Crimo com dotnet user-secrets. Veja o README.");
        }

        services.AddDbContext<CrimoDbContext>(options => options
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IContactRepository, ContactRepository>();
        services.AddScoped<IConversationRepository, ConversationRepository>();
        services.AddScoped<IAiSettingsRepository, AiSettingsRepository>();
        services.AddScoped<IKnowledgeRepository, KnowledgeRepository>();
        services.AddScoped<IReactivationRepository, ReactivationRepository>();
        services.AddScoped<ISpendingRepository, SpendingRepository>();
        services.AddScoped<IPushSubscriptionRepository, PushSubscriptionRepository>();
        services.AddScoped<IExportRepository, ExportRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();

        services.AddSingleton<IWhatsAppGateway, SimulatedWhatsAppGateway>();
        services.AddSingleton<IPushGateway, SimulatedPushGateway>();
        services.AddSingleton<IAssistant, SimulatedAssistant>();
        services.AddScoped<IJobQueue, JobQueue>();
        services.AddSingleton<JobRunner>();

        // Os testes executam os trabalhos um a um, sem o segundo plano no meio.
        if (configuration.GetValue("Jobs:RunInBackground", true))
        {
            services.AddHostedService<SimulatorGuard>();
            services.AddHostedService<JobWorker>();
        }

        services.AddHealthChecks().AddDbContextCheck<CrimoDbContext>();

        return services;
    }
}
