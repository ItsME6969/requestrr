using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using Microsoft.Data.Sqlite;
using Requestrr.WebApi.RequestrrBot;
using Requestrr.WebApi.Storage;

namespace Requestrr.WebApi.Logging
{
    public sealed class LogStore
    {
        public const int MaximumEntries = 25000;
        private readonly object _lock = new object();
        private readonly Dictionary<Guid, Channel<LogSocketMessage>> _subscribers = new Dictionary<Guid, Channel<LogSocketMessage>>();
        private readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
        private readonly string _filePath;

        public LogStore()
        {
            Directory.CreateDirectory(SettingsFile.SettingsFolder);
            _filePath = Path.Combine(SettingsFile.SettingsFolder, "requestrr-logs.jsonl");
            MigrateJsonIfNeeded();
        }

        public void Add(LogEntry entry)
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = @"INSERT OR REPLACE INTO Logs
                    (Id, TimestampTicks, Level, Category, EventId, Message, Exception)
                    VALUES ($id, $timestamp, $level, $category, $eventId, $message, $exception)";
                AddParameters(command, entry);
                command.ExecuteNonQuery();
                Trim(connection);
                foreach (var subscriber in _subscribers.Values)
                    subscriber.Writer.TryWrite(LogSocketMessage.EntryMessage(entry));
            }
        }

        public LogPage GetPage(int skip, int take, string level, string category, string search, DateTime? from, DateTime? to)
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var count = connection.CreateCommand();
                count.CommandText = @"SELECT COUNT(*) FROM Logs WHERE
                    ($level IS NULL OR lower(Level) = lower($level)) AND
                    ($category IS NULL OR instr(lower(Category), lower($category)) > 0) AND
                    ($search IS NULL OR instr(lower(Message), lower($search)) > 0 OR instr(lower(coalesce(Exception, '')), lower($search)) > 0) AND
                    ($from IS NULL OR TimestampTicks >= $from) AND ($to IS NULL OR TimestampTicks <= $to)";
                AddFilterParameters(count, level, category, search, from, to);
                var total = Convert.ToInt32(count.ExecuteScalar());

                using var command = connection.CreateCommand();
                command.CommandText = @"SELECT Id, TimestampTicks, Level, Category, EventId, Message, Exception
                    FROM Logs WHERE
                    ($level IS NULL OR lower(Level) = lower($level)) AND
                    ($category IS NULL OR instr(lower(Category), lower($category)) > 0) AND
                    ($search IS NULL OR instr(lower(Message), lower($search)) > 0 OR instr(lower(coalesce(Exception, '')), lower($search)) > 0) AND
                    ($from IS NULL OR TimestampTicks >= $from) AND ($to IS NULL OR TimestampTicks <= $to)
                    ORDER BY TimestampTicks DESC LIMIT $take OFFSET $skip";
                AddFilterParameters(command, level, category, search, from, to);
                command.Parameters.AddWithValue("$take", Math.Max(0, take));
                command.Parameters.AddWithValue("$skip", Math.Max(0, skip));
                var entries = new List<LogEntry>();
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    entries.Add(new LogEntry { Id = reader.GetString(0), Timestamp = new DateTime(reader.GetInt64(1), DateTimeKind.Utc), Level = reader.GetString(2), Category = reader.GetString(3), EventId = reader.GetInt32(4), Message = reader.GetString(5), Exception = reader.IsDBNull(6) ? null : reader.GetString(6) });
                return new LogPage(entries, total);
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "DELETE FROM Logs";
                command.ExecuteNonQuery();
                foreach (var subscriber in _subscribers.Values)
                    subscriber.Writer.TryWrite(LogSocketMessage.ClearedMessage());
            }
        }

        public LogSubscription Subscribe()
        {
            var channel = Channel.CreateBounded<LogSocketMessage>(new BoundedChannelOptions(256) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true, SingleWriter = false });
            var id = Guid.NewGuid();
            lock (_lock) _subscribers[id] = channel;
            return new LogSubscription(channel.Reader, () =>
            {
                lock (_lock) if (_subscribers.Remove(id)) channel.Writer.TryComplete();
            });
        }

        private void MigrateJsonIfNeeded()
        {
            if (!File.Exists(_filePath)) return;
            using var connection = SqliteStore.OpenConnection();
            using var count = connection.CreateCommand();
            count.CommandText = "SELECT COUNT(*) FROM Logs";
            if (Convert.ToInt32(count.ExecuteScalar()) > 0) return;
            using var transaction = connection.BeginTransaction();
            foreach (var line in File.ReadLines(_filePath))
            {
                try
                {
                    var entry = JsonSerializer.Deserialize<LogEntry>(line, _jsonOptions);
                    if (entry == null) continue;
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;
                    command.CommandText = @"INSERT OR REPLACE INTO Logs (Id, TimestampTicks, Level, Category, EventId, Message, Exception)
                        VALUES ($id, $timestamp, $level, $category, $eventId, $message, $exception)";
                    AddParameters(command, entry);
                    command.ExecuteNonQuery();
                }
                catch (JsonException) { }
            }
            transaction.Commit();
            Trim(connection);
            File.Move(_filePath, _filePath + ".legacy", true);
        }

        private static void Trim(SqliteConnection connection)
        {
            using var count = connection.CreateCommand();
            count.CommandText = "SELECT COUNT(*) FROM Logs";
            var total = Convert.ToInt32(count.ExecuteScalar());
            if (total <= MaximumEntries) return;
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Logs WHERE Id IN (SELECT Id FROM Logs ORDER BY TimestampTicks ASC LIMIT $remove)";
            command.Parameters.AddWithValue("$remove", total - MaximumEntries);
            command.ExecuteNonQuery();
        }

        private static void AddParameters(SqliteCommand command, LogEntry entry)
        {
            command.Parameters.AddWithValue("$id", entry.Id);
            command.Parameters.AddWithValue("$timestamp", entry.Timestamp.ToUniversalTime().Ticks);
            command.Parameters.AddWithValue("$level", entry.Level ?? string.Empty);
            command.Parameters.AddWithValue("$category", entry.Category ?? string.Empty);
            command.Parameters.AddWithValue("$eventId", entry.EventId);
            command.Parameters.AddWithValue("$message", entry.Message ?? string.Empty);
            command.Parameters.AddWithValue("$exception", (object)entry.Exception ?? DBNull.Value);
        }

        private static void AddFilterParameters(SqliteCommand command, string level, string category, string search, DateTime? from, DateTime? to)
        {
            command.Parameters.AddWithValue("$level", (object)level ?? DBNull.Value);
            command.Parameters.AddWithValue("$category", (object)category ?? DBNull.Value);
            command.Parameters.AddWithValue("$search", (object)search ?? DBNull.Value);
            command.Parameters.AddWithValue("$from", (object)(from.HasValue ? from.Value.ToUniversalTime().Ticks : (long?)null) ?? DBNull.Value);
            command.Parameters.AddWithValue("$to", (object)(to.HasValue ? to.Value.ToUniversalTime().Ticks : (long?)null) ?? DBNull.Value);
        }
    }

    public sealed class LogPage
    {
        public LogPage(IReadOnlyList<LogEntry> entries, int total) { Entries = entries; Total = total; }
        public IReadOnlyList<LogEntry> Entries { get; }
        public int Total { get; }
    }

    public sealed class LogSubscription : IDisposable
    {
        private readonly Action _dispose;
        public LogSubscription(ChannelReader<LogSocketMessage> reader, Action dispose) { Reader = reader; _dispose = dispose; }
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
