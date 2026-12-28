using Requestrr.WebApi.config;
using Requestrr.WebApi.RequestrrBot;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Lidarr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Ombi;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Seerr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Radarr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Sonarr;

namespace Requestrr.WebApi.Controllers.DownloadClients
{
    public class DownloadClientsSettingsProvider
    {
        public DownloadClientsSettings Provide()
        {
            dynamic settings = SettingsFile.Read();

            return new DownloadClientsSettings
            {
                Ombi = new OmbiSettingsProvider().Provide(),
                Seerr = new SeerrSettingsProvider().Provide(),
                Radarr = new RadarrSettingsProvider().Provide(),
                Sonarr = new SonarrSettingsProvider().Provide(),
                Lidarr = new LidarrSettingsProvider().Provider()
            };
        }
    }
}