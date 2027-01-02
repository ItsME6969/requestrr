using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Threading;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.SlashCommands;
using DSharpPlus.SlashCommands.EventArgs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Requestrr.WebApi.Extensions;
using Requestrr.WebApi.RequestrrBot.ChatClients.Discord;
using Requestrr.WebApi.RequestrrBot.DownloadClients;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Lidarr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Ombi;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Seerr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Radarr;
using Requestrr.WebApi.RequestrrBot.DownloadClients.Sonarr;
using Requestrr.WebApi.RequestrrBot.Locale;
using Requestrr.WebApi.RequestrrBot.Movies;
using Requestrr.WebApi.RequestrrBot.Music;
using Requestrr.WebApi.RequestrrBot.Notifications;
using Requestrr.WebApi.RequestrrBot.Notifications.Movies;
using Requestrr.WebApi.RequestrrBot.Notifications.Music;
using Requestrr.WebApi.RequestrrBot.Notifications.TvShows;
using Requestrr.WebApi.RequestrrBot.TvShows;
using Requestrr.WebApi.RequestrrBot.History;

namespace Requestrr.WebApi.RequestrrBot
{
    public class ChatBot
    {
        private static readonly ConcurrentDictionary<string, byte> ActivePaginationInteractions = new();
        private static readonly ConcurrentDictionary<string, DateTime> RecentlyHandledPaginationInteractions = new();
        private static readonly TimeSpan PaginationInteractionGracePeriod = TimeSpan.FromSeconds(5);

        private DiscordClient _client;
        private MovieNotificationEngine _movieNotificationEngine;
        private TvShowNotificationEngine _tvShowNotificationEngine;
        private MusicNotificationEngine _musicNotificationEngine;
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<ChatBot> _logger;
        private readonly DiscordSettingsProvider _discordSettingsProvider;
        private readonly ConcurrentBag<Func<Task>> _refreshQueue = new ConcurrentBag<Func<Task>>();
        private DiscordSettings _currentSettings = new DiscordSettings();
        private MovieWorkflowFactory _movieWorkflowFactory;
        private TvShowWorkflowFactory _tvShowWorkflowFactory;
        private MusicWorkflowFactory _musicWorkflowFactory;
        private MovieNotificationsRepository _movieNotificationRepository = new MovieNotificationsRepository();
        private TvShowNotificationsRepository _tvShowNotificationRepository = new TvShowNotificationsRepository();
        private MusicNotificationsRepository _musicNotificationRepository = new MusicNotificationsRepository();
        private SeerrClient _seerrClient;
        private DiscordAvatarCache _discordAvatarCache;
        private OmbiClient _ombiDownloadClient;
        private RadarrClient _radarrDownloadClient;
        private SonarrClient _sonarrDownloadClient;
        private LidarrClient _lidarrDownloadClient;
        private SlashCommandsExtension _slashCommands = null;
        private HashSet<ulong> _currentGuilds = new HashSet<ulong>();
        private Language _previousLanguage = Language.Current;
        private int _waitTimeout = 0;
        private DateTime? _socketClosedAt = null;
        private DateTime? _heartbeatSentAt = null;
        private DateTime? _connectionStartedAt = null;
        private volatile bool _gatewayReady;
        private volatile bool _recovering;
        private int _commandRefreshRequested;
        private DateTime _lastFallbackRefreshUtc = DateTime.MinValue;
        private const int UnrecoverableHeartbeatInterval = 4;
        private const int UnrecoverableDisconnectTimeoutMinutes = 10;

        public object GetGatewayHealth()
        {
            var heartbeat = _heartbeatSentAt;
            var healthy = _gatewayReady && heartbeat.HasValue && (DateTime.UtcNow - heartbeat.Value).TotalMinutes < UnrecoverableHeartbeatInterval;
            return new { state = healthy ? "connected" : _recovering ? "recovering" : _client == null ? "disconnected" : "connecting", lastHeartbeatUtc = heartbeat, description = "Gateway heartbeat status; slash commands are not tested." };
        }

        public object GetDiscordSetupState()
        {
            var heartbeat = _heartbeatSentAt;
            var healthy = _gatewayReady && heartbeat.HasValue && (DateTime.UtcNow - heartbeat.Value).TotalMinutes < UnrecoverableHeartbeatInterval;
            var state = healthy ? "connected" : _recovering ? "recovering" : _client == null ? "disconnected" : "connecting";
            var guilds = new List<object>();
            var hasSendableChannel = false;
            var hasCommandChannel = false;

            if (_client != null)
            {
                foreach (var guild in _client.Guilds.Values.OrderBy(x => x.Name))
                {
                    var channels = new List<object>();

                    foreach (var channel in guild.Channels.Values
                        .Where(IsSelectableTextChannel)
                        .OrderBy(x => x.Position)
                        .ThenBy(x => x.Name))
                    {
                        var permissions = guild.CurrentMember == null
                            ? (Permissions)0
                            : channel.PermissionsFor(guild.CurrentMember);
                        var canView = HasPermission(permissions, Permissions.AccessChannels);
                        var canSend = canView && HasPermission(permissions, Permissions.SendMessages);
                        var canUseCommands = canView && HasPermission(permissions, Permissions.UseApplicationCommands);

                        hasSendableChannel |= canSend;
                        hasCommandChannel |= canUseCommands;

                        channels.Add(new
                        {
                            id = channel.Id.ToString(),
                            name = channel.Name,
                            type = channel.Type.ToString(),
                            canView,
                            canSend,
                            canUseCommands
                        });
                    }

                    guilds.Add(new
                    {
                        id = guild.Id.ToString(),
                        name = guild.Name,
                        iconUrl = guild.IconUrl,
                        channels,
                        roles = guild.Roles.Values
                            .Where(x => !x.IsManaged)
                            .OrderByDescending(x => x.Position)
                            .Select(x => new
                            {
                                id = x.Id.ToString(),
                                name = x.Name,
                                position = x.Position
                            })
                            .ToArray()
                    });
                }
            }

            var currentUser = _client?.CurrentUser;
            var configuredClientId = _discordSettingsProvider.Provide().ClientID;

            return new
            {
                state,
                bot = currentUser == null ? null : new
                {
                    id = currentUser.Id.ToString(),
                    username = currentUser.Username,
                    avatarUrl = currentUser.AvatarUrl
                },
                inviteUrl = BuildDiscordInviteUrl(configuredClientId),
                guilds,
                checks = new
                {
                    connected = state == "connected",
                    serverFound = guilds.Count > 0,
                    canSendMessages = hasSendableChannel,
                    canUseApplicationCommands = hasCommandChannel
                }
            };
        }

        private static string FindClientAsset(string buildAsset, string publicAsset)
        {
            var candidates = new[]
            {
                Program.CombindPath($"ClientApp/build/{buildAsset}"),
                Program.CombindPath($"ClientApp/public/{publicAsset}"),
                Path.Combine(Directory.GetCurrentDirectory(), $"ClientApp/build/{buildAsset}"),
                Path.Combine(Directory.GetCurrentDirectory(), $"ClientApp/public/{publicAsset}")
            };

            return candidates.FirstOrDefault(File.Exists);
        }

        public async Task EnsureRequestrrBrandingAsync(DiscordClient discord, string botToken)
        {
            var currentUser = discord?.CurrentUser;
            if (currentUser == null)
                return;

            if (string.IsNullOrWhiteSpace(currentUser.AvatarHash))
            {
                var avatarPath = FindClientAsset("requestrr-avatar.png", "requestrr-avatar.png")
                    ?? FindClientAsset("apple-icon.png", "apple-icon.png");

                if (avatarPath == null)
                {
                    _logger.LogWarning("The Requestrr PWA logo is not available; keeping the Discord default avatar.");
                }
                else
                {
                    try
                    {
                        using var avatar = File.OpenRead(avatarPath);
                        await discord.UpdateCurrentUserAsync(currentUser.Username, new Optional<Stream>(avatar));
                        _logger.LogInformation("Applied the Requestrr PWA logo to the Discord bot avatar.");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Could not apply the Requestrr PWA logo to the Discord bot avatar.");
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(currentUser.BannerHash) && !string.IsNullOrWhiteSpace(botToken))
            {
                var bannerPath = FindClientAsset("requestrr-banner.png", "requestrr-banner.png");

                if (bannerPath == null)
                {
                    _logger.LogWarning("The Requestrr banner image is not available; keeping the Discord default banner.");
                }
                else
                {
                    try
                    {
                        var bannerData = Convert.ToBase64String(File.ReadAllBytes(bannerPath));
                        var payload = JsonSerializer.Serialize(new { banner = $"data:image/png;base64,{bannerData}" });
                        var httpClient = _serviceProvider.Get<IHttpClientFactory>().CreateClient();
                        using var request = new HttpRequestMessage(HttpMethod.Patch, "https://discord.com/api/v10/users/@me");
                        request.Headers.Authorization = new AuthenticationHeaderValue("Bot", botToken.Trim());
                        request.Content = new StringContent(payload, Encoding.UTF8, "application/json");
                        using var response = await httpClient.SendAsync(request);

                        if (response.IsSuccessStatusCode)
                            _logger.LogInformation("Applied the Requestrr long logo to the Discord bot banner.");
                        else
                            _logger.LogWarning("Discord rejected the Requestrr bot banner update with status {StatusCode}.", response.StatusCode);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Could not apply the Requestrr long logo to the Discord bot banner.");
                    }
                }
            }
        }

        private static bool IsSelectableTextChannel(DiscordChannel channel)
        {
            if (channel.IsPrivate || channel.IsCategory || channel.IsThread)
                return false;

            var type = channel.Type.ToString();
            return string.Equals(type, "Text", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "News", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "Forum", StringComparison.OrdinalIgnoreCase);
        }

        private static bool HasPermission(Permissions permissions, Permissions required)
        {
            return (permissions & Permissions.Administrator) == Permissions.Administrator
                || (permissions & required) == required;
        }

        private static string BuildDiscordInviteUrl(string clientId)
        {
            if (string.IsNullOrWhiteSpace(clientId))
                return null;

            return $"https://discord.com/oauth2/authorize?client_id={Uri.EscapeDataString(clientId.Trim())}&permissions=522304&scope=bot%20applications.commands";
        }

        public ChatBot(IServiceProvider serviceProvider, ILogger<ChatBot> logger, DiscordSettingsProvider discordSettingsProvider)
        {
            _logger = logger;
            _serviceProvider = serviceProvider;
            _discordSettingsProvider = discordSettingsProvider;
            _seerrClient = serviceProvider.Get<SeerrClient>();
            _discordAvatarCache = serviceProvider.Get<DiscordAvatarCache>();
            _ombiDownloadClient = new OmbiClient(serviceProvider.Get<IHttpClientFactory>(), serviceProvider.Get<ILogger<OmbiClient>>(), serviceProvider.Get<OmbiSettingsProvider>());
            _radarrDownloadClient = new RadarrClient(serviceProvider.Get<IHttpClientFactory>(), serviceProvider.Get<ILogger<RadarrClient>>(), serviceProvider.Get<RadarrSettingsProvider>());
            _sonarrDownloadClient = new SonarrClient(serviceProvider.Get<IHttpClientFactory>(), serviceProvider.Get<ILogger<SonarrClient>>(), serviceProvider.Get<SonarrSettingsProvider>());
            _lidarrDownloadClient = new LidarrClient(serviceProvider.Get<IHttpClientFactory>(), serviceProvider.Get<ILogger<LidarrClient>>(), serviceProvider.Get<LidarrSettingsProvider>());
            var historyRepository = serviceProvider.Get<HistoryRepository>();
            _movieWorkflowFactory = new MovieWorkflowFactory(_discordSettingsProvider, _movieNotificationRepository, _seerrClient, _ombiDownloadClient, _radarrDownloadClient, historyRepository);
            _tvShowWorkflowFactory = new TvShowWorkflowFactory(serviceProvider.Get<TvShowsSettingsProvider>(), _discordSettingsProvider, _tvShowNotificationRepository, _seerrClient, _ombiDownloadClient, _sonarrDownloadClient, historyRepository);
            _musicWorkflowFactory = new MusicWorkflowFactory(_discordSettingsProvider, _musicNotificationRepository, _lidarrDownloadClient, historyRepository);
        }

        public async void Start()
        {
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    if (_waitTimeout > 0)
                        _waitTimeout--;
                    try
                    {
                        bool guildsChanged = false;
                        var newSettings = _discordSettingsProvider.Provide();
                        bool refreshRequested = Interlocked.Exchange(ref _commandRefreshRequested, 0) == 1;

                        try
                        {
                            HashSet<ulong> guilds = new HashSet<ulong>(_client?.Guilds.Keys.ToArray() ?? Array.Empty<ulong>());
                            guildsChanged = !(new HashSet<ulong>(guilds).SetEquals(_currentGuilds)) && _client != null;

                            if (guildsChanged)
                            {
                                _currentGuilds.Clear();
                                _currentGuilds.UnionWith(guilds);
                            }
                        }
                        catch (System.Exception)
                        {
                            guildsChanged = false;
                        }


                        if (refreshRequested || !_currentSettings.Equals(newSettings) || Language.Current != _previousLanguage || guildsChanged || (_client == null && _waitTimeout <= 0 && !string.IsNullOrWhiteSpace(newSettings.BotToken)))
                        {
                            var previousSettings = _currentSettings;
                            if (_client == null)
                                _logger.LogInformation("Starting the Discord bot connection.");
                            else if (refreshRequested)
                                _logger.LogInformation("Repairing Discord slash command registration after a missing handler.");
                            else if (guildsChanged)
                                _logger.LogInformation("Discord server list changed; updating bot configuration and slash commands.");
                            else
                                _logger.LogInformation("Discord bot settings or language changed; updating configuration and slash commands.");
                            _currentSettings = newSettings;
                            _previousLanguage = Language.Current;
                            await RestartBot(previousSettings, newSettings, _currentGuilds);

                            SlashCommandBuilder.CleanUp();

                            //Delay till next restart
                            if (_waitTimeout <= 0)
                                _waitTimeout = 5;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error while updating the Discord bot configuration");
                    }

                    if (_client != null && ((_socketClosedAt.HasValue &&
                        (DateTime.UtcNow - _socketClosedAt.Value).TotalMinutes >= UnrecoverableDisconnectTimeoutMinutes) ||
                        ((_heartbeatSentAt ?? _connectionStartedAt).HasValue && (DateTime.UtcNow - (_heartbeatSentAt ?? _connectionStartedAt).Value).TotalMinutes >= UnrecoverableHeartbeatInterval)))
                    {
                        _logger.LogWarning("Discord gateway health check failed; recreating the bot connection.");
                        _recovering = true;
                        _gatewayReady = false;
                        try { await DisposeClient(); }
                        catch (Exception ex) { _logger.LogError(ex, "Error disposing the unhealthy Discord client"); }
                        _client = null;
                        _slashCommands = null;
                        _heartbeatSentAt = null;
                        _connectionStartedAt = null;
                        _socketClosedAt = null;
                        _waitTimeout = 1;
                    }

                    await Task.Delay(5000);
                }
            });
        }

        private async Task DisposeClient()
        {
            if (_client != null)
            {
                await _client.DisconnectAsync();
                _client.Ready -= Connected;
                _client.MessageCreated -= DiscordMessageCreatedHandler;
                _client.UserUpdated -= DiscordUserUpdatedHandler;
                _client.InteractionCreated -= OnInteractionCreated;
                _client.ComponentInteractionCreated -= DiscordComponentInteractionCreatedHandler;
                _client.ModalSubmitted -= DiscordModalSubmittedHandler;
                _client.SocketOpened -= OnSocketOpen;
                _client.SocketClosed -= OnSocketClosed;
                _client.SocketErrored -= OnSocketError;
                _client.ClientErrored -= OnClientError;
                _client.Heartbeated -= Heartbeat;
                _client.Dispose();
            }

            if (_slashCommands != null)
            {
                _slashCommands.SlashCommandErrored -= SlashCommandErrorHandler;
                _slashCommands.Dispose();
            }
        }

        private async Task RestartBot(DiscordSettings previousSettings, DiscordSettings newSettings, HashSet<ulong> currentGuilds)
        {
            if (!string.IsNullOrEmpty(newSettings.BotToken))
            {
                if (!string.Equals(previousSettings.BotToken, newSettings.BotToken, StringComparison.OrdinalIgnoreCase) || _client == null || _slashCommands == null)
                {
                    await DisposeClient();

                    var config = new DiscordConfiguration()
                    {
                        Token = newSettings.BotToken,
                        TokenType = TokenType.Bot,
                        AutoReconnect = true,
                        MinimumLogLevel = LogLevel.Warning,
                        // DM message content is delivered without the privileged MessageContents intent.
                        // Do not request MessageContents unless it has been enabled in the Discord developer portal.
                        Intents = DiscordIntents.Guilds | DiscordIntents.DirectMessages,
                        ReconnectIndefinitely = true
                    };

                    _client = new DiscordClient(config);

                    _slashCommands = _client.UseSlashCommands(new SlashCommandsConfiguration
                    {
                        Services = new ServiceCollection()
                            .AddSingleton<DiscordClient>(_client)
                            .AddSingleton<ILogger>(_logger)
                            .AddSingleton<DiscordSettingsProvider>(_discordSettingsProvider)
                            .AddSingleton<MovieWorkflowFactory>(_movieWorkflowFactory)
                            .AddSingleton<TvShowWorkflowFactory>(_tvShowWorkflowFactory)
                            .AddSingleton<MusicWorkflowFactory>(_musicWorkflowFactory)
                            .BuildServiceProvider()
                    });

                    _slashCommands.SlashCommandErrored += SlashCommandErrorHandler;

                    _client.Ready += Connected;
                    _client.MessageCreated += DiscordMessageCreatedHandler;
                    _client.UserUpdated += DiscordUserUpdatedHandler;
                    _client.InteractionCreated += OnInteractionCreated;
                    _client.ComponentInteractionCreated += DiscordComponentInteractionCreatedHandler;
                    _client.ModalSubmitted += DiscordModalSubmittedHandler;
                    _client.SocketOpened += OnSocketOpen;
                    _client.SocketClosed += OnSocketClosed;
                    _client.SocketErrored += OnSocketError;
                    _client.ClientErrored += OnClientError;
                    _client.Heartbeated += Heartbeat;

                    _currentGuilds = new HashSet<ulong>();

                    try
                    {
                        _heartbeatSentAt = null;
                        _connectionStartedAt = DateTime.UtcNow;
                        _socketClosedAt = null;
                        await _client.ConnectAsync();
                        await EnsureRequestrrBrandingAsync(_client, newSettings.BotToken);
                        _currentGuilds = new HashSet<ulong>(_client.Guilds.Keys);
                    }
                    catch (Exception ex) when (ex.InnerException is DSharpPlus.Exceptions.UnauthorizedException)
                    {
                        _logger.LogError("Discord token is incorrect, please check your token settings.");
                        _client = null;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError($"Error connecting to Discord, error: {ex.Message}");
                        _client = null;
                    }
                }

                if (_client != null)
                {
                    if (_client.Guilds.Any())
                    {
                        try
                        {
                            await ApplyBotConfigurationAsync(newSettings);

                            var prop = _slashCommands.GetType().GetProperty("_updateList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            prop.SetValue(_slashCommands, new List<KeyValuePair<ulong?, Type>>());

                            var slashCommandType = SlashCommandBuilder.Build(_logger, newSettings, _serviceProvider.Get<RadarrSettingsProvider>(), _serviceProvider.Get<SonarrSettingsProvider>(), _serviceProvider.Get<SeerrSettingsProvider>(), _serviceProvider.Get<OmbiSettingsProvider>(), _serviceProvider.Get<LidarrSettingsProvider>());
                            var registrationHadErrors = false;

                            if (newSettings.EnableRequestsThroughDirectMessages)
                            {
                                try { _slashCommands.RegisterCommands(slashCommandType); }
                                catch (System.Exception ex) { registrationHadErrors = true; _logger.LogError(ex, "Error while registering global slash commands: " + ex.Message); }

                                await Task.Delay(TimeSpan.FromSeconds(2));
                                
                                foreach (var guildId in _client.Guilds.Keys)
                                {
                                    try { _slashCommands.RegisterCommands<EmptySlashCommands>(guildId); }
                                    catch (System.Exception ex) { registrationHadErrors = true; _logger.LogError(ex, $"Error while emptying guild-specific slash commands for guid {guildId}: " + ex.Message); }
                                    await Task.Delay(TimeSpan.FromSeconds(1));
                                }
                            }
                            else
                            {
                                try { _slashCommands.RegisterCommands<EmptySlashCommands>(); }
                                catch (System.Exception ex) { registrationHadErrors = true; _logger.LogError(ex, "Error while emptying global slash commands: " + ex.Message); }
                                await Task.Delay(TimeSpan.FromSeconds(2));

                                foreach (var guildId in _client.Guilds.Keys)
                                {
                                    try { _slashCommands.RegisterCommands(slashCommandType, guildId); }
                                    catch (System.Exception ex) { registrationHadErrors = true; _logger.LogError(ex, $"Error while registering guild-specific slash commands for guid {guildId}: " + ex.Message); }
                                    await Task.Delay(TimeSpan.FromSeconds(1));
                                }
                            }

                            _logger.LogInformation("Discord slash command registration is being synchronized.");
                            await _slashCommands.RefreshCommands();
                            if (registrationHadErrors)
                                _logger.LogWarning("Discord slash command registration completed with one or more errors.");
                            else
                                _logger.LogInformation("Discord slash command registration completed successfully.");
                            await Task.Delay(TimeSpan.FromMinutes(1));
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError($"Error settings up bot\n{ex.Message}");

                            await DisposeClient();
                            _client = null;
                            _slashCommands = null;

                            //Wait for about 60 seconds till trying again
                            //Could be network issue
                            _waitTimeout = 12;
                        }
                    }
                    else
                    {
                        _logger.LogInformation("Waiting for Discord servers before registering slash commands.");
                    }
                }
                else
                {
                    _logger.LogWarning("No Bot Token for Discord has been configured.");
                }
            }
        }

        private Task OnInteractionCreated(DiscordClient client, InteractionCreateEventArgs args)
        {
            if (args.Interaction.Type == InteractionType.ApplicationCommand)
                _logger.LogInformation("Discord application command interaction received (ID: {InteractionId})", args.Interaction.Id);
            return Task.CompletedTask;
        }

        private Task DiscordUserUpdatedHandler(DiscordClient client, UserUpdateEventArgs args)
        {
            if (client != _client)
                return Task.CompletedTask;

            var userId = args.UserAfter.Id.ToString();
            if (!_discordAvatarCache.HasCachedAvatar(userId))
                return Task.CompletedTask;

            return _discordAvatarCache.EnsureCachedAsync(userId, args.UserAfter.AvatarUrl);
        }

        private async Task DiscordMessageCreatedHandler(DiscordClient client, MessageCreateEventArgs args)
        {
            if (client != _client || args.Author == null || args.Author.IsBot || args.Channel == null || !args.Channel.IsPrivate)
                return;

            try
            {
                var settings = _discordSettingsProvider.Provide();
                if (!settings.EnableRequestsThroughDirectMessages)
                {
                    await args.Channel.SendMessageAsync("Requests through direct messages are currently disabled.");
                    return;
                }

                if (!DiscordDmCommandParser.TryParse(args.Message?.Content, out var command))
                {
                    await args.Channel.SendMessageAsync(DiscordHelpWorkFlow.BuildHelpMessage(args.Author, client.CurrentUser));
                    return;
                }

                _logger.LogInformation("Received Discord DM command {CommandType} from {DiscordUserId} ({DiscordUsername}).", command.Type, args.Author.Id, args.Author.Username);

                if (command.Type == DiscordDmCommandType.Ping)
                {
                    await args.Channel.SendMessageAsync(Language.Current.DiscordCommandPingResponse);
                    return;
                }

                if (command.Type == DiscordDmCommandType.Help)
                {
                    await args.Channel.SendMessageAsync(DiscordHelpWorkFlow.BuildHelpMessage(args.Author, client.CurrentUser));
                    return;
                }

                if (command.Type == DiscordDmCommandType.Movie && settings.MovieDownloadClient == DownloadClient.Disabled)
                {
                    await args.Channel.SendMessageAsync("Movie requests are currently disabled.");
                    return;
                }
                if (command.Type == DiscordDmCommandType.Tv && settings.TvShowDownloadClient == DownloadClient.Disabled)
                {
                    await args.Channel.SendMessageAsync("TV show requests are currently disabled.");
                    return;
                }
                if (command.Type == DiscordDmCommandType.Music && settings.MusicDownloadClient == DownloadClient.Disabled)
                {
                    await args.Channel.SendMessageAsync("Music requests are currently disabled.");
                    return;
                }

                if (command.Type is DiscordDmCommandType.Movie or DiscordDmCommandType.Tv or DiscordDmCommandType.Music)
                {
                    if (string.IsNullOrWhiteSpace(command.Query))
                    {
                        await args.Channel.SendMessageAsync($"Please include a title, for example `/request {command.Type.ToString().ToLowerInvariant()} The Matrix`.");
                        return;
                    }

                    var userId = args.Author.Id.ToString();
                    var username = args.Author.Username;
                    var avatarUrl = args.Author.AvatarUrl;

                    if (command.Type == DiscordDmCommandType.Movie)
                    {
                        var userInterface = new DiscordDmMovieUserInterface(args.Channel, args.Author.Id);
                        await _movieWorkflowFactory.CreateRequestingWorkflow(userId, username, avatarUrl, _movieWorkflowFactory.GetDefaultRequestCategoryId(), userInterface).SearchMovieAsync(command.Query);
                    }
                    else if (command.Type == DiscordDmCommandType.Tv)
                    {
                        var userInterface = new DiscordDmTvShowUserInterface(args.Channel, args.Author.Id);
                        await _tvShowWorkflowFactory.CreateRequestingWorkflow(userId, username, avatarUrl, _tvShowWorkflowFactory.GetDefaultRequestCategoryId(), userInterface).SearchTvShowAsync(command.Query);
                    }
                    else
                    {
                        var userInterface = new DiscordDmMusicUserInterface(args.Channel, args.Author.Id);
                        await _musicWorkflowFactory.CreateRequestingWorkflow(userId, username, avatarUrl, _musicWorkflowFactory.GetDefaultRequestCategoryId(), userInterface).SearchMusicForArtistAsync(command.Query);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while handling Discord DM from {DiscordUserId}.", args.Author?.Id);
                try { await args.Channel.SendMessageAsync("I could not complete that request. Check the Requestrr logs for details."); }
                catch (Exception sendException) { _logger.LogError(sendException, "Could not send Discord DM error response."); }
            }
        }

        private Task Heartbeat(DiscordClient client, HeartbeatEventArgs args)
        {
            if (client != _client) return Task.CompletedTask;
            _heartbeatSentAt = DateTime.UtcNow;
            _gatewayReady = true;
            _recovering = false;
            return Task.CompletedTask;
        }

        private Task OnSocketOpen(DiscordClient client, SocketEventArgs args)
        {
            if (client != _client) return Task.CompletedTask;
            _socketClosedAt = null;
            _logger.LogDebug($"Discord socket reconnected ({DateTime.Now})");
            return Task.CompletedTask;
        }

        private Task OnSocketClosed(DiscordClient client, SocketCloseEventArgs args)
        {
            if (client != _client) return Task.CompletedTask;
            _socketClosedAt = DateTime.UtcNow;
            _gatewayReady = false;
            _recovering = true;
            // DSharpPlus reconnects automatically for transient gateway closes. These
            // events are therefore not failures by themselves; the health watchdog
            // reports a warning only when the reconnect does not recover in time.
            _logger.LogDebug("Discord socket closed (code: {Code}): {Message}; waiting for automatic reconnect.", args.CloseCode, args.CloseMessage);
            return Task.CompletedTask;
        }

        private Task OnSocketError(DiscordClient client, SocketErrorEventArgs args)
        {
            _logger.LogError("Discord socket error: {Error}", args);
            return Task.CompletedTask;
        }

        private Task OnClientError(DiscordClient client, ClientErrorEventArgs args)
        {
            _logger.LogError(args.Exception, "Discord client error: {Error}", args);
            return Task.CompletedTask;
        }

        private async Task Connected(DiscordClient client, ReadyEventArgs args)
        {
            _socketClosedAt = null;
            _gatewayReady = true;
            _recovering = false;
            await ApplyBotConfigurationAsync(_currentSettings);
        }

        private async Task ApplyBotConfigurationAsync(DiscordSettings discordSettings)
        {
            try
            {
                await _client.UpdateStatusAsync(new DiscordActivity(discordSettings.StatusMessage, ActivityType.Playing));
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error update the bot's status: " + ex.Message);
            }

            try
            {
                if (_movieNotificationEngine != null)
                {
                    await _movieNotificationEngine.StopAsync();
                }

                if (_currentSettings.MovieDownloadClient != DownloadClient.Disabled && _currentSettings.NotificationMode != NotificationMode.Disabled)
                {
                    _movieNotificationEngine = _movieWorkflowFactory.CreateMovieNotificationEngine(_client, _logger);
                }

                _movieNotificationEngine?.Start();
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while starting movie notification engine: " + ex.Message);
            }

            try
            {
                if (_tvShowNotificationEngine != null)
                {
                    await _tvShowNotificationEngine.StopAsync();
                }

                if (_currentSettings.TvShowDownloadClient != DownloadClient.Disabled && _currentSettings.NotificationMode != NotificationMode.Disabled)
                {
                    _tvShowNotificationEngine = _tvShowWorkflowFactory.CreateTvShowNotificationEngine(_client, _logger);
                }

                _tvShowNotificationEngine?.Start();
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while starting tv show notification engine: " + ex.Message);
            }


            try
            {
                if (_musicNotificationEngine != null)
                {
                    await _musicNotificationEngine.StopAsync();
                }

                if (_currentSettings.MusicDownloadClient != DownloadClient.Disabled && _currentSettings.NotificationMode != NotificationMode.Disabled)
                {
                    _musicNotificationEngine = _musicWorkflowFactory.CreateMusicNotificationEngine(_client, _logger);
                }

                _musicNotificationEngine?.Start();
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while starting music notification engine: " + ex.Message);
            }
        }


        /// <summary>
        /// Handles any Modal inputs form the user
        /// </summary>
        /// <param name="client"></param>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task DiscordModalSubmittedHandler(DiscordClient client, ModalSubmitEventArgs e)
        {
            try
            {
                if (e.Values.FirstOrDefault().Key.ToLower().StartsWith("mir"))
                {
                    await HandleMovieIssueModalAsync(e);
                }
                else if (e.Values.FirstOrDefault().Key.ToLower().StartsWith("tir"))
                {
                    await HandleTvShowIssueModalAsync(e);
                }
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while handling interaction: " + ex.Message);
                await e.Interaction.EditOriginalResponseAsync(new DiscordWebhookBuilder().WithContent(Language.Current.Error));
            }
        }



        private async Task DiscordComponentInteractionCreatedHandler(DiscordClient client, ComponentInteractionCreateEventArgs e)
        {
            var paginationKey = GetPaginationKey(e.Id);
            if (paginationKey != null)
            {
                if (WasRecentlyHandledPaginationInteraction(e))
                {
                    await TryDeferComponentInteractionAsync(e);
                    return;
                }

                if (ActivePaginationInteractions.TryAdd(paginationKey, 0))
                {
                    _ = ProcessPaginationInteractionAsync(e, paginationKey);
                }
                else
                {
                    _ = TryDeferComponentInteractionAsync(e);
                }

                return;
            }

            try
            {
                if (!e.Id.ToLower().Contains("modal"))
                {
                    if (!await TryDeferComponentInteractionAsync(e))
                    {
                        return;
                    }
                }

                var authorId = ulong.Parse(e.Id.Split("/").Skip(1).First());

                if (e.User.Id == authorId)
                {
                    if (e.Id.ToLower().StartsWith("mr"))
                    {
                        await HandleMovieRequestAsync(e);
                    }
                    else if (e.Id.ToLower().StartsWith("mir"))
                    {
                        await HandleMovieIssueAsync(e);
                    }
                    else if (e.Id.ToLower().StartsWith("mnr"))
                    {
                        await CreateMovieNotificationWorkflow(e)
                            .AddNotificationAsync(e.Id.Split("/").Skip(1).First(), int.Parse(e.Id.Split("/").Last()));
                    }
                    else if (e.Id.ToLower().StartsWith("tr") || e.Id.ToLower().StartsWith("ts"))
                    {
                        await HandleTvRequestAsync(e);
                    }
                    else if (e.Id.ToLower().StartsWith("tir"))
                    {
                        await HandleTvIssueRequestAsync(e);
                    }
                    else if (e.Id.ToLower().StartsWith("tnr"))
                    {
                        var splitValues = e.Id.Split("/").Skip(1).ToArray();
                        var userId = splitValues[0];
                        var tvDbId = int.Parse(splitValues[1]);
                        var seasonType = splitValues[2];
                        var seasonNumber = splitValues[3];

                        await CreateTvShowNotificationWorkflow(e)
                            .AddNotificationAsync(userId, tvDbId, seasonType, int.Parse(seasonNumber));
                    }
                    else if (e.Id.ToLower().StartsWith("mur"))
                    {
                        await HandleMusicRequestAsync(e);
                    }
                    else if (e.Id.ToLower().StartsWith("munr"))
                    {
                        await CreateMusicNotificationWorkflow(e)
                            .AddNotificationArtistAsync(e.Id.Split("/").Skip(1).First(), e.Id.Split("/").Last());
                    }
                }
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while handling interaction: " + ex.Message);
                await e.Interaction.EditOriginalResponseAsync(new DiscordWebhookBuilder().WithContent(Language.Current.Error));
            }
            finally
            {
                if (paginationKey != null)
                {
                    ActivePaginationInteractions.TryRemove(paginationKey, out _);
                }
            }
        }

        private async Task ProcessPaginationInteractionAsync(ComponentInteractionCreateEventArgs e, string paginationKey)
        {
            if (!await TryDeferComponentInteractionAsync(e))
            {
                ActivePaginationInteractions.TryRemove(paginationKey, out _);
                return;
            }

            try
            {
                var authorId = ulong.Parse(e.Id.Split("/").Skip(1).First());

                if (e.User.Id == authorId)
                {
                    if (e.Id.ToLower().StartsWith("tr") || e.Id.ToLower().StartsWith("ts"))
                    {
                        await HandleTvRequestAsync(e);
                    }
                    else if (e.Id.ToLower().StartsWith("tir"))
                    {
                        await HandleTvIssueRequestAsync(e);
                    }
                }
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while handling pagination interaction: " + ex.Message);
                try
                {
                    await e.Interaction.EditOriginalResponseAsync(new DiscordWebhookBuilder().WithContent(Language.Current.Error));
                }
                catch (DSharpPlus.Exceptions.NotFoundException)
                {
                    _logger.LogDebug("Pagination interaction expired before its error response could be sent.");
                }
                catch (DSharpPlus.Exceptions.BadRequestException)
                {
                    _logger.LogDebug("Pagination interaction rejected its error response.");
                }
            }
            finally
            {
                RememberHandledPaginationInteraction(e);
                ActivePaginationInteractions.TryRemove(paginationKey, out _);
            }
        }

        private bool WasRecentlyHandledPaginationInteraction(ComponentInteractionCreateEventArgs e)
        {
            var key = GetPaginationInteractionKey(e);
            if (!RecentlyHandledPaginationInteractions.TryGetValue(key, out var handledAt))
            {
                return false;
            }

            if (DateTime.UtcNow - handledAt <= PaginationInteractionGracePeriod)
            {
                return true;
            }

            RecentlyHandledPaginationInteractions.TryRemove(key, out _);
            return false;
        }

        private void RememberHandledPaginationInteraction(ComponentInteractionCreateEventArgs e)
        {
            var now = DateTime.UtcNow;
            RecentlyHandledPaginationInteractions[GetPaginationInteractionKey(e)] = now;

            foreach (var entry in RecentlyHandledPaginationInteractions)
            {
                if (now - entry.Value > PaginationInteractionGracePeriod)
                {
                    RecentlyHandledPaginationInteractions.TryRemove(entry.Key, out _);
                }
            }
        }

        private static string GetPaginationInteractionKey(ComponentInteractionCreateEventArgs e)
        {
            return $"{e.Message.Id}:{e.Id}";
        }

        private async Task<bool> TryDeferComponentInteractionAsync(ComponentInteractionCreateEventArgs e)
        {
            try
            {
                await e.Interaction.CreateResponseAsync(InteractionResponseType.DeferredMessageUpdate);
                return true;
            }
            catch (DSharpPlus.Exceptions.NotFoundException ex)
            {
                _logger.LogDebug(ex, "Ignoring stale Discord interaction acknowledgement (not found).");
                return false;
            }
            catch (DSharpPlus.Exceptions.BadRequestException ex)
            {
                _logger.LogDebug(ex, "Ignoring invalid Discord interaction acknowledgement.");
                return false;
            }
        }

        private async Task<bool> TryDisablePaginationButtonsAsync(ComponentInteractionCreateEventArgs e)
        {
            try
            {
                var builder = new DiscordWebhookBuilder();
                var buttonRow = new List<DiscordComponent>();

                foreach (var component in e.Message.Components)
                {
                    if (component is DiscordButtonComponent button)
                    {
                        if (GetPaginationKey(button.CustomId) != null)
                        {
                            button = new DiscordButtonComponent(button).Disable();
                        }

                        buttonRow.Add(button);
                    }
                    else
                    {
                        if (buttonRow.Count > 0)
                        {
                            builder.AddComponents(buttonRow);
                            buttonRow.Clear();
                        }

                        builder.AddComponents(component);
                    }
                }

                if (buttonRow.Count > 0)
                {
                    builder.AddComponents(buttonRow);
                }

                await e.Interaction.EditOriginalResponseAsync(
                    new DiscordWebhookBuilder().AddComponents(builder.Components));

                return true;
            }
            catch (DSharpPlus.Exceptions.NotFoundException ex)
            {
                _logger.LogDebug(ex, "Ignoring stale Discord pagination update (not found).");
                return false;
            }
            catch (DSharpPlus.Exceptions.BadRequestException ex)
            {
                _logger.LogDebug(ex, "Ignoring invalid Discord pagination update.");
                return false;
            }
        }

        private static string GetPaginationKey(string customId)
        {
            if (string.IsNullOrWhiteSpace(customId))
            {
                return null;
            }

            var prefix = customId.Split('/').FirstOrDefault()?.ToUpperInvariant();
            if (prefix != "TSSP" && prefix != "TIRSP" && prefix != "TIREP")
            {
                return null;
            }

            return string.Join("/", customId.Split('/').Take(4));
        }

        private async Task SlashCommandErrorHandler(SlashCommandsExtension extension, SlashCommandErrorEventArgs args)
        {
            _logger.LogError(args.Exception, "Discord slash command failed before completion");
            try
            {
                if (args.Exception is InvalidOperationException && args.Exception.Message == "A slash command was executed, but no command was registered for it.")
                {
                    if (await TryHandleMissingRequestCommandAsync(args.Context)) return;
                }
                if (args.Exception is SlashExecutionChecksFailedException slex)
                {
                    foreach (var check in slex.FailedChecks)
                        if (check is RequireChannelsAttribute requireChannelAttribute)
                            await args.Context.CreateResponseAsync(InteractionResponseType.ChannelMessageWithSource, new DiscordInteractionResponseBuilder().AsEphemeral(true).WithContent(Language.Current.DiscordCommandNotAvailableInChannel));
                        else if (check is RequireRolesAttribute requireRoleAttribute)
                            await args.Context.CreateResponseAsync(InteractionResponseType.ChannelMessageWithSource, new DiscordInteractionResponseBuilder().AsEphemeral(true).WithContent(Language.Current.DiscordCommandMissingRoles));
                        else
                            await args.Context.CreateResponseAsync(InteractionResponseType.ChannelMessageWithSource, new DiscordInteractionResponseBuilder().AsEphemeral(true).WithContent(Language.Current.DiscordCommandUnknownPrecondition));
                }
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error while handling interaction error: " + ex.Message);
            }
        }

        private async Task<bool> TryHandleMissingRequestCommandAsync(InteractionContext ctx)
        {
            var data = ctx.Interaction.Data;
            if (!string.Equals(data.Name, Language.Current.DiscordCommandRequestGroupName, StringComparison.OrdinalIgnoreCase)) return false;
            var subcommand = data.Options?.SingleOrDefault();
            if (subcommand == null || subcommand.Type != ApplicationCommandOptionType.SubCommand) return false;

            var settings = _discordSettingsProvider.Provide();
            var option = subcommand.Options?.SingleOrDefault();
            if (option == null) return false;
            var candidates = new List<(string Kind, int Id, bool ById)>();
            void Add(string name, string optionName, string kind, int id, bool byId = false)
            {
                if (string.Equals(subcommand.Name, name, StringComparison.OrdinalIgnoreCase) && string.Equals(option.Name, optionName, StringComparison.OrdinalIgnoreCase))
                    candidates.Add((kind, id, byId));
            }
            var lang = Language.Current;
            var seerr = settings.MovieDownloadClient == DownloadClient.Seerr || settings.TvShowDownloadClient == DownloadClient.Seerr
                ? _serviceProvider.Get<SeerrSettingsProvider>().Provide() : null;
            if (settings.MovieDownloadClient != DownloadClient.Disabled)
            {
                var categories = settings.MovieDownloadClient == DownloadClient.Radarr
                    ? _serviceProvider.Get<RadarrSettingsProvider>().Provide().Categories.Select(x => (x.Name, x.Id)).ToArray()
                    : settings.MovieDownloadClient == DownloadClient.Seerr ? seerr.Movies.Categories.Select(x => (x.Name, x.Id)).ToArray() : Array.Empty<(string Name, int Id)>();
                foreach (var category in categories) Add(category.Name, lang.DiscordCommandMovieRequestTitleOptionName, "movie", category.Id);
                if (categories.Length == 0 && settings.MovieDownloadClient != DownloadClient.Radarr)
                {
                    Add(lang.DiscordCommandMovieRequestTitleName, lang.DiscordCommandMovieRequestTitleOptionName, "movie", 99999);
                    Add(lang.DiscordCommandMovieRequestTmbdName, lang.DiscordCommandMovieRequestTmbdOptionName, "movie", 99999, true);
                }
            }
            if (settings.TvShowDownloadClient != DownloadClient.Disabled)
            {
                var categories = settings.TvShowDownloadClient == DownloadClient.Sonarr
                    ? _serviceProvider.Get<SonarrSettingsProvider>().Provide().Categories.Select(x => (x.Name, x.Id)).ToArray()
                    : settings.TvShowDownloadClient == DownloadClient.Seerr ? seerr.TvShows.Categories.Select(x => (x.Name, x.Id)).ToArray() : Array.Empty<(string Name, int Id)>();
                foreach (var category in categories) Add(category.Name, lang.DiscordCommandTvRequestTitleOptionName, "tv", category.Id);
                if (categories.Length == 0 && settings.TvShowDownloadClient != DownloadClient.Sonarr)
                {
                    Add(lang.DiscordCommandTvRequestTitleName, lang.DiscordCommandTvRequestTitleOptionName, "tv", 99999);
                    Add(lang.DiscordCommandTvRequestTvdbName, lang.DiscordCommandTvRequestTvdbOptionName, "tv", 99999, true);
                }
            }
            if (settings.MusicDownloadClient == DownloadClient.Lidarr)
                foreach (var category in _serviceProvider.Get<LidarrSettingsProvider>().Provider().Categories)
                    Add(category.Name, lang.DiscordCommandMusicRequestArtistOptionName, "music", category.Id);
            if (candidates.Count != 1) return false;
            var candidate = candidates[0];
            int categoryId = candidate.Id;
            bool byId = candidate.ById;
            var text = option.Value?.ToString();
            if (string.IsNullOrWhiteSpace(text) || (byId && (!int.TryParse(text, out var parsedId) || parsedId <= 0))) return false;

            if (!await new RequireChannelsAttribute(settings.MonitoredChannels.Select(ulong.Parse).ToArray()).ExecuteChecksAsync(ctx))
            {
                await ctx.CreateResponseAsync(InteractionResponseType.ChannelMessageWithSource, new DiscordInteractionResponseBuilder().AsEphemeral(true).WithContent(Language.Current.DiscordCommandNotAvailableInChannel));
                return true;
            }
            var roles = candidate.Kind == "movie" ? settings.MovieRoles : candidate.Kind == "tv" ? settings.TvShowRoles : settings.MusicRoles;
            if (!await new RequireRolesAttribute(roles.Select(ulong.Parse).ToArray()).ExecuteChecksAsync(ctx))
            {
                await ctx.CreateResponseAsync(InteractionResponseType.ChannelMessageWithSource, new DiscordInteractionResponseBuilder().AsEphemeral(true).WithContent(Language.Current.DiscordCommandMissingRoles));
                return true;
            }

            await ctx.CreateResponseAsync(InteractionResponseType.ChannelMessageWithSource, new DiscordInteractionResponseBuilder().AsEphemeral(settings.AutomaticallyPurgeCommandMessages).WithContent(Language.Current.DiscordCommandSending));
            _logger.LogWarning("Using {Kind} command fallback for category {CategoryId}; requesting command registration repair", candidate.Kind, categoryId);
            if (DateTime.UtcNow - _lastFallbackRefreshUtc > TimeSpan.FromMinutes(1))
            {
                _lastFallbackRefreshUtc = DateTime.UtcNow;
                Interlocked.Exchange(ref _commandRefreshRequested, 1);
            }
            if (candidate.Kind == "movie")
            {
                var workflow = _movieWorkflowFactory.CreateRequestingWorkflow(ctx.Interaction, categoryId);
                if (byId) await workflow.SearchMovieAsync(int.Parse(text));
                else await workflow.SearchMovieAsync(text.Trim());
            }
            else if (candidate.Kind == "tv")
            {
                var workflow = _tvShowWorkflowFactory.CreateRequestingWorkflow(ctx.Interaction, categoryId);
                if (byId) await workflow.SearchTvShowAsync(int.Parse(text));
                else await workflow.SearchTvShowAsync(text.Trim());
            }
            else await _musicWorkflowFactory.CreateRequestingWorkflow(ctx.Interaction, categoryId).SearchMusicForArtistAsync(text.Trim());
            return true;
        }

        private async Task HandleMovieRequestAsync(ComponentInteractionCreateEventArgs e)
        {
            if (e.Id.ToLower().StartsWith("mrs"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    await CreateMovieRequestWorkFlow(e, int.Parse(e.Values.Single().Split("/").First()))
                        .HandleMovieSelectionAsync(int.Parse(e.Values.Single().Split("/").Last()));
                }
            }
            else if (e.Id.ToLower().StartsWith("mrc"))
            {
                var categoryId = int.Parse(e.Id.Split("/").Skip(2).First());

                await CreateMovieRequestWorkFlow(e, categoryId)
                    .RequestMovieAsync(int.Parse(e.Id.Split("/").Last()));
            }
        }


        /// <summary>
        /// Handles the request back to the user for an issue
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task HandleMovieIssueAsync(ComponentInteractionCreateEventArgs e)
        {
            if (e.Id.ToLower().StartsWith("mirs"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    string[] values = e.Values.Single().Split("/");
                    string category = values[0];
                    string movie = values[1];
                    string issue = values.Length >= 3 ? values[2] : string.Empty;

                    await CreateMovieIssueWorkFlow(e, int.Parse(category))
                        .HandleIssueMovieSelectionAsync(int.Parse(movie), issue);
                }
            }
            else if (e.Id.ToLower().StartsWith("mirb"))
            {
                //Pull out the details form the message link
                string[] values = e.Id.Split("/");
                string category = values[2];
                string movie = values[3];
                string issue = values[4];

                await CreateMovieIssueWorkFlow(e, int.Parse(category))
                    .HandleIssueMovieSendModalAsync(int.Parse(movie), issue);
            }
        }


        /// <summary>
        /// Handle the modal input form the user connected to issues
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task HandleMovieIssueModalAsync(ModalSubmitEventArgs e)
        {
            KeyValuePair<string, string> firstTextbox = e.Values.FirstOrDefault();

            if (firstTextbox.Key.ToLower().StartsWith("mirc"))
            {
                string[] values = firstTextbox.Key.Split("/");
                string category = values[2];

                await CreateMovieIssueWorkFlow(e, int.Parse(category))
                    .SubmitIssueMovieModalReadAsync(firstTextbox);
            }
        }


        private async Task HandleTvRequestAsync(ComponentInteractionCreateEventArgs e)
        {
            if (e.Id.ToLower().StartsWith("trs"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    await CreateTvShowRequestWorkFlow(e, int.Parse(e.Values.Single().Split("/").First()))
                        .HandleTvShowSelectionAsync(int.Parse(e.Values.Single().Split("/").Last()));
                }
            }
            else if (e.Id.ToLower().StartsWith("tssp"))
            {
                var splitValues = e.Id.Split("/");
                var categoryId = int.Parse(splitValues[2]);
                var tvDbId = int.Parse(splitValues[3]);
                var page = int.Parse(splitValues[4]);

                await CreateTvShowRequestWorkFlow(e, categoryId)
                    .DisplaySeasonPageAsync(tvDbId, page);
            }
            else if (e.Id.ToLower().StartsWith("tss"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    var splitValues = e.Values.Single().Split("/");
                    var categoryId = int.Parse(splitValues[0]);
                    var tvDbId = int.Parse(splitValues[1]);
                    var seasonNumber = int.Parse(splitValues[2]);

                    await CreateTvShowRequestWorkFlow(e, categoryId)
                        .HandleSeasonSelectionAsync(tvDbId, seasonNumber);
                }
            }
            else if (e.Id.ToLower().StartsWith("trc"))
            {
                var splitValues = e.Id.Split("/").Skip(2).ToArray();
                var categoryId = int.Parse(splitValues[0]);
                var tvDbId = int.Parse(splitValues[1]);
                var seasonNumber = int.Parse(splitValues[2]);

                await CreateTvShowRequestWorkFlow(e, categoryId)
                    .RequestSeasonSelectionAsync(tvDbId, seasonNumber);
            }
        }


        /// <summary>
        /// Handles issue responces
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task HandleTvIssueRequestAsync(ComponentInteractionCreateEventArgs e)
        {
            if (e.Id.ToLower().StartsWith("tirsp"))
            {
                var values = e.Id.Split("/");
                var category = values[2];
                var tvShow = values[3];
                var issue = values[4] == "0" ? string.Empty : values[4];
                var seasonNumber = int.Parse(values[5]);
                var episodeNumber = int.Parse(values[6]);
                var seasonPage = int.Parse(values[7]);
                var episodePage = int.Parse(values[8]);

                await CreateTvShowIssueWorkFlow(e, int.Parse(category))
                    .HandleIssueTvSelectionAsync(int.Parse(tvShow), issue, seasonNumber, episodeNumber, seasonPage, episodePage);
            }
            else if (e.Id.ToLower().StartsWith("tirep"))
            {
                var values = e.Id.Split("/");
                var category = values[2];
                var tvShow = values[3];
                var issue = values[4] == "0" ? string.Empty : values[4];
                var seasonNumber = int.Parse(values[5]);
                var seasonPage = int.Parse(values[6]);
                var episodePage = int.Parse(values[7]);

                await CreateTvShowIssueWorkFlow(e, int.Parse(category))
                    .HandleIssueTvSelectionAsync(int.Parse(tvShow), issue, seasonNumber, null, seasonPage, episodePage);
            }
            else if (e.Id.ToLower().StartsWith("tirss"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    var values = e.Id.Split("/");
                    var category = values[2];
                    var tvShow = values[3];
                    var issue = values.Length > 4 ? values[4] : string.Empty;
                    var episodeNumber = values.Length > 5 ? int.Parse(values[5]) : -1;
                    var seasonPage = values.Length > 6 ? int.Parse(values[6]) : 0;
                    var seasonNumber = int.Parse(e.Values.Single());

                    if (issue == "0")
                    {
                        issue = string.Empty;
                    }

                    if (seasonNumber == 0)
                    {
                        episodeNumber = -1;
                    }

                    await CreateTvShowIssueWorkFlow(e, int.Parse(category))
                        .HandleIssueTvSelectionAsync(int.Parse(tvShow), issue, seasonNumber, episodeNumber, seasonPage, 0);
                }
            }
            else if (e.Id.ToLower().StartsWith("tirse"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    var values = e.Id.Split("/");
                    var category = values[2];
                    var tvShow = values[3];
                    var issue = values.Length > 4 ? values[4] : string.Empty;
                    var seasonNumber = values.Length > 5 ? int.Parse(values[5]) : 0;
                    var seasonPage = values.Length > 6 ? int.Parse(values[6]) : 0;
                    var episodePage = values.Length > 7 ? int.Parse(values[7]) : 0;
                    var episodeNumber = int.Parse(e.Values.Single());

                    if (issue == "0")
                    {
                        issue = string.Empty;
                    }

                    if (seasonNumber == 0)
                    {
                        episodeNumber = -1;
                    }

                    await CreateTvShowIssueWorkFlow(e, int.Parse(category))
                        .HandleIssueTvSelectionAsync(int.Parse(tvShow), issue, seasonNumber, episodeNumber, seasonPage, episodePage);
                }
            }
            else if (e.Id.ToLower().StartsWith("tirs"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    var selectedValue = e.Values.Single();

                    if (selectedValue.Contains("/"))
                    {
                        string[] values = selectedValue.Split("/");
                        string category = values[0];
                        string tvShow = values[1];
                        string issue = values.Length >= 3 ? values[2] : string.Empty;

                        await CreateTvShowIssueWorkFlow(e, int.Parse(category)).HandleIssueTvSelectionAsync(int.Parse(tvShow), issue);
                    }
                    else
                    {
                        var values = e.Id.Split("/");
                        var category = values[2];
                        var tvShow = values[3];
                        var seasonNumber = values.Length > 4 ? int.Parse(values[4]) : 0;
                        var episodeNumber = values.Length > 5 ? int.Parse(values[5]) : -1;
                        var seasonPage = values.Length > 6 ? int.Parse(values[6]) : 0;
                        var episodePage = values.Length > 7 ? int.Parse(values[7]) : 0;

                        if (seasonNumber == 0)
                        {
                            episodeNumber = -1;
                        }

                        await CreateTvShowIssueWorkFlow(e, int.Parse(category))
                            .HandleIssueTvSelectionAsync(int.Parse(tvShow), selectedValue, seasonNumber, episodeNumber, seasonPage, episodePage);
                    }
                }
            }
            else if (e.Id.ToLower().StartsWith("tirb"))
            {
                //Pull out the details form the message link
                string[] values = e.Id.Split("/");
                string category = values[2];
                string tvShow = values[3];
                string issue = values[4];
                int seasonNumber = values.Length > 5 ? int.Parse(values[5]) : -1;
                int episodeNumber = values.Length > 6 ? int.Parse(values[6]) : -1;

                await CreateTvShowIssueWorkFlow(e, int.Parse(category))
                    .HandleIssueTvShowSendModalAsync(int.Parse(tvShow), issue, seasonNumber, episodeNumber);
            }
        }


        /// <summary>
        /// Handle the modal input form the user connected to issues
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task HandleTvShowIssueModalAsync(ModalSubmitEventArgs e)
        {
            KeyValuePair<string, string> firstTextbox = e.Values.FirstOrDefault();

            if (firstTextbox.Key.ToLower().StartsWith("tirc"))
            {
                string[] values = firstTextbox.Key.Split("/");
                string category = values[2];

                await CreateTvShowIssueWorkFlow(e, int.Parse(category))
                    .SubmitIssueTvShowModalReadAsync(firstTextbox);
            }
        }



        /// <summary>
        /// Handles requests for music artist coming in
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task HandleMusicRequestAsync(ComponentInteractionCreateEventArgs e)
        {
            if (e.Id.ToLower().StartsWith("mursa"))
            {
                if (e.Values != null && e.Values.Any())
                {
                    await CreateMusicRequestWorkFlow(e, int.Parse(e.Values.Single().Split("/").First()))
                        .HandleMusicArtistSelectionAsync(e.Values.Single().Split("/").Last());
                }
            }
            else if (e.Id.ToLower().StartsWith("murca"))
            {
                var categoryId = int.Parse(e.Id.Split("/").Skip(2).First());

                await CreateMusicRequestWorkFlow(e, categoryId)
                    .RequestMusicArtistAsync(e.Id.Split("/").Last());
            }
        }



        /// <summary>
        /// Returns Music Requesting workflow
        /// </summary>
        /// <param name="e"></param>
        /// <param name="categoryId"></param>
        /// <returns></returns>
        private MusicRequestingWorkflow CreateMusicRequestWorkFlow(ComponentInteractionCreateEventArgs e, int categoryId)
        {
            return _musicWorkflowFactory.CreateRequestingWorkflow(e.Interaction, categoryId);
        }



        private MovieRequestingWorkflow CreateMovieRequestWorkFlow(ComponentInteractionCreateEventArgs e, int categoryId)
        {
            return _movieWorkflowFactory
                .CreateRequestingWorkflow(e.Interaction, categoryId);
        }


        /// <summary>
        /// Used to connect the movie issue workflow
        /// </summary>
        /// <param name="e"></param>
        /// <param name="categoryId"></param>
        /// <returns></returns>
        private MovieIssueWorkflow CreateMovieIssueWorkFlow(ComponentInteractionCreateEventArgs e, int categoryId)
        {
            return _movieWorkflowFactory
                .CreateIssueWorkflow(e.Interaction, categoryId);
        }


        private MovieIssueWorkflow CreateMovieIssueWorkFlow(ModalSubmitEventArgs e, int categoryId)
        {
            return _movieWorkflowFactory
                .CreateIssueWorkflow(e.Interaction, categoryId);
        }


        private IMovieNotificationWorkflow CreateMovieNotificationWorkflow(ComponentInteractionCreateEventArgs e)
        {
            return _movieWorkflowFactory
                .CreateNotificationWorkflow(e.Interaction);
        }

        private TvShowRequestingWorkflow CreateTvShowRequestWorkFlow(ComponentInteractionCreateEventArgs e, int categoryId)
        {
            return _tvShowWorkflowFactory
                .CreateRequestingWorkflow(e.Interaction, categoryId);
        }


        private IMusicNotificationWorkflow CreateMusicNotificationWorkflow(ComponentInteractionCreateEventArgs e)
        {
            return _musicWorkflowFactory
                .CreateNotificationWorkflow(e.Interaction);
        }


        /// <summary>
        /// Returns a Workflow for creating issues
        /// </summary>
        /// <param name="e"></param>
        /// <param name="categoryId"></param>
        /// <returns></returns>
        private TvShowIssueWorkflow CreateTvShowIssueWorkFlow(ComponentInteractionCreateEventArgs e, int categoryId)
        {
            return _tvShowWorkflowFactory
                .CreateIssueWorkflow(e.Interaction, categoryId);
        }

        private TvShowIssueWorkflow CreateTvShowIssueWorkFlow(ModalSubmitEventArgs e, int categoryId)
        {
            return _tvShowWorkflowFactory
                .CreateIssueWorkflow(e.Interaction, categoryId);
        }


        private ITvShowNotificationWorkflow CreateTvShowNotificationWorkflow(ComponentInteractionCreateEventArgs e)
        {
            return _tvShowWorkflowFactory
                .CreateNotificationWorkflow(e.Interaction);
        }
    }
}
