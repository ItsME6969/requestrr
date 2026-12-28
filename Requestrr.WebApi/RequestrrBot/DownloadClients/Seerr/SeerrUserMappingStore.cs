using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using Requestrr.WebApi.RequestrrBot;
using Requestrr.WebApi.Storage;

namespace Requestrr.WebApi.RequestrrBot.DownloadClients.Seerr
{
    public class SeerrUserMapping
    {
        public string ExternalId { get; set; }
        public int UserId { get; set; }
        public string DisplayName { get; set; }
        public string Avatar { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class SeerrUserMappingStore
    {
        private readonly object _lock = new object();
        private string FilePath => Path.Combine(SettingsFile.SettingsFolder, "seerr-discord-users.json");

        public SeerrUserMappingStore() => MigrateJsonIfNeeded();

        public IReadOnlyList<SeerrUserMapping> Read()
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT ExternalId, UserId, DisplayName, Avatar, UpdatedAt FROM SeerrUserMappings ORDER BY ExternalId";
                var mappings = new List<SeerrUserMapping>();
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    mappings.Add(ReadMapping(reader));
                return mappings;
            }
        }

        public void Replace(IEnumerable<SeerrUserMapping> mappings)
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var transaction = connection.BeginTransaction();
                using (var clear = connection.CreateCommand())
                {
                    clear.Transaction = transaction;
                    clear.CommandText = "DELETE FROM SeerrUserMappings";
                    clear.ExecuteNonQuery();
                }
                foreach (var mapping in mappings)
                    Insert(connection, transaction, mapping);
                transaction.Commit();
            }
        }

        public void Upsert(SeerrUserMapping mapping)
        {
            lock (_lock)
            {
                using var connection = SqliteStore.OpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = @"INSERT OR REPLACE INTO SeerrUserMappings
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
            count.CommandText = "SELECT COUNT(*) FROM SeerrUserMappings";
            if (Convert.ToInt32(count.ExecuteScalar()) > 0) return;
            var mappings = JsonConvert.DeserializeObject<List<SeerrUserMapping>>(File.ReadAllText(FilePath)) ?? new List<SeerrUserMapping>();
            using var transaction = connection.BeginTransaction();
            foreach (var mapping in mappings) Insert(connection, transaction, mapping);
            transaction.Commit();
            File.Move(FilePath, FilePath + ".legacy", true);
        }

        private static SeerrUserMapping ReadMapping(SqliteDataReader reader) => new SeerrUserMapping
        {
            ExternalId = reader.GetString(0), UserId = reader.GetInt32(1), DisplayName = ReadString(reader, 2),
            Avatar = ReadString(reader, 3), UpdatedAt = DateTime.Parse(reader.GetString(4), null, System.Globalization.DateTimeStyles.RoundtripKind)
        };

        private static string ReadString(SqliteDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);

        private static void Insert(SqliteConnection connection, SqliteTransaction transaction, SeerrUserMapping mapping)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = @"INSERT OR REPLACE INTO SeerrUserMappings
                (ExternalId, UserId, DisplayName, Avatar, UpdatedAt)
                VALUES ($externalId, $userId, $displayName, $avatar, $updatedAt)";
            AddParameters(command, mapping);
            command.ExecuteNonQuery();
        }

        private static void AddParameters(SqliteCommand command, SeerrUserMapping mapping)
        {
            command.Parameters.AddWithValue("$externalId", mapping.ExternalId ?? string.Empty);
            command.Parameters.AddWithValue("$userId", mapping.UserId);
            command.Parameters.AddWithValue("$displayName", (object)mapping.DisplayName ?? DBNull.Value);
            command.Parameters.AddWithValue("$avatar", (object)mapping.Avatar ?? DBNull.Value);
            command.Parameters.AddWithValue("$updatedAt", mapping.UpdatedAt.ToUniversalTime().ToString("O"));
        }
    }
}
