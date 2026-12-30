using Crimo.Domain.Audit;
using Crimo.Infrastructure.Identity;

namespace Crimo.Api.Auth;

/// <summary>Registro de acesso no histórico, sem e-mail, senha, endereço de rede nem código de sessão.</summary>
public static class AccessRecord
{
    public static AuditEntry Create(Guid brokerId, AuditAction action, TimeProvider clock) => new()
    {
        BrokerId = brokerId,
        // Não há como saber quem digitou, e como corretor o registro contaria como dia de uso nos indicadores.
        Actor = AuditActor.System,
        Action = action,
        Entity = nameof(Broker),
        EntityId = brokerId,
        OccurredAt = clock.GetUtcNow(),
    };
}
