namespace Crimo.Application.Spending;

/// <param name="DailyLimit">Em reais, por corretor. Zero não deixa a IA gastar nada.</param>
/// <param name="MessageCost">Quanto custa cada mensagem enviada. No simulador, nada.</param>
public record SpendingRules(decimal DailyLimit, decimal MessageCost)
{
    /// <summary>Hipótese, até a Q-13.</summary>
    public const decimal DefaultDailyLimit = 10m;
}
