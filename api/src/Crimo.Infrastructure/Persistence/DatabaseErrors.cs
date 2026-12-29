using System.Data.Common;

namespace Crimo.Infrastructure.Persistence;

public static class DatabaseErrors
{
    /// <summary>O EF às vezes embrulha o erro do banco em outra exceção.</summary>
    public static bool IsDatabaseError(Exception? exception) =>
        exception is not null && (exception is DbException || IsDatabaseError(exception.InnerException));
}
