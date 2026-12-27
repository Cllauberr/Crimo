using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

public abstract record SaveNextActionResult
{
    public sealed record Saved(NextAction Action) : SaveNextActionResult;

    public sealed record NotFound : SaveNextActionResult;

    /// <summary>Concluída ou cancelada não muda mais.</summary>
    public sealed record AlreadyClosed : SaveNextActionResult;

    /// <summary>Encerrar deixaria um cliente ativo sem próxima ação (RN-002).</summary>
    public sealed record IsTheOnlyOne : SaveNextActionResult;

    /// <summary>Quem recusou mensagens não pode ter retomada (RN-005).</summary>
    public sealed record ConsentRevoked : SaveNextActionResult;
}
