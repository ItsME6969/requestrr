namespace Requestrr.WebApi.RequestrrBot.DownloadClients.Seerr
{
    public class SeerrSettingsProvider
    {
        public SeerrSettings Provide()
        {
            dynamic settings = SettingsFile.Read();

            return new SeerrSettings
            {
                ApiKey = settings.DownloadClients.Seerr.ApiKey,
                Movies = settings.DownloadClients.Seerr.Movies.ToObject<SeerrMovieSettings>(),
                TvShows = settings.DownloadClients.Seerr.TvShows.ToObject<SeerrTvShowSettings>(),
                Hostname = settings.DownloadClients.Seerr.Hostname,
                Port = settings.DownloadClients.Seerr.Port,
                UseSSL = (bool)settings.DownloadClients.Seerr.UseSSL,
                UseMovieIssue = (bool)settings.DownloadClients.Seerr.UseMovieIssue,
                UseTVIssue = (bool)settings.DownloadClients.Seerr.UseTVIssue,
                Version = settings.DownloadClients.Seerr.Version,
            };
        }
    }
}
