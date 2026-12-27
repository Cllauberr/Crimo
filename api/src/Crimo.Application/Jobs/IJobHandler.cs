using System.Text.Json;

namespace Crimo.Application.Jobs;

/// <summary>
/// Faz um tipo de trabalho. O mesmo trabalho pode rodar mais de uma vez, por exemplo se o servidor cair
/// no meio, então repetir não pode duplicar o resultado.
/// </summary>
public interface IJobHandler
{
    string Type { get; }

    Task HandleAsync(JsonElement payload, CancellationToken cancellationToken);

    /// <summary>Chamado quando as tentativas acabam, para o trabalho não sumir sem ninguém saber.</summary>
    Task GiveUpAsync(JsonElement payload, CancellationToken cancellationToken);
}
