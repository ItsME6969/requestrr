using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Seerr;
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
        private readonly SeerrClient _seerrClient;
        private readonly RadarrClient _radarrClient;
        private readonly SonarrClient _sonarrClient;
        private readonly DiscordAvatarCache _avatarCache;

        public HistoryController(HistoryRepository historyRepository, SeerrClient seerrClient, RadarrClient radarrClient, SonarrClient sonarrClient, DiscordAvatarCache avatarCache)
        {
            _historyRepository = historyRepository;
            _seerrClient = seerrClient;
            _radarrClient = radarrClient;
            _sonarrClient = sonarrClient;
            _avatarCache = avatarCache;
        }

        [HttpGet]
        public IActionResult Get([FromQuery] int skip = 0, [FromQuery] int take = 25, [FromQuery] long? beforeTicks = null, [FromQuery] long? beforeId = null)
        {
            skip = Math.Max(0, skip);
            take = Math.Clamp(take, 1, 100);
            var page = beforeTicks.HasValue && beforeId.HasValue
                ? _historyRepository.GetPageBefore(beforeTicks.Value, beforeId.Value, take)
                : _historyRepository.GetPage(skip, take);
            var entries = page.Entries;
            foreach (var entry in entries)
            {
                if (_avatarCache.HasCachedAvatar(entry.UserId))
                {
                    entry.AvatarUrl = _avatarCache.GetLocalUrl(entry.UserId, Request.PathBase.Value);
                }

                if (!string.IsNullOrWhiteSpace(entry.ApplicationUrl) || string.IsNullOrWhiteSpace(entry.MediaId))
                {
                    continue;
                }

                var applicationBaseUrl = string.Equals(entry.Application, "Seerr", StringComparison.OrdinalIgnoreCase)
                    ? _seerrClient.GetWebBaseUrl()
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

            var last = entries.Count == 0 ? null : entries[entries.Count - 1];
            return Ok(new
            {
                entries,
                total = page.Total,
                hasMore = beforeTicks.HasValue && beforeId.HasValue
                    ? page.HasMore
                    : skip + entries.Count < page.Total,
                nextCursor = page.HasMore && last != null
                    ? new { beforeTicks = last.RequestedAt.ToUniversalTime().Ticks, beforeId = last.Id }
                    : null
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
