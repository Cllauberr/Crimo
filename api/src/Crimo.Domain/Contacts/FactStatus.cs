namespace Crimo.Domain.Contacts;

public enum FactStatus
{
    /// <summary>O cliente disse.</summary>
    Declared,

    /// <summary>O corretor confirmou ou corrigiu. Só ele troca.</summary>
    Confirmed,

    /// <summary>O cliente disse algo diferente do que o corretor confirmou. Espera o corretor decidir.</summary>
    Conflict,

    /// <summary>Outro valor tomou o lugar. Fica guardado como histórico.</summary>
    Superseded,
}
