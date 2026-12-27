namespace Crimo.Domain.Contacts;

/// <summary>Permissão do cliente para o sistema iniciar conversa (RN-005).</summary>
public enum ConsentStatus
{
    /// <summary>Ninguém perguntou ainda. Vale como falta de aceite.</summary>
    Unknown,
    Granted,

    /// <summary>Pediu para parar de receber mensagens.</summary>
    Revoked,
}
