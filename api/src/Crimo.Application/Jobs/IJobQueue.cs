namespace Crimo.Application.Jobs;

public interface IJobQueue
{
    /// <summary>
    /// Agenda um trabalho. Ele entra na mesma transação do que está sendo gravado: ou ficam os dois, ou nenhum.
    /// Em <paramref name="payload"/> vão só identificadores, nunca texto ou dados do cliente (RNF-010).
    /// </summary>
    void Add(string type, object payload, DateTimeOffset runAt);
}
