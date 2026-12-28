using System;
using System.Linq;
using System.Runtime;
using Newtonsoft.Json.Linq;
using Requestrr.WebApi.Controllers.DownloadClients.Lidarr;
using Requestrr.WebApi.Controllers.DownloadClients.Ombi;
using Requestrr.WebApi.Controllers.DownloadClients.Seerr;
using Requestrr.WebApi.Controllers.DownloadClients.Radarr;
using Requestrr.WebApi.Controllers.DownloadClients.Sonarr;
using Requestrr.WebApi.RequestrrBot;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Lidarr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Seerr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Radarr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Sonarr;
using Requestrr.WebApi.RequestrrBot.Movies;
using Requestrr.WebApi.RequestrrBot.Music;
using Requestrr.WebApi.RequestrrBot.TvShows;

namespace Requestrr.WebApi.Controllers.DownloadClients
{
    public static class DownloadClientsSettingsRepository
    {
        /// <summary>
        /// Sets teh music client to disabled
        /// </summary>
        /// <param name="musicSettings"></param>
        public static void SetDisabledClient(MusicSettings musicSettings)
        {
            SettingsFile.Write(settings =>
            {
                NotificationsFile.ClearAllMusicNotifications();
                settings.Music.Client = musicSettings.Client;
            });
        }


        public static void SetDisabledClient(MoviesSettings movieSettings)
        {
            SettingsFile.Write(settings =>
            {
                NotificationsFile.ClearAllMovieNotifications();
                settings.Movies.Client = movieSettings.Client;
            });
        }

        public static void SetOmbi(MoviesSettings movieSettings, SaveOmbiMoviesSettingsModel ombiSettings)
        {
            SettingsFile.Write(settings =>
            {
                SetOmbiSettings(ombiSettings, settings);
                SetMovieSettings(movieSettings, settings);
            });
        }

        public static void SetSeerr(MoviesSettings movieSettings, SaveSeerrMoviesSettingsModel seerrSettings)
        {
            SettingsFile.Write(settings =>
            {
                SetSeerrSettings(seerrSettings, settings);
                settings.DownloadClients.Seerr.UseMovieIssue = seerrSettings.UseMovieIssue;
                settings.DownloadClients.Seerr.Movies = JToken.FromObject(seerrSettings.Movies);
                SetMovieSettings(movieSettings, settings);
            });
        }

        public static void SetRadarr(MoviesSettings movieSettings, RadarrSettingsModel radarrSettings)
        {
            SettingsFile.Write(settings =>
            {
                settings.DownloadClients.Radarr.Hostname = radarrSettings.Hostname;
                settings.DownloadClients.Radarr.Port = radarrSettings.Port;
                settings.DownloadClients.Radarr.ApiKey = radarrSettings.ApiKey;
                settings.DownloadClients.Radarr.BaseUrl = radarrSettings.BaseUrl;

                settings.DownloadClients.Radarr.Categories = JToken.FromObject(radarrSettings.Categories.Select(x => new RadarrCategory
                {
                    Id = x.Id,
                    Name = x.Name,
                    MinimumAvailability = x.MinimumAvailability,
                    ProfileId = x.ProfileId,
                    RootFolder = x.RootFolder,
                    Tags = x.Tags
                }).ToArray());

                settings.DownloadClients.Radarr.SearchNewRequests = radarrSettings.SearchNewRequests;
                settings.DownloadClients.Radarr.MonitorNewRequests = radarrSettings.MonitorNewRequests;
                settings.DownloadClients.Radarr.TagRequestsWithDiscordUsername = radarrSettings.TagRequestsWithDiscordUsername;

                settings.DownloadClients.Radarr.UseSSL = radarrSettings.UseSSL;
                settings.DownloadClients.Radarr.Version = radarrSettings.Version;

                if (settings.Movies.Client != movieSettings.Client)
                {
                    NotificationsFile.ClearAllMovieNotifications();
                }

                SetMovieSettings(movieSettings, settings);
            });
        }


        /// <summary>
        /// Handles the saving of new Lidarr settings
        /// </summary>
        /// <param name="musicSettings"></param>
        /// <param name="lidarrSettings"></param>
        public static void SetLidarr(MusicSettings musicSettings, LidarrSettingsModel lidarrSettings)
        {
            SettingsFile.Write(settings =>
            {
                settings.DownloadClients.Lidarr.Hostname = lidarrSettings.Hostname;
                settings.DownloadClients.Lidarr.Port = lidarrSettings.Port;
                settings.DownloadClients.Lidarr.ApiKey = lidarrSettings.ApiKey;
                settings.DownloadClients.Lidarr.BaseUrl = lidarrSettings.BaseUrl;

                settings.DownloadClients.Lidarr.Categories = JToken.FromObject(lidarrSettings.Categories.Select(x => new LidarrCategory
                {
                    Id = x.Id,
                    Name = x.Name,
                    ProfileId = x.ProfileId,
                    MetadataProfileId = x.MetadataProfileId,
                    RootFolder = x.RootFolder,
                    Tags = x.Tags
                }).ToArray());

                settings.DownloadClients.Lidarr.SearchNewRequests = lidarrSettings.SearchNewRequests;
                settings.DownloadClients.Lidarr.MonitorNewRequests = lidarrSettings.MonitorNewRequests;

                settings.DownloadClients.Lidarr.UseSSL = lidarrSettings.UseSSL;
                settings.DownloadClients.Lidarr.Version = lidarrSettings.Version;

                if (settings.Music.Client != musicSettings.Client)
                {
                    NotificationsFile.ClearAllMusicNotifications();
                }

                SetMusicSettings(musicSettings, settings);
            });
        }


        public static void SetDisabledClient(TvShowsSettings tvShowsSettings)
        {
            SettingsFile.Write(settings =>
            {
                NotificationsFile.ClearAllTvShowNotifications();
                settings.TvShows.Client = tvShowsSettings.Client;
            });
        }

        public static void SetOmbi(TvShowsSettings tvShowsSettings, SaveOmbiTvShowsSettingsModel ombiSettings)
        {
            SettingsFile.Write(settings =>
            {
                SetOmbiSettings(ombiSettings, settings);
                SetTvShowSettings(tvShowsSettings, settings);
            });
        }

        public static void SetSeerr(TvShowsSettings movieSettings, SaveSeerrTvShowsSettingsModel seerrSettings)
        {
            SettingsFile.Write(settings =>
            {
                SetSeerrSettings(seerrSettings, settings);
                settings.DownloadClients.Seerr.UseTVIssue = seerrSettings.UseTVIssue;
                settings.DownloadClients.Seerr.TvShows = JToken.FromObject(seerrSettings.TvShows);
                SetTvShowSettings(movieSettings, settings);
            });
        }

        public static void SetSonarr(TvShowsSettings tvSettings, SonarrSettingsModel sonarrSettings)
        {
            SettingsFile.Write(settings =>
            {
                settings.DownloadClients.Sonarr.Hostname = sonarrSettings.Hostname;
                settings.DownloadClients.Sonarr.Port = sonarrSettings.Port;
                settings.DownloadClients.Sonarr.ApiKey = sonarrSettings.ApiKey;
                settings.DownloadClients.Sonarr.BaseUrl = sonarrSettings.BaseUrl;

                settings.DownloadClients.Sonarr.Categories = JToken.FromObject(sonarrSettings.Categories.Select(x => new SonarrCategory
                {
                    Id = x.Id,
                    Name = x.Name,
                    ProfileId = x.ProfileId,
                    RootFolder = x.RootFolder,
                    Tags = x.Tags,
                    LanguageId = x.LanguageId,
                    UseSeasonFolders = x.UseSeasonFolders,
                    SeriesType = x.SeriesType
                }).ToArray());

                settings.DownloadClients.Sonarr.SearchNewRequests = sonarrSettings.SearchNewRequests;
                settings.DownloadClients.Sonarr.MonitorNewRequests = sonarrSettings.MonitorNewRequests;
                settings.DownloadClients.Sonarr.TagRequestsWithDiscordUsername = sonarrSettings.TagRequestsWithDiscordUsername;

                settings.DownloadClients.Sonarr.UseSSL = sonarrSettings.UseSSL;
                settings.DownloadClients.Sonarr.Version = sonarrSettings.Version;

                SetTvShowSettings(tvSettings, settings);
            });
        }


        private static void SetOmbiSettings(SaveOmbiMoviesSettingsModel ombiSettings, dynamic settings)
        {
            settings.DownloadClients.Ombi.UseMovieIssue = ombiSettings.UseMovieIssue;
            SetOmbiSettings((OmbiSettingsModel)ombiSettings, settings);
        }

        private static void SetOmbiSettings(SaveOmbiTvShowsSettingsModel ombiSettings, dynamic settings)
        {
            settings.DownloadClients.Ombi.UseTVIssue = ombiSettings.UseTVIssue;
            SetOmbiSettings((OmbiSettingsModel)ombiSettings, settings);
        }

        private static void SetOmbiSettings(OmbiSettingsModel ombiSettings, dynamic settings)
        {
            settings.DownloadClients.Ombi.Hostname = ombiSettings.Hostname;
            settings.DownloadClients.Ombi.Port = ombiSettings.Port;
            settings.DownloadClients.Ombi.ApiKey = ombiSettings.ApiKey;
            settings.DownloadClients.Ombi.ApiUsername = ombiSettings.ApiUsername;
            settings.DownloadClients.Ombi.BaseUrl = ombiSettings.BaseUrl;
            settings.DownloadClients.Ombi.UseSSL = ombiSettings.UseSSL;
            settings.DownloadClients.Ombi.Version = ombiSettings.Version;
        }

        private static void SetSeerrSettings(SeerrSettingsModel seerrSettings, dynamic settings)
        {
            settings.DownloadClients.Seerr.Hostname = seerrSettings.Hostname;
            settings.DownloadClients.Seerr.Port = seerrSettings.Port;
            settings.DownloadClients.Seerr.ApiKey = seerrSettings.ApiKey;
            settings.DownloadClients.Seerr.UseSSL = seerrSettings.UseSSL;
            settings.DownloadClients.Seerr.Version = seerrSettings.Version;
        }

        private static void SetTvShowSettings(TvShowsSettings tvSettings, dynamic settings) 
        {
            if (settings.TvShows.Client != tvSettings.Client)
            {
                NotificationsFile.ClearAllTvShowNotifications();
            }

            settings.TvShows.Client = tvSettings.Client;
            settings.TvShows.Restrictions = tvSettings.Restrictions;
        }

        private static void SetMovieSettings(MoviesSettings movieSettings, dynamic settings)
        {
            if (settings.Movies.Client != movieSettings.Client)
            {
                NotificationsFile.ClearAllMovieNotifications();
            }

            settings.Movies.Client = movieSettings.Client;
        }

        
        /// <summary>
        /// Handles the updating of the music client name in settings
        /// </summary>
        /// <param name="musicSettings"></param>
        /// <param name="settings"></param>
        private static void SetMusicSettings(MusicSettings musicSettings, dynamic settings)
        {
            if (settings.Music.Client != musicSettings.Client)
            {
                NotificationsFile.ClearAllMusicNotifications();
            }

            settings.Music.Client = musicSettings.Client;
        }
    }
}
