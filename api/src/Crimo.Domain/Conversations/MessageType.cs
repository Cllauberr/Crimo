namespace Crimo.Domain.Conversations;

public enum MessageType
{
    Text,
    Audio,
    Image,
    Video,
    Document,
    Template,

    /// <summary>Chegou algo que o sistema não sabe mostrar, como localização ou figurinha.</summary>
    Unsupported,
}
