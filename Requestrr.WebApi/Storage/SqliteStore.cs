using System;
using System.IO;
using Microsoft.Data.Sqlite;
using Requestrr.WebApi.RequestrrBot;

namespace Requestrr.WebApi.Storage
{
    public static class SqliteStore
    {
        private static readonly object Lock = new object();
        private static bool _initialized;

        public static string DatabasePath => Path.Combine(SettingsFile.SettingsFolder, "requestrr.db");

        public static SqliteConnection OpenConnection()
        {
            EnsureCreated();
            var connection = new SqliteConnection($"Data Source={DatabasePath};Cache=Shared");
            connection.Open();
            return connection;
        }

        public static void EnsureCreated()
        {
            lock (Lock)
            {
                if (_initialized)
                    return;

                Directory.CreateDirectory(SettingsFile.SettingsFolder);
                using var connection = new SqliteConnection($"Data Source={DatabasePath};Cache=Shared");
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = @"
CREATE TABLE IF NOT EXISTS Settings (
    Id INTEGER PRIMARY KEY CHECK (Id = 1),
    Payload TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS RequestHistory (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    RequestedAtTicks INTEGER NOT NULL,
    MediaType TEXT,
    MediaTitle TEXT,
    MediaId TEXT,
    ApplicationUrl TEXT,
    Season TEXT,
    UserId TEXT,
    Username TEXT,
    AvatarUrl TEXT,
    Application TEXT
);
CREATE INDEX IF NOT EXISTS IX_RequestHistory_RequestedAtTicks
    ON RequestHistory (RequestedAtTicks DESC);
CREATE TABLE IF NOT EXISTS Logs (
    Id TEXT PRIMARY KEY,
    TimestampTicks INTEGER NOT NULL,
    Level TEXT NOT NULL,
    Category TEXT NOT NULL,
    EventId INTEGER NOT NULL,
    Message TEXT NOT NULL,
    Exception TEXT
);
CREATE INDEX IF NOT EXISTS IX_Logs_TimestampTicks ON Logs (TimestampTicks DESC);
CREATE INDEX IF NOT EXISTS IX_Logs_Level ON Logs (Level);
CREATE INDEX IF NOT EXISTS IX_Logs_Category ON Logs (Category);
CREATE TABLE IF NOT EXISTS Notifications (
    Id INTEGER PRIMARY KEY CHECK (Id = 1),
    Payload TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS SeerrUserMappings (
    ExternalId TEXT PRIMARY KEY,
    UserId INTEGER NOT NULL,
    DisplayName TEXT,
    Avatar TEXT,
    UpdatedAt TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS IX_SeerrUserMappings_UserId ON SeerrUserMappings (UserId);
CREATE TABLE IF NOT EXISTS Maintenance (
    Name TEXT PRIMARY KEY,
    LastRunUtcTicks INTEGER NOT NULL
);
";
                command.ExecuteNonQuery();

                using var legacyTableCheck = connection.CreateCommand();
                legacyTableCheck.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'OverseerrUserMappings'";
                if (legacyTableCheck.ExecuteScalar() != null)
                {
                    using var migrateMappings = connection.CreateCommand();
                    migrateMappings.CommandText = @"
INSERT OR IGNORE INTO SeerrUserMappings (ExternalId, UserId, DisplayName, Avatar, UpdatedAt)
SELECT ExternalId, UserId, DisplayName, Avatar, UpdatedAt
FROM OverseerrUserMappings;
DROP TABLE OverseerrUserMappings;";
                    migrateMappings.ExecuteNonQuery();
                }

                _initialized = true;
            }
        }

        public static bool OptimizeIfDue(TimeSpan interval)
        {
            using var connection = OpenConnection();
            using var read = connection.CreateCommand();
            read.CommandText = "SELECT LastRunUtcTicks FROM Maintenance WHERE Name = 'sqlite-optimize'";
            var lastValue = read.ExecuteScalar();
            if (lastValue != null && lastValue != DBNull.Value &&
                DateTime.UtcNow - new DateTime(Convert.ToInt64(lastValue), DateTimeKind.Utc) < interval)
                return false;

            using var optimize = connection.CreateCommand();
            optimize.CommandText = "PRAGMA optimize";
            optimize.ExecuteNonQuery();

            using var update = connection.CreateCommand();
            update.CommandText = @"INSERT INTO Maintenance (Name, LastRunUtcTicks)
                VALUES ('sqlite-optimize', $lastRun)
                ON CONFLICT(Name) DO UPDATE SET LastRunUtcTicks = excluded.LastRunUtcTicks";
            update.Parameters.AddWithValue("$lastRun", DateTime.UtcNow.Ticks);
            update.ExecuteNonQuery();
            return true;
        }
    }
}
