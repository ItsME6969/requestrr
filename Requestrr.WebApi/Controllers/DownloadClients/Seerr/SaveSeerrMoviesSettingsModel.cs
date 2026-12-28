using System;
using System.ComponentModel.DataAnnotations;

namespace Requestrr.WebApi.Controllers.DownloadClients.Seerr
{
    public class SaveSeerrMoviesSettingsModel : SeerrSettingsModel
    {
        [Required]
        public bool UseMovieIssue { get; set; }


        [Required]
        public SeerrMovieSettings Movies { get; set; } = new SeerrMovieSettings();
    }

        public class SeerrMovieSettings
    {
        public string DefaultApiUserId { get; set; }
        public bool TagRequestsWithDiscordUsername { get; set; }
        public SeerrMovieCategory[] Categories { get; set; } = Array.Empty<SeerrMovieCategory>();
    }

    public class SeerrMovieCategory
    {
        public int Id { get; set; } = -1;
        public bool Is4K { get; set; } = false;
        public string Name { get; set; } = string.Empty;
        public int ServiceId { get; set; } = -1;
        public int ProfileId { get; set; } = -1;
        public string RootFolder { get; set; } = string.Empty;
        public int[] Tags { get; set; } = Array.Empty<int>();
    }
}
