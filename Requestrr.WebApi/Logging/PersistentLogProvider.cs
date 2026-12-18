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
                var message = formatter(state, exception);

                // A number of older call sites append ex.Message even when the
                // exception is already supplied to the logger. Keep the stored
                // message useful without losing the full exception below it.
                if (exception != null && !string.IsNullOrWhiteSpace(message) && !string.IsNullOrWhiteSpace(exception.Message) && message.EndsWith(exception.Message, StringComparison.Ordinal))
                {
                    message = message.Substring(0, message.Length - exception.Message.Length).TrimEnd(' ', ':');
                }

                _store.Add(new LogEntry
                {
                    Timestamp = DateTime.UtcNow,
                    Level = logLevel.ToString(),
                    Category = _categoryName,
                    EventId = eventId.Id,
                    Message = message,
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
