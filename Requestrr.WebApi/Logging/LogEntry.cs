using System;

namespace Requestrr.WebApi.Logging
{
    public sealed class LogEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public DateTime Timestamp { get; set; }
        public string Level { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public int EventId { get; set; }
        public string Message { get; set; } = string.Empty;
        public string Exception { get; set; }
    }
}
