namespace Crimo.Domain.Audit;

/// <summary>O banco guarda o nome: renomear um valor exige migração das linhas antigas.</summary>
public enum AuditAction
{
    Created,
    Updated,
    Imported,
    Erased,
    ConsentRegistered,
    Confirmed,
    TurnedOn,
    TurnedOff,
    BatchStarted,
    PasswordChanged,
    StageChanged,
    ReturnedToAi,
    TakenOver,
}
