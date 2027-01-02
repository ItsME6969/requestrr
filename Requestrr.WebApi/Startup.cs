using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SpaServices.ReactDevelopmentServer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using System;
using Requestrr.WebApi.config;
using Requestrr.WebApi.RequestrrBot.ChatClients.Discord;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Ombi;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Radarr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Sonarr;
using Requestrr.WebApi.RequestrrBot;
using Requestrr.WebApi.RequestrrBot.TvShows;
using Microsoft.Extensions.FileProviders;
using System.IO;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Seerr;
using Microsoft.AspNetCore.Authentication;
using Requestrr.WebApi.Controllers.Configuration;
using Requestrr.WebApi.Controllers.DownloadClients;
using Requestrr.WebApi.Controllers.ChatClients;
using Requestrr.WebApi.Controllers.Authentication;
using Requestrr.WebApi.RequestrrBot.Movies;
using Requestrr.WebApi.RequestrrBot.Locale;
using System.Reflection;
using System.Threading.Tasks;
using System.Threading;
using Microsoft.AspNetCore.Http.Features;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Lidarr;
using Requestrr.WebApi.RequestrrBot.Music;
using Requestrr.WebApi.RequestrrBot.History;
using Requestrr.WebApi.Logging;
using Newtonsoft.Json.Linq;
using Requestrr.WebApi.Storage;

namespace Requestrr.WebApi
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        public IFeatureCollection ServerFeatures => throw new NotImplementedException();

        public IServiceProvider Services => throw new NotImplementedException();

        private ChatBot _requestrrBot;

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            Console.WriteLine($"Starting Requestrr - build '{(string.IsNullOrWhiteSpace(Language.BuildVersion) ? "Unknown" : Language.BuildVersion)}'");

            services.AddControllersWithViews();
            services.AddHttpClient();

            // Keep the ASP.NET Core key ring with Requestrr's existing config
            // files so the Docker /root/config mount persists it across
            // container recreation.
            var dataProtectionKeyPath = Path.Combine(SettingsFile.SettingsFolder, "DataProtection-Keys");
            Directory.CreateDirectory(dataProtectionKeyPath);
            services.AddDataProtection()
                .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeyPath))
                .SetApplicationName("Requestrr");

            // In production, the React files will be served from this directory
            services.AddSpaStaticFiles(configuration =>
            {
                configuration.RootPath = Program.CombindPath("ClientApp/build");
            });

            var settings = (JObject)SettingsFile.Read();
            var authenticationSettings = settings["Authentication"].ToObject<AuthenticationSettings>();
            var applicationSettings = settings.ToObject<ApplicationSettings>();

            if (applicationSettings.DisableAuthentication)
            {
                services.AddAuthentication("Disabled")
                    .AddScheme<AuthenticationSchemeOptions, DisabledAuthenticationHandler>("Disabled", options => { });
            }
            else
            {
                services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                    .AddJwtBearer(options =>
                    {
                        options.Events = new JwtBearerEvents
                        {
                            OnMessageReceived = context =>
                            {
                                var accessToken = context.Request.Query["access_token"];
                                if (!string.IsNullOrWhiteSpace(accessToken) && context.HttpContext.Request.Path.StartsWithSegments("/api/logs/ws"))
                                {
                                    context.Token = accessToken;
                                }

                                return Task.CompletedTask;
                            }
                        };
                        options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
                        {
                            ValidateIssuer = true,
                            ValidateAudience = true,
                            ValidateLifetime = true,
                            ClockSkew = TimeSpan.Zero,
                            ValidateIssuerSigningKey = true,
                            ValidIssuer = "Requestrr",
                            ValidAudience = "Requestrr",
                            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(authenticationSettings.PrivateKey)),
                        };
                    });
            }

            services.AddSingleton<OmbiClient, OmbiClient>();
            services.AddSingleton<SeerrClient, SeerrClient>();
            services.AddSingleton<RadarrClient, RadarrClient>();
            services.AddSingleton<SonarrClient, SonarrClient>();
            services.AddSingleton<DiscordSettingsProvider>();
            services.AddSingleton<TvShowsSettingsProvider>();
            services.AddSingleton<MoviesSettingsProvider>();
            services.AddSingleton<MusicSettingsProvider>();
            services.AddSingleton<OmbiSettingsProvider>();
            services.AddSingleton<SeerrSettingsProvider>();
            services.AddSingleton<SeerrUserMappingStore>();
            services.AddSingleton<DiscordAvatarCache>();
            services.AddSingleton<LogStore>();
            services.AddHostedService<SqliteMaintenanceService>();
            services.AddHostedService<DiscordAvatarBackfillService>();
            services.AddSingleton<ILoggerProvider, PersistentLogProvider>();
            services.AddHostedService<SeerrUserSyncService>();
            services.AddSingleton<BotClientSettingsProvider>();
            services.AddSingleton<ChatClientsSettingsProvider>();
            services.AddSingleton<DownloadClientsSettingsProvider>();
            services.AddSingleton<ApplicationSettingsProvider>();
            services.AddSingleton<AuthenticationSettingsProvider>();
            services.AddSingleton<RadarrSettingsProvider>();
            services.AddSingleton<SonarrSettingsProvider>();
            services.AddSingleton<LidarrSettingsProvider>();
            services.AddSingleton<RequestrrBot.ChatBot>();
            services.AddSingleton<HistoryRepository>();
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }
            else
            {
                app.UseExceptionHandler("/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseWebSockets();

            var spaBuildRoot = Path.Combine(env.ContentRootPath, "ClientApp/build");
            var spaIndexPath = Path.Combine(spaBuildRoot, "index.html");
            var hasSpaBuild = File.Exists(spaIndexPath);

            if (Directory.Exists(spaBuildRoot))
            {
                app.UseStaticFiles(new StaticFileOptions
                {
                    FileProvider = new PhysicalFileProvider(spaBuildRoot),
                    RequestPath = !string.IsNullOrWhiteSpace(Program.BaseUrl) ? Program.BaseUrl : string.Empty
                });
            }

            if (!string.IsNullOrWhiteSpace(Program.BaseUrl))
            {
                app.UsePathBase(Program.BaseUrl);
            }

            app.Use(async (context, next) =>
            {
                if (context.Request.Path == "/")
                {
                    context.Response.Redirect(context.Request.PathBase + "/admin/chatclients");
                    return;
                }

                await next();
            });

            app.UseRouting();

            var spaStaticFilesRoot = Path.Combine(env.ContentRootPath, "ClientApp/build/static");
            if (Directory.Exists(spaStaticFilesRoot))
            {
                app.UseSpaStaticFiles(new StaticFileOptions
                {
                    FileProvider = new PhysicalFileProvider(spaStaticFilesRoot),
                    RequestPath = "/static"
                });
            }

            app.UseAuthentication();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllerRoute(
                    name: "default",
                    pattern: "{controller}/{action}/{id?}");
            });

            if (hasSpaBuild || env.IsDevelopment())
            {
                app.UseSpa(spa =>
                {
                    spa.Options.SourcePath = "ClientApp";

                    if (env.IsDevelopment())
                    {
                        spa.UseReactDevelopmentServer(npmScript: "start");
                    }
                });
            }

            _requestrrBot = (RequestrrBot.ChatBot)app.ApplicationServices.GetService(typeof(RequestrrBot.ChatBot));
            _requestrrBot.Start();
        }
    }
}
