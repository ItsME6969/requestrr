using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Requestrr.WebApi.RequestrrBot;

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

        public IReadOnlyList<OverseerrUserMapping> Read()
        {
            lock (_lock)
            {
                if (!File.Exists(FilePath))
                    return Array.Empty<OverseerrUserMapping>();

                return JsonConvert.DeserializeObject<List<OverseerrUserMapping>>(File.ReadAllText(FilePath))
                    ?? new List<OverseerrUserMapping>();
            }
        }

        public void Replace(IEnumerable<OverseerrUserMapping> mappings)
        {
            lock (_lock)
            {
                Write(mappings);
            }
        }

        public void Upsert(OverseerrUserMapping mapping)
        {
            lock (_lock)
            {
                var mappings = Read().Where(x => !string.Equals(x.ExternalId, mapping.ExternalId, StringComparison.Ordinal)).ToList();
                mappings.Add(mapping);
                Write(mappings);
            }
        }

        private void Write(IEnumerable<OverseerrUserMapping> mappings)
        {
            var directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            File.WriteAllText(FilePath, JsonConvert.SerializeObject(mappings.OrderBy(x => x.ExternalId).ToArray()));
        }
    }
}
