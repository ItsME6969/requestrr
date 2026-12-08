using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using Requestrr.WebApi.RequestrrBot;

namespace Requestrr.WebApi.Logging
{
    public sealed class LogStore
    {
        public const int MaximumEntries = 25000;

        private readonly object _lock = new object();
        private readonly List<LogEntry> _entries = new List<LogEntry>();
        private readonly Dictionary<Guid, Channel<LogSocketMessage>> _subscribers = new Dictionary<Guid, Channel<LogSocketMessage>>();
        private readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
        private readonly string _filePath;

        public LogStore()
        {
            Directory.CreateDirectory(SettingsFile.SettingsFolder);
            _filePath = Path.Combine(SettingsFile.SettingsFolder, "requestrr-logs.jsonl");
            Load();
        }

        public void Add(LogEntry entry)
        {
            lock (_lock)
            {
                _entries.Add(entry);
                if (_entries.Count > MaximumEntries)
                {
                    _entries.RemoveRange(0, _entries.Count - MaximumEntries);
                    RewriteFile();
                }
                else
                {
                    AppendToFile(entry);
                }

                foreach (var subscriber in _subscribers.Values)
                {
                    subscriber.Writer.TryWrite(LogSocketMessage.EntryMessage(entry));
                }
            }
        }

        public LogPage GetPage(int skip, int take, string level, string category, string search, DateTime? from, DateTime? to)
        {
            lock (_lock)
            {
                var filtered = _entries
                    .Where(x => string.IsNullOrWhiteSpace(level) || string.Equals(x.Level, level, StringComparison.OrdinalIgnoreCase))
                    .Where(x => string.IsNullOrWhiteSpace(category) || x.Category.IndexOf(category, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Where(x => string.IsNullOrWhiteSpace(search) || x.Message.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 || (x.Exception?.IndexOf(search, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0)
                    .Where(x => !from.HasValue || x.Timestamp >= from.Value.ToUniversalTime())
                    .Where(x => !to.HasValue || x.Timestamp <= to.Value.ToUniversalTime())
                    .OrderByDescending(x => x.Timestamp)
                    .ToList();

                return new LogPage(filtered.Skip(skip).Take(take).ToList(), filtered.Count);
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _entries.Clear();
                File.WriteAllText(_filePath, string.Empty, Encoding.UTF8);
                foreach (var subscriber in _subscribers.Values)
                {
                    subscriber.Writer.TryWrite(LogSocketMessage.ClearedMessage());
                }
            }
        }

        public LogSubscription Subscribe()
        {
            var channel = Channel.CreateBounded<LogSocketMessage>(new BoundedChannelOptions(256)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false
            });
            var id = Guid.NewGuid();
            lock (_lock)
            {
                _subscribers[id] = channel;
            }

            return new LogSubscription(channel.Reader, () =>
            {
                lock (_lock)
                {
                    if (_subscribers.Remove(id))
                    {
                        channel.Writer.TryComplete();
                    }
                }
            });
        }

        private void Load()
        {
            if (!File.Exists(_filePath))
                return;

            foreach (var line in File.ReadLines(_filePath))
            {
                try
                {
                    var entry = JsonSerializer.Deserialize<LogEntry>(line, _jsonOptions);
                    if (entry != null)
                        _entries.Add(entry);
                }
                catch (JsonException)
                {
                    // Ignore a truncated or malformed line so one bad log does not prevent startup.
                }
            }

            if (_entries.Count > MaximumEntries)
            {
                _entries.RemoveRange(0, _entries.Count - MaximumEntries);
                RewriteFile();
            }
        }

        private void AppendToFile(LogEntry entry)
        {
            File.AppendAllText(_filePath, JsonSerializer.Serialize(entry, _jsonOptions) + Environment.NewLine, Encoding.UTF8);
        }

        private void RewriteFile()
        {
            var temporaryPath = _filePath + ".tmp";
            File.WriteAllLines(temporaryPath, _entries.Select(x => JsonSerializer.Serialize(x, _jsonOptions)), Encoding.UTF8);
            File.Move(temporaryPath, _filePath, true);
        }
    }

    public sealed class LogPage
    {
        public LogPage(IReadOnlyList<LogEntry> entries, int total)
        {
            Entries = entries;
            Total = total;
        }

        public IReadOnlyList<LogEntry> Entries { get; }
        public int Total { get; }
    }

    public sealed class LogSubscription : IDisposable
    {
        private readonly Action _dispose;

        public LogSubscription(ChannelReader<LogSocketMessage> reader, Action dispose)
        {
            Reader = reader;
            _dispose = dispose;
        }

        public ChannelReader<LogSocketMessage> Reader { get; }

        public void Dispose() => _dispose();
    }

    public sealed class LogSocketMessage
    {
        public string Type { get; set; } = string.Empty;
        public LogEntry Entry { get; set; }

        public static LogSocketMessage EntryMessage(LogEntry entry) => new LogSocketMessage { Type = "entry", Entry = entry };
        public static LogSocketMessage ClearedMessage() => new LogSocketMessage { Type = "cleared" };
    }
}
