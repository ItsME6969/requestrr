using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Requestrr.WebApi.RequestrrBot.Notifications.TvShows;
using Requestrr.WebApi.Storage;

namespace Requestrr.WebApi.RequestrrBot
{
    public static class NotificationsFile
    {
        private static readonly object _lock = new object();
        public const string _notificationFile = "notifications.json";
        public static string FilePath => Path.Combine(SettingsFile.SettingsFolder, _notificationFile);
        public static dynamic _cachedNotifications = null;

        public static void Initialize(string templatePath)
        {
            lock (_lock)
            {
                SqliteStore.EnsureCreated();
                if (_cachedNotifications != null) return;
                using var connection = SqliteStore.OpenConnection();
                using var read = connection.CreateCommand();
                read.CommandText = "SELECT Payload FROM Notifications WHERE Id = 1";
                var payload = read.ExecuteScalar() as string;
                if (string.IsNullOrWhiteSpace(payload))
                {
                    if (File.Exists(FilePath))
                    {
                        payload = File.ReadAllText(FilePath);
                        File.Move(FilePath, FilePath + ".legacy", true);
                    }
                    else
                    {
                        payload = File.ReadAllText(templatePath);
                    }
                    using var insert = connection.CreateCommand();
                    insert.CommandText = "INSERT INTO Notifications (Id, Payload, UpdatedAt) VALUES (1, $payload, $updatedAt)";
                    insert.Parameters.AddWithValue("$payload", payload);
                    insert.Parameters.AddWithValue("$updatedAt", DateTime.UtcNow.ToString("O"));
                    insert.ExecuteNonQuery();
                }
                _cachedNotifications = JObject.Parse(payload);
            }
        }

        public static dynamic Read()
        {
            lock (_lock)
            {
                if (_cachedNotifications == null)
                {
                    using var connection = SqliteStore.OpenConnection();
                    using var command = connection.CreateCommand();
                    command.CommandText = "SELECT Payload FROM Notifications WHERE Id = 1";
                    _cachedNotifications = JObject.Parse((string)command.ExecuteScalar());
                }
                return _cachedNotifications;
            }
        }

        public static void ClearAllTvShowNotifications() { lock (_lock) { _cachedNotifications.TvShows = JToken.FromObject(Array.Empty<int>()); Save(); } }
        public static void ClearAllMovieNotifications() { lock (_lock) { _cachedNotifications.Movies = JToken.FromObject(Array.Empty<int>()); Save(); } }
        public static void ClearAllMusicNotifications() { lock (_lock) { _cachedNotifications.Music = JToken.FromObject(Array.Empty<int>()); Save(); } }

        public static void WriteMovies(Dictionary<string, int[]> moviesNotifications)
        {
            lock (_lock)
            {
                _cachedNotifications.Movies = JToken.FromObject(moviesNotifications.Select(x => new { UserId = x.Key, MovieIds = x.Value }).ToArray());
                Save();
            }
        }

        public static void WriteTvShows(Dictionary<string, TvShowNotification[]> tvShowsNotifications)
        {
            lock (_lock)
            {
                _cachedNotifications.TvShows = JToken.FromObject(tvShowsNotifications.Select(x => new
                {
                    UserId = x.Key,
                    Notifications = x.Value.Select(n => new { TvShowId = n.TvShowId, SeasonNumber = n.SeasonNumber, IsPermanent = n is FutureSeasonsNotification ? 1 : 0 }).ToArray()
                }).ToArray());
                Save();
            }
        }

        public static void WriteMusicArtist(Dictionary<string, string[]> musicNotifications)
        {
            lock (_lock)
            {
                _cachedNotifications.Music = JToken.FromObject(musicNotifications.Select(x => new { UserId = x.Key, MusicArtistId = x.Value }).ToArray());
                Save();
            }
        }

        private static void Save()
        {
            using var connection = SqliteStore.OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE Notifications SET Payload = $payload, UpdatedAt = $updatedAt WHERE Id = 1";
            command.Parameters.AddWithValue("$payload", JsonConvert.SerializeObject(_cachedNotifications));
            command.Parameters.AddWithValue("$updatedAt", DateTime.UtcNow.ToString("O"));
            command.ExecuteNonQuery();
        }
    }
}
