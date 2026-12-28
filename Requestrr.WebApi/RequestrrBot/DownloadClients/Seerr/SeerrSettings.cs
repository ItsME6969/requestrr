using System;

namespace Requestrr.WebApi.RequestrrBot.DownloadClients.Seerr
{
    public class RadarrServiceSettings
    {
        public RadarrService[] RadarrServices { get; set; } = Array.Empty<RadarrService>();
    }

    public class RadarrService
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public ServiceOption[] Profiles { get; set; } = Array.Empty<ServiceOption>();
        public ServiceOption[] RootPaths { get; set; } = Array.Empty<ServiceOption>();
        public ServiceOption[] Tags { get; set; } = Array.Empty<ServiceOption>();
    }

    public class SonarrServiceSettings
    {
        public SonarrService[] SonarrServices { get; set; } = Array.Empty<SonarrService>();
    }

    public class SonarrService
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public ServiceOption[] Profiles { get; set; } = Array.Empty<ServiceOption>();
        public ServiceOption[] LanguageProfiles { get; set; }
        public ServiceOption[] RootPaths { get; set; } = Array.Empty<ServiceOption>();
        public ServiceOption[] Tags { get; set; } = Array.Empty<ServiceOption>();
    }

    public class ServiceOption
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class SeerrSettings
    {
        public string Hostname { get; set; } = string.Empty;
        public int Port { get; set; } = 5055;
        public bool UseSSL { get; set; } = false;

        public bool UseMovieIssue { get; set; } = false;
        public bool UseTVIssue { get; set; } = false;

        public string ApiKey { get; set; } = string.Empty;
        public SeerrMovieSettings Movies { get; set; } = new SeerrMovieSettings();
        public SeerrTvShowSettings TvShows { get; set; } = new SeerrTvShowSettings();
        public string Version { get; set; } = "1";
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
