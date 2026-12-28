using System.ComponentModel.DataAnnotations;
using Requestrr.WebApi.Controllers.DownloadClients.Ombi;
using Requestrr.WebApi.Controllers.DownloadClients.Seerr;
using Requestrr.WebApi.Controllers.DownloadClients.Sonarr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Seerr;

namespace Requestrr.WebApi.Controllers.DownloadClients
{
    public class TvShowsSettingsModel
    {
        [Required]
        public string Client { get; set; }
        [Required]
        public SonarrSettingsModel Sonarr { get; set; }
        [Required]
        public OmbiTVSettings Ombi { get; set; }
        [Required]
        public SeerrSettings Seerr { get; set; }
        [Required]
        public string Restrictions { get; set; }

        [Required]
        public string[] OtherCategories { get; set; }
    }
}