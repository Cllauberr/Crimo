namespace Crimo.Application.Notifications;

/// <summary>
/// Aparece na tela bloqueada e passa por serviço de terceiros: nunca leva nome, telefone nem conversa do cliente.
/// </summary>
/// <param name="Path">Página que abre ao tocar.</param>
/// <param name="Tag">Um aviso novo com a mesma marca substitui o anterior no aparelho.</param>
public record PushNotification(string Title, string Body, string Path, string Tag);
