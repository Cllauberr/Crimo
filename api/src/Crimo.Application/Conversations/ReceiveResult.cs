namespace Crimo.Application.Conversations;

public enum ReceiveResult
{
    Received,

    /// <summary>Nenhum corretor usa o número que recebeu as mensagens.</summary>
    UnknownNumber,
}
