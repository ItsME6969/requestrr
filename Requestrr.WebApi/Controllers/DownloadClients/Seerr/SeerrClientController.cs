using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Requestrr.WebApi.RequestrrBot.DownloadClients;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Seerr;
using Requestrr.WebApi.RequestrrBot.Movies;
using Requestrr.WebApi.RequestrrBot.TvShows;

namespace Requestrr.WebApi.Controllers.DownloadClients.Seerr
{

    [ApiController]
    [Authorize]
    public class SeerrClientController : ControllerBase
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<SeerrClient> _logger;

        public SeerrClientController(
            IHttpClientFactory httpClientFactory,
            ILogger<SeerrClient> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpPost("/api/movies/seerr/test")]
        [HttpPost("/api/tvshows/seerr/test")]
        public async Task<IActionResult> TestSeerrSettings([FromBody] TestSeerrSettingsModel model)
        {
            try
            {
                await SeerrClient.TestConnectionAsync(_httpClientFactory.CreateClient(), _logger, new RequestrrBot.DownloadClients.Seerr.SeerrTestSettings
                {
                    ApiKey = model.ApiKey.Trim(),
                    Hostname = model.Hostname.Trim(),
                    Port = model.Port,
                    UseSSL = model.UseSSL,
                    DefaultApiUserId = model.DefaultApiUserID,
                    Version = model.Version,
                });

                return Ok(new { ok = true });
            }
            catch (System.Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPost("/api/movies/seerr/radarr")]
        public async Task<ActionResult<RadarrServiceSettings>> GetSeerrRadarrServiceSettings([FromBody] TestSeerrSettingsModel model)
        {
            try
            {
                var radarrServiceSettings = await SeerrClient.GetRadarrServiceSettingsAsync(_httpClientFactory.CreateClient(), _logger, new RequestrrBot.DownloadClients.Seerr.SeerrTestSettings
                {
                    ApiKey = model.ApiKey.Trim(),
                    Hostname = model.Hostname.Trim(),
                    Port = model.Port,
                    UseSSL = model.UseSSL,
                    DefaultApiUserId = model.DefaultApiUserID,
                    Version = model.Version,
                });

                return radarrServiceSettings;
            }
            catch (System.Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPost("/api/tvshows/seerr/sonarr")]
        public async Task<ActionResult<SonarrServiceSettings>> GetSeerrSonarrServiceSettings([FromBody] TestSeerrSettingsModel model)
        {
            try
            {
                var sonarrServiceSettings = await SeerrClient.GetSonarrServiceSettingsAsync(_httpClientFactory.CreateClient(), _logger, new RequestrrBot.DownloadClients.Seerr.SeerrTestSettings
                {
                    ApiKey = model.ApiKey.Trim(),
                    Hostname = model.Hostname.Trim(),
                    Port = model.Port,
                    UseSSL = model.UseSSL,
                    DefaultApiUserId = model.DefaultApiUserID,
                    Version = model.Version,
                });

                return sonarrServiceSettings;
            }
            catch (System.Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPost("/api/movies/seerr")]
        public async Task<IActionResult> SaveMoviesAsync([FromBody] SaveSeerrMoviesSettingsModel model)
        {
            var movieSettings = new MoviesSettings
            {
                Client = DownloadClient.Seerr
            };

            Sanitize(model);

            if (model.Movies.Categories.Any(x => string.IsNullOrWhiteSpace(x.Name)))
            {
                return BadRequest($"A category name is required.");
            }

            foreach (var category in model.Movies.Categories)
            {
                category.Name = category.Name.Trim();
                category.Tags = category.Tags;
            }

            if (new HashSet<string>(model.Movies.Categories.Select(x => x.Name.ToLower())).Count != model.Movies.Categories.Length)
            {
                return BadRequest($"All categories must have different names.");
            }

            if (new HashSet<int>(model.Movies.Categories.Select(x => x.Id)).Count != model.Movies.Categories.Length)
            {
                return BadRequest($"All categories must have different ids.");
            }

            if (model.Movies.Categories.Any(x => !Regex.IsMatch(x.Name, @"^[\w-]{1,32}$")))
            {
                return BadRequest($"Invalid categorie names, make sure they only contain alphanumeric characters, dashes and underscores. (No spaces, etc)");
            }

            DownloadClientsSettingsRepository.SetSeerr(movieSettings, model);

            return Ok(new { ok = true });
        }

        [HttpPost("/api/tvshows/seerr")]
        public async Task<IActionResult> SaveTvShowsAsync([FromBody] SaveSeerrTvShowsSettingsModel model)
        {
            var tvShowsSettings = new TvShowsSettings
            {
                Client = DownloadClient.Seerr,
                Restrictions = model.Restrictions
            };

            Sanitize(model);

            if (model.TvShows.Categories.Any(x => string.IsNullOrWhiteSpace(x.Name)))
            {
                return BadRequest($"A category name is required.");
            }

            foreach (var category in model.TvShows.Categories)
            {
                category.Name = category.Name.Trim();
                category.Tags = category.Tags;
            }

            if (new HashSet<string>(model.TvShows.Categories.Select(x => x.Name.ToLower())).Count != model.TvShows.Categories.Length)
            {
                return BadRequest($"All categories must have different names.");
            }

            if (new HashSet<int>(model.TvShows.Categories.Select(x => x.Id)).Count != model.TvShows.Categories.Length)
            {
                return BadRequest($"All categories must have different ids.");
            }

            if (model.TvShows.Categories.Any(x => !Regex.IsMatch(x.Name, @"^[\w-]{1,32}$")))
            {
                return BadRequest($"Invalid categorie names, make sure they only contain alphanumeric characters, dashes and underscores. (No spaces, etc)");
            }

            DownloadClientsSettingsRepository.SetSeerr(tvShowsSettings, model);

            return Ok(new { ok = true });
        }

        private static void Sanitize<T>(T model) where T : SeerrSettingsModel
        {
            model.Hostname = model.Hostname.Trim();
            model.ApiKey = model.ApiKey.Trim();
        }
    }
}