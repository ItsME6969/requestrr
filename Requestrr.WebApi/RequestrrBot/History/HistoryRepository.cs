using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using Requestrr.WebApi.Storage;

namespace Requestrr.WebApi.RequestrrBot.History
{
    public class HistoryRepository
    {
        private readonly object _lock = new object();
        private readonly DiscordAvatarCache _avatarCache;
        private string FilePath => Path.Combine(SettingsFile.SettingsFolder, "request-history.json");

        public HistoryRepository(DiscordAvatarCache avatarCache)
        {
            _avatarCache = avatarCache;
            MigrateJsonIfNeeded();
        }

        public IReadOnlyList<RequestHistoryEntry> GetAll() => GetPage(0, int.MaxValue).Entries;

        public IReadOnlyList<(string UserId, string AvatarUrl)> GetLatestAvatarSources()
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = @"SELECT UserId, AvatarUrl FROM RequestHistory
                    WHERE UserId IS NOT NULL AND UserId <> '' AND AvatarUrl IS NOT NULL AND AvatarUrl <> ''
                    ORDER BY RequestedAtTicks DESC, Id DESC";
                var sources = new List<(string UserId, string AvatarUrl)>();
                var seenUsers = new HashSet<string>();
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var userId = ReadString(reader, 0);
                    if (seenUsers.Add(userId))
                        sources.Add((userId, ReadString(reader, 1)));
                }

                return sources;
            }
        }

        public async Task BackfillAvatarsAsync(CancellationToken cancellationToken)
        {
            foreach (var source in GetLatestAvatarSources())
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _avatarCache.EnsureCachedAsync(source.UserId, source.AvatarUrl, cancellationToken);
            }
        }

        public bool IsAvatarBackfillCompleted()
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT 1 FROM Maintenance WHERE Name = 'discord-avatar-history-backfill'";
                return command.ExecuteScalar() != null;
            }
        }

        public void MarkAvatarBackfillCompleted()
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = @"INSERT OR IGNORE INTO Maintenance (Name, LastRunUtcTicks)
                    VALUES ('discord-avatar-history-backfill', $lastRun)";
                command.Parameters.AddWithValue("$lastRun", DateTime.UtcNow.Ticks);
                command.ExecuteNonQuery();
            }
        }

        public HistoryPage GetPage(int skip, int take)
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var countCommand = connection.CreateCommand();
                countCommand.CommandText = "SELECT COUNT(*) FROM RequestHistory";
                var total = Convert.ToInt32(countCommand.ExecuteScalar());
                using var command = connection.CreateCommand();
                command.CommandText = @"SELECT Id, RequestedAtTicks, MediaType, MediaTitle, MediaId, ApplicationUrl, Season,
                    UserId, Username, AvatarUrl, Application FROM RequestHistory
                    ORDER BY RequestedAtTicks DESC, Id DESC LIMIT $take OFFSET $skip";
                command.Parameters.AddWithValue("$take", Math.Max(0, take));
                command.Parameters.AddWithValue("$skip", Math.Max(0, skip));
                var entries = new List<RequestHistoryEntry>();
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    entries.Add(ReadEntry(reader));
                return new HistoryPage { Entries = entries, Total = total };
            }
        }

        public HistoryPage GetPageBefore(long beforeTicks, long beforeId, int take)
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var countCommand = connection.CreateCommand();
                countCommand.CommandText = "SELECT COUNT(*) FROM RequestHistory";
                var total = Convert.ToInt32(countCommand.ExecuteScalar());
                using var command = connection.CreateCommand();
                command.CommandText = @"SELECT Id, RequestedAtTicks, MediaType, MediaTitle, MediaId, ApplicationUrl, Season,
                    UserId, Username, AvatarUrl, Application FROM RequestHistory
                    WHERE RequestedAtTicks < $beforeTicks OR (RequestedAtTicks = $beforeTicks AND Id < $beforeId)
                    ORDER BY RequestedAtTicks DESC, Id DESC LIMIT $take";
                command.Parameters.AddWithValue("$beforeTicks", beforeTicks);
                command.Parameters.AddWithValue("$beforeId", beforeId);
                command.Parameters.AddWithValue("$take", Math.Max(0, take) + 1);
                var entries = new List<RequestHistoryEntry>();
                using var reader = command.ExecuteReader();
                while (reader.Read()) entries.Add(ReadEntry(reader));
                var hasMore = entries.Count > take;
                if (hasMore) entries.RemoveAt(entries.Count - 1);
                return new HistoryPage { Entries = entries, Total = total, HasMore = hasMore };
            }
        }

        public void Add(RequestHistoryEntry entry)
        {
            // Cache failures must never prevent a completed request from being recorded.
            _avatarCache.EnsureCachedAsync(entry.UserId, entry.AvatarUrl).GetAwaiter().GetResult();
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = @"INSERT INTO RequestHistory
                    (RequestedAtTicks, MediaType, MediaTitle, MediaId, ApplicationUrl, Season, UserId, Username, AvatarUrl, Application)
                    VALUES ($requestedAt, $mediaType, $mediaTitle, $mediaId, $applicationUrl, $season, $userId, $username, $avatarUrl, $application)";
                AddParameters(command, entry);
                command.ExecuteNonQuery();
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "DELETE FROM RequestHistory";
                command.ExecuteNonQuery();
            }
        }

        private void MigrateJsonIfNeeded()
        {
            if (!File.Exists(FilePath)) return;
            using var connection = SqliteStore.OpenConnection();
            using var countCommand = connection.CreateCommand();
            countCommand.CommandText = "SELECT COUNT(*) FROM RequestHistory";
            if (Convert.ToInt32(countCommand.ExecuteScalar()) > 0) return;
            var entries = JsonConvert.DeserializeObject<List<RequestHistoryEntry>>(File.ReadAllText(FilePath)) ?? new List<RequestHistoryEntry>();
            using var transaction = connection.BeginTransaction();
            foreach (var entry in entries)
            {
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = @"INSERT INTO RequestHistory
                    (RequestedAtTicks, MediaType, MediaTitle, MediaId, ApplicationUrl, Season, UserId, Username, AvatarUrl, Application)
                    VALUES ($requestedAt, $mediaType, $mediaTitle, $mediaId, $applicationUrl, $season, $userId, $username, $avatarUrl, $application)";
                AddParameters(command, entry);
                command.ExecuteNonQuery();
            }
            transaction.Commit();
            File.Move(FilePath, FilePath + ".legacy", true);
        }

        private static RequestHistoryEntry ReadEntry(SqliteDataReader reader) => new RequestHistoryEntry
        {
            Id = reader.GetInt64(0), RequestedAt = new DateTime(reader.GetInt64(1), DateTimeKind.Utc),
            MediaType = ReadString(reader, 2), MediaTitle = ReadString(reader, 3), MediaId = ReadString(reader, 4),
            ApplicationUrl = ReadString(reader, 5), Season = ReadString(reader, 6), UserId = ReadString(reader, 7),
            Username = ReadString(reader, 8), AvatarUrl = ReadString(reader, 9), Application = ReadString(reader, 10)
        };

        private static string ReadString(SqliteDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);

        private static void AddParameters(SqliteCommand command, RequestHistoryEntry entry)
        {
            command.Parameters.AddWithValue("$requestedAt", entry.RequestedAt.ToUniversalTime().Ticks);
            command.Parameters.AddWithValue("$mediaType", (object)entry.MediaType ?? DBNull.Value);
            command.Parameters.AddWithValue("$mediaTitle", (object)entry.MediaTitle ?? DBNull.Value);
            command.Parameters.AddWithValue("$mediaId", (object)entry.MediaId ?? DBNull.Value);
            command.Parameters.AddWithValue("$applicationUrl", (object)entry.ApplicationUrl ?? DBNull.Value);
            command.Parameters.AddWithValue("$season", (object)entry.Season ?? DBNull.Value);
            command.Parameters.AddWithValue("$userId", (object)entry.UserId ?? DBNull.Value);
            command.Parameters.AddWithValue("$username", (object)entry.Username ?? DBNull.Value);
            command.Parameters.AddWithValue("$avatarUrl", (object)entry.AvatarUrl ?? DBNull.Value);
            command.Parameters.AddWithValue("$application", (object)entry.Application ?? DBNull.Value);
        }
    }

    public class HistoryPage
    {
        public IReadOnlyList<RequestHistoryEntry> Entries { get; set; }
        public int Total { get; set; }
        public bool HasMore { get; set; }
    }
}
