using System;
using Microsoft.Extensions.Logging;

namespace Requestrr.WebApi.Logging
{
    public sealed class PersistentLogProvider : ILoggerProvider
    {
        private readonly LogStore _store;

        public PersistentLogProvider(LogStore store)
        {
            _store = store;
        }

        public ILogger CreateLogger(string categoryName) => new PersistentLogger(categoryName, _store);

        public void Dispose() { }
    }

    internal sealed class PersistentLogger : ILogger
    {
        private readonly string _categoryName;
        private readonly LogStore _store;

        public PersistentLogger(string categoryName, LogStore store)
        {
            _categoryName = categoryName;
            _store = store;
        }

        public IDisposable BeginScope<TState>(TState state) => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            if (!IsEnabled(logLevel) || formatter == null)
                return;

            try
            {
                _store.Add(new LogEntry
                {
                    Timestamp = DateTime.UtcNow,
                    Level = logLevel.ToString(),
                    Category = _categoryName,
                    EventId = eventId.Id,
                    Message = formatter(state, exception),
                    Exception = exception?.ToString()
                });
            }
            catch
            {
                // Logging must never break the request or background operation being logged.
            }
        }

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new NullScope();
            public void Dispose() { }
        }
    }
}
