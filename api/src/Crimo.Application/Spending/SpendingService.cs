using Crimo.Domain;

namespace Crimo.Application.Spending;

/// <summary>
/// Limite diário de gasto (RNF-012). A conferência vem antes de cada consulta à IA e de cada mensagem do sistema, então
/// o último gasto do dia pode passar um pouco do limite. A resposta já paga à IA também sai, se só faltou enviar. O que o corretor escreve conta, mas nunca é barrado.
/// </summary>
public class SpendingService(ISpendingRepository repository, SpendingRules rules, TimeProvider clock)
{
    public const string LimitReached = "O limite de gasto do dia foi atingido.";

    private DateOnly Today => BrokerCalendar.DayOf(clock.GetUtcNow());

    public async Task<bool> IsLimitReachedAsync(Guid brokerId, CancellationToken cancellationToken) =>
        await repository.GetAsync(brokerId, Today, cancellationToken) >= rules.DailyLimit;

    /// <summary>O dinheiro já foi gasto: nem o desligamento do servidor pode impedir que isso fique registrado.</summary>
    public Task RegisterAsync(Guid brokerId, decimal cost) => cost > 0
        ? repository.AddAsync(brokerId, Today, cost, CancellationToken.None)
        : Task.CompletedTask;

    public Task RegisterMessageAsync(Guid brokerId) => RegisterAsync(brokerId, rules.MessageCost);
}
