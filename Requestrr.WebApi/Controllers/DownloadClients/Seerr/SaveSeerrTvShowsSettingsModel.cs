using System;
using System.ComponentModel.DataAnnotations;

namespace Requestrr.WebApi.Controllers.DownloadClients.Seerr
{
    public class SaveSeerrTvShowsSettingsModel : SeerrSettingsModel
    {
        [Required]
        public bool UseTVIssue { get; set; }

        [Required]
        public string Restrictions { get; set; }

        [Required]
        public SeerrTvShowSettings TvShows { get; set; } = new SeerrTvShowSettings();
    }

    public class SeerrTvShowSettings
    {
        public string DefaultApiUserId { get; set; }
        public bool TagRequestsWithDiscordUsername { get; set; }
        public SeerrTvShowCategory[] Categories { get; set; } = Array.Empty<SeerrTvShowCategory>();
    }

    public class SeerrTvShowCategory
    {
        public int Id { get; set; } = -1;
        public bool Is4K { get; set; } = false;
        public string Name { get; set; } = string.Empty;
        public int ServiceId { get; set; } = -1;
        public int ProfileId { get; set; } = -1;
        public int LanguageProfileId { get; set; } = -1;
        public string RootFolder { get; set; } = string.Empty;
        public int[] Tags { get; set; } = Array.Empty<int>();
    }
}
