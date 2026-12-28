using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Requestrr.WebApi.Storage;

namespace Requestrr.WebApi.RequestrrBot
{
    public static class SettingsFile
    {
        private static object _lock = new object();

        private const string _settingsFile = "settings.json";
        private static string _settingsFolder = "config";
        private static string _settingsFolderLocation = "./";

        public static bool CommandLineSettings { get; set; } = false;
        public static string SettingsFolder {
            get => Path.Combine(_settingsFolderLocation, _settingsFolder);
            set
            {
                string valueData = Path.IsPathRooted(value) ? value : Program.CombindPath(value).Replace("\\", "/");
                string fullPath = valueData.Length == 0 ? string.Empty : (valueData[valueData.Length - 1] == '/' ? valueData.Substring(0, valueData.Length - 1) : valueData);
                int lastSlash = fullPath.LastIndexOf("/");
                if(lastSlash != -1)
                    lastSlash++;

                _settingsFolderLocation = lastSlash == -1 ? fullPath : fullPath.Substring(0, lastSlash);
                _settingsFolder = lastSlash == -1 ? string.Empty : fullPath.Substring(lastSlash, fullPath.Length - lastSlash);
            }
        }
        public static string FilePath { get => Path.Combine(SettingsFolder, _settingsFile); }

        public static string SettingPath { get => _settingsFolderLocation; }


        public static dynamic _cachedSettings = null;

        public static void Initialize(string templatePath)
        {
            lock (_lock)
            {
                SqliteStore.EnsureCreated();
                if (_cachedSettings != null)
                    return;

                using var connection = SqliteStore.OpenConnection();
                using var readCommand = connection.CreateCommand();
                readCommand.CommandText = "SELECT Payload FROM Settings WHERE Id = 1";
                var payload = readCommand.ExecuteScalar() as string;

                if (string.IsNullOrWhiteSpace(payload))
                {
                    if (File.Exists(FilePath))
                    {
                        SettingsFileUpgrader.Upgrade(FilePath);
                        payload = File.ReadAllText(FilePath);
                        File.Move(FilePath, FilePath + ".legacy", true);
                    }
                    else
                    {
                        payload = File.ReadAllText(templatePath).Replace("[PRIVATEKEY]", Guid.NewGuid().ToString());
                    }

                    using var insertCommand = connection.CreateCommand();
                    insertCommand.CommandText = "INSERT INTO Settings (Id, Payload, UpdatedAt) VALUES (1, $payload, $updatedAt)";
                    insertCommand.Parameters.AddWithValue("$payload", payload);
                    insertCommand.Parameters.AddWithValue("$updatedAt", DateTime.UtcNow.ToString("O"));
                    insertCommand.ExecuteNonQuery();
                }

                var settingsJson = JObject.Parse(payload);
                if (MigrateSeerrSettings(settingsJson))
                {
                    payload = JsonConvert.SerializeObject(settingsJson);

                    using var updateCommand = connection.CreateCommand();
                    updateCommand.CommandText = "UPDATE Settings SET Payload = $payload, UpdatedAt = $updatedAt WHERE Id = 1";
                    updateCommand.Parameters.AddWithValue("$payload", payload);
                    updateCommand.Parameters.AddWithValue("$updatedAt", DateTime.UtcNow.ToString("O"));
                    updateCommand.ExecuteNonQuery();
                }

                _cachedSettings = settingsJson;
            }
        }

        private static bool MigrateSeerrSettings(JObject settingsJson)
        {
            var changed = false;
            var downloadClients = settingsJson["DownloadClients"] as JObject;

            if (downloadClients != null
                && downloadClients["Overseerr"] != null
                && downloadClients["Seerr"] == null)
            {
                downloadClients["Seerr"] = downloadClients["Overseerr"];
                downloadClients.Remove("Overseerr");
                changed = true;
            }

            foreach (var sectionName in new[] { "Movies", "TvShows" })
            {
                var section = settingsJson[sectionName] as JObject;
                if (section?["Client"]?.ToString().Equals("Overseerr", StringComparison.InvariantCultureIgnoreCase) == true)
                {
                    section["Client"] = "Seerr";
                    changed = true;
                }
            }

            return changed;
        }

        public static dynamic Read()
        {
            dynamic settings = null;

            lock (_lock)
            {
                if(_cachedSettings == null)
                {
                    using var connection = SqliteStore.OpenConnection();
                    using var command = connection.CreateCommand();
                    command.CommandText = "SELECT Payload FROM Settings WHERE Id = 1";
                    _cachedSettings = JObject.Parse((string)command.ExecuteScalar());
                }

                settings = _cachedSettings;
            }

            return settings;
        }

        public static void Write(Action<dynamic> modifyFunc)
        {
            lock (_lock)
            {
                modifyFunc(_cachedSettings);
                using var connection = SqliteStore.OpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "UPDATE Settings SET Payload = $payload, UpdatedAt = $updatedAt WHERE Id = 1";
                command.Parameters.AddWithValue("$payload", JsonConvert.SerializeObject(_cachedSettings));
                command.Parameters.AddWithValue("$updatedAt", DateTime.UtcNow.ToString("O"));
                command.ExecuteNonQuery();
            }
        }
    }
}
