namespace Crimo.Application.Reports;

/// <summary>
/// Indicadores do piloto (RF-021), desde o começo do uso. As definições são Hipótese e estão no backlog, T-043. Os
/// dados de um cliente excluído não existem mais, e por isso a exclusão pode diminuir os números.
/// </summary>
/// <param name="ReactivatedContacts">
/// Clientes que escreveram depois de receber a mensagem de um lote de retomada. Quem só pediu para parar não conta.
/// </param>
/// <param name="VisitsFromReactivation">Quantos deles foram para a etapa Visita depois dessa resposta.</param>
/// <param name="ProposalsFromReactivation">
/// Quantos deles foram para a etapa Negociação depois dessa resposta. O sistema não guarda propostas, e é nessa etapa
/// que elas acontecem (RN-015).
/// </param>
/// <param name="ActiveDays">Dias em que o corretor escreveu a um cliente ou mudou algo. Só olhar não fica registrado.</param>
/// <param name="MedianFirstResponseSeconds">
/// Da primeira mensagem de quem procurou o corretor até a primeira resposta, da IA ou dele. Vazio enquanto não há
/// nenhuma; quem ainda espera fica de fora.
/// </param>
public record PilotReport(
    int ReactivatedContacts,
    int VisitsFromReactivation,
    int ProposalsFromReactivation,
    int ActiveDays,
    double? MedianFirstResponseSeconds);
