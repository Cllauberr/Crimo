using System.Data.Common;
using System.Diagnostics;
using System.Text;
using Npgsql;

namespace Crimo.Api;

/// <summary>
/// Tira dos logs o que uma exceção pode citar: nome, telefone ou texto de mensagem (RNF-010). Fica antes de todos
/// os destinos do log e vale também para o que o ASP.NET, o EF e o Npgsql registram.
/// </summary>
public static class SafeLogging
{
    public static IServiceCollection AddSafeLogging(this IServiceCollection services) => services
        .AddSingleton<LoggerFactory>()
        .AddSingleton<ILoggerFactory>(provider => new SafeLoggerFactory(provider.GetRequiredService<LoggerFactory>()));

    private sealed class SafeLoggerFactory(LoggerFactory inner) : ILoggerFactory
    {
        public ILogger CreateLogger(string categoryName) => new SafeLogger(inner.CreateLogger(categoryName));

        public void AddProvider(ILoggerProvider provider) => inner.AddProvider(provider);

        public void Dispose() => inner.Dispose();
    }

    private sealed class SafeLogger(ILogger inner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => inner.BeginScope(state);

        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (exception is null)
            {
                inner.Log(logLevel, eventId, state, exception, formatter);
            }
            else if (inner.IsEnabled(logLevel))
            {
                inner.Log(logLevel, eventId, Describe(state), new SafeException(exception), (text, _) => text);
            }
        }

        /// <summary>
        /// Só o modelo da frase, sem os valores: o EF, por exemplo, põe a exceção inteira dentro da frase.
        /// O código do pedido é o mesmo <c>traceId</c> da resposta de erro.
        /// </summary>
        private static string Describe<TState>(TState state)
        {
            var template = (state as IEnumerable<KeyValuePair<string, object?>>)?
                .FirstOrDefault(item => item.Key == "{OriginalFormat}").Value;

            return $"{template ?? "Erro sem descrição."} Pedido: {Activity.Current?.Id ?? "nenhum"}";
        }
    }

    /// <summary>Tipo, código do banco e local de cada erro, sem a mensagem nem o objeto original.</summary>
    private sealed class SafeException(Exception original) : Exception(Summarize(original))
    {
        private readonly string _text = Write(original);

        public override string ToString() => _text;

        private static string Write(Exception exception)
        {
            var text = new StringBuilder(Summarize(exception)).AppendLine().Append(exception.StackTrace);
            IEnumerable<Exception?> causes = exception is AggregateException many
                ? many.InnerExceptions
                : new[] { exception.InnerException };

            foreach (var cause in causes.OfType<Exception>())
            {
                text.AppendLine().Append(" ---> ").Append(Write(cause));
            }

            return text.ToString();
        }

        private static string Summarize(Exception exception) => exception switch
        {
            PostgresException error => $"{error.GetType()} {error.SqlState} {error.ConstraintName}".TrimEnd(),
            DbException error => $"{error.GetType()} {error.SqlState}".TrimEnd(),
            _ => exception.GetType().ToString(),
        };
    }
}
