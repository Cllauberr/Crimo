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
    LoggedIn,
    LoginRefused,

    /// <summary>A senha errada que atingiu o limite. Ela não gera também um <see cref="LoginRefused"/>.</summary>
    LoginBlocked,
    LoggedOut,
    StageChanged,
    ReturnedToAi,
    TakenOver,
}
