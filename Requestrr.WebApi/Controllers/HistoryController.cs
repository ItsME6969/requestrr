using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Overseerr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Radarr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Sonarr;
using Requestrr.WebApi.RequestrrBot.History;

namespace Requestrr.WebApi.Controllers
{
    [ApiController]
    [Authorize]
    [Route("/api/history")]
    public class HistoryController : ControllerBase
    {
        private readonly HistoryRepository _historyRepository;
        private readonly OverseerrClient _overseerrClient;
        private readonly RadarrClient _radarrClient;
        private readonly SonarrClient _sonarrClient;

        public HistoryController(HistoryRepository historyRepository, OverseerrClient overseerrClient, RadarrClient radarrClient, SonarrClient sonarrClient)
        {
            _historyRepository = historyRepository;
            _overseerrClient = overseerrClient;
            _radarrClient = radarrClient;
            _sonarrClient = sonarrClient;
        }

        [HttpGet]
        public IActionResult Get([FromQuery] int skip = 0, [FromQuery] int take = 25)
        {
            skip = Math.Max(0, skip);
            take = Math.Clamp(take, 1, 100);
            var page = _historyRepository.GetPage(skip, take);
            var entries = page.Entries;
            foreach (var entry in entries)
            {
                if (!string.IsNullOrWhiteSpace(entry.ApplicationUrl) || string.IsNullOrWhiteSpace(entry.MediaId))
                {
                    continue;
                }

                var applicationBaseUrl = string.Equals(entry.Application, "Overseerr", StringComparison.OrdinalIgnoreCase)
                    ? _overseerrClient.GetWebBaseUrl()
                    : string.Equals(entry.Application, "Radarr", StringComparison.OrdinalIgnoreCase)
                        ? _radarrClient.GetWebBaseUrl()
                        : string.Equals(entry.Application, "Sonarr", StringComparison.OrdinalIgnoreCase)
                            ? _sonarrClient.GetWebBaseUrl()
                            : null;
                var mediaType = string.Equals(entry.Application, "Sonarr", StringComparison.OrdinalIgnoreCase)
                    ? "series"
                    : string.Equals(entry.MediaType, "Movie", StringComparison.OrdinalIgnoreCase)
                        ? "movie"
                        : string.Equals(entry.MediaType, "TV Show", StringComparison.OrdinalIgnoreCase)
                            ? "tv"
                            : null;

                if (applicationBaseUrl != null && mediaType != null)
                {
                    entry.ApplicationUrl = $"{applicationBaseUrl}/{mediaType}/{entry.MediaId}";
                }
            }

            return Ok(new
            {
                entries,
                total = page.Total,
                hasMore = skip + entries.Count < page.Total
            });
        }

        [HttpDelete]
        public IActionResult Delete()
        {
            _historyRepository.Clear();
            return NoContent();
        }
    }
}
