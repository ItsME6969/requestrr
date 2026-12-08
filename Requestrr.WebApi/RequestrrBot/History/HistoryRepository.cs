using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Requestrr.WebApi.RequestrrBot;

namespace Requestrr.WebApi.RequestrrBot.History
{
    public class HistoryRepository
    {
        private readonly object _lock = new object();
        private string FilePath => Path.Combine(SettingsFile.SettingsFolder, "request-history.json");

        public IReadOnlyList<RequestHistoryEntry> GetAll()
        {
            lock (_lock)
            {
                return Read().OrderByDescending(x => x.RequestedAt).ToArray();
            }
        }

        public HistoryPage GetPage(int skip, int take)
        {
            lock (_lock)
            {
                var entries = Read().OrderByDescending(x => x.RequestedAt).ToArray();
                return new HistoryPage
                {
                    Entries = entries.Skip(skip).Take(take).ToArray(),
                    Total = entries.Length
                };
            }
        }

        public void Add(RequestHistoryEntry entry)
        {
            lock (_lock)
            {
                var entries = Read();
                entries.Add(entry);
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(entries));
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                if (File.Exists(FilePath))
                {
                    File.Delete(FilePath);
                }
            }
        }

        private List<RequestHistoryEntry> Read()
        {
            if (!File.Exists(FilePath))
            {
                return new List<RequestHistoryEntry>();
            }

            return JsonConvert.DeserializeObject<List<RequestHistoryEntry>>(File.ReadAllText(FilePath))
                ?? new List<RequestHistoryEntry>();
        }
    }

    public class HistoryPage
    {
        public IReadOnlyList<RequestHistoryEntry> Entries { get; set; }
        public int Total { get; set; }
    }
}
