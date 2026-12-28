using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using Requestrr.WebApi.RequestrrBot;
using Requestrr.WebApi.Storage;

namespace Requestrr.WebApi.RequestrrBot.DownloadClients.Overseerr
{
    public class OverseerrUserMapping
    {
        public string ExternalId { get; set; }
        public int UserId { get; set; }
        public string DisplayName { get; set; }
        public string Avatar { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class OverseerrUserMappingStore
    {
        private readonly object _lock = new object();
        private string FilePath => Path.Combine(SettingsFile.SettingsFolder, "overseerr-discord-users.json");

        public OverseerrUserMappingStore() => MigrateJsonIfNeeded();

        public IReadOnlyList<OverseerrUserMapping> Read()
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT ExternalId, UserId, DisplayName, Avatar, UpdatedAt FROM OverseerrUserMappings ORDER BY ExternalId";
                var mappings = new List<OverseerrUserMapping>();
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    mappings.Add(ReadMapping(reader));
                return mappings;
            }
        }

        public void Replace(IEnumerable<OverseerrUserMapping> mappings)
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var transaction = connection.BeginTransaction();
                using (var clear = connection.CreateCommand())
                {
                    clear.Transaction = transaction;
                    clear.CommandText = "DELETE FROM OverseerrUserMappings";
                    clear.ExecuteNonQuery();
                }
                foreach (var mapping in mappings)
                    Insert(connection, transaction, mapping);
                transaction.Commit();
            }
        }

        public void Upsert(OverseerrUserMapping mapping)
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = @"INSERT OR REPLACE INTO OverseerrUserMappings
                    (ExternalId, UserId, DisplayName, Avatar, UpdatedAt)
                    VALUES ($externalId, $userId, $displayName, $avatar, $updatedAt)";
                AddParameters(command, mapping);
                command.ExecuteNonQuery();
            }
        }

        private void MigrateJsonIfNeeded()
        {
            if (!File.Exists(FilePath)) return;
            using var connection = SqliteStore.OpenConnection();
            using var count = connection.CreateCommand();
            count.CommandText = "SELECT COUNT(*) FROM OverseerrUserMappings";
            if (Convert.ToInt32(count.ExecuteScalar()) > 0) return;
            var mappings = JsonConvert.DeserializeObject<List<OverseerrUserMapping>>(File.ReadAllText(FilePath)) ?? new List<OverseerrUserMapping>();
            using var transaction = connection.BeginTransaction();
            foreach (var mapping in mappings) Insert(connection, transaction, mapping);
            transaction.Commit();
            File.Move(FilePath, FilePath + ".legacy", true);
        }

        private static OverseerrUserMapping ReadMapping(SqliteDataReader reader) => new OverseerrUserMapping
        {
            ExternalId = reader.GetString(0), UserId = reader.GetInt32(1), DisplayName = ReadString(reader, 2),
            Avatar = ReadString(reader, 3), UpdatedAt = DateTime.Parse(reader.GetString(4), null, System.Globalization.DateTimeStyles.RoundtripKind)
        };

        private static string ReadString(SqliteDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);

        private static void Insert(SqliteConnection connection, SqliteTransaction transaction, OverseerrUserMapping mapping)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = @"INSERT OR REPLACE INTO OverseerrUserMappings
                (ExternalId, UserId, DisplayName, Avatar, UpdatedAt)
                VALUES ($externalId, $userId, $displayName, $avatar, $updatedAt)";
            AddParameters(command, mapping);
            command.ExecuteNonQuery();
        }

        private static void AddParameters(SqliteCommand command, OverseerrUserMapping mapping)
        {
            command.Parameters.AddWithValue("$externalId", mapping.ExternalId ?? string.Empty);
            command.Parameters.AddWithValue("$userId", mapping.UserId);
            command.Parameters.AddWithValue("$displayName", (object)mapping.DisplayName ?? DBNull.Value);
            command.Parameters.AddWithValue("$avatar", (object)mapping.Avatar ?? DBNull.Value);
            command.Parameters.AddWithValue("$updatedAt", mapping.UpdatedAt.ToUniversalTime().ToString("O"));
        }
    }
}
