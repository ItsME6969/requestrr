using Requestrr.WebApi.RequestrrBot;
using Requestrr.WebApi.config;

namespace Requestrr.WebApi.Controllers.Configuration
{
    public class ApplicationSettingsProvider
    {
        public ApplicationSettings Provide()
        {
            dynamic settings = SettingsFile.Read();

            var theme = (string)settings["Theme"];

            return new ApplicationSettings
            {
                Port = (int)settings.Port,
                BaseUrl = (string)settings.BaseUrl,
                DisableAuthentication = (bool)settings.DisableAuthentication,
                Theme = string.Equals(theme, "dark", System.StringComparison.OrdinalIgnoreCase) ? "dark" : "light",
            };
        }
    }
}
