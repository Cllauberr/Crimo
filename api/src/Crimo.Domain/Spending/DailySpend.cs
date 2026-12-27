namespace Crimo.Domain.Spending;

/// <summary>
/// Quanto a IA e as mensagens do corretor custaram em um dia, em reais (RNF-012). Fica separado das conversas, para
/// que excluir os dados de um cliente não diminua o gasto.
/// </summary>
public class DailySpend
{
    public required Guid BrokerId { get; init; }

    /// <summary>Dia no fuso do corretor.</summary>
    public required DateOnly Day { get; init; }

    public required decimal Amount { get; init; }
}
