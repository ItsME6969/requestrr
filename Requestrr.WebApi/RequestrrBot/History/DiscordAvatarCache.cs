using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Requestrr.WebApi.RequestrrBot;

namespace Requestrr.WebApi.RequestrrBot.History
{
    public sealed class DiscordAvatarCache
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<DiscordAvatarCache> _logger;
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _userLocks = new ConcurrentDictionary<string, SemaphoreSlim>();
        private readonly string _cacheDirectory;

        public DiscordAvatarCache(IHttpClientFactory httpClientFactory, ILogger<DiscordAvatarCache> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
            _cacheDirectory = Path.Combine(SettingsFile.SettingsFolder, "discord-avatars");
            Directory.CreateDirectory(_cacheDirectory);
        }

        public bool HasCachedAvatar(string userId)
        {
            return TryGetUserId(userId, out var normalizedUserId) && File.Exists(GetImagePath(normalizedUserId));
        }

        public string GetLocalUrl(string userId, string pathBase)
        {
            return $"{pathBase?.TrimEnd('/')}/api/discord-avatars/{Uri.EscapeDataString(userId)}";
        }

        public async Task EnsureCachedAsync(string userId, string avatarUrl, CancellationToken cancellationToken = default)
        {
            if (!TryGetUserId(userId, out var normalizedUserId) || !IsDiscordCdnUrl(avatarUrl))
                return;

            var userLock = _userLocks.GetOrAdd(normalizedUserId, _ => new SemaphoreSlim(1, 1));
            await userLock.WaitAsync(cancellationToken);
            try
            {
                var imagePath = GetImagePath(normalizedUserId);
                var sourcePath = GetSourcePath(normalizedUserId);
                if (File.Exists(imagePath) && string.Equals(ReadText(sourcePath), avatarUrl, StringComparison.Ordinal))
                    return;

                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(10);
                using var response = await client.GetAsync(avatarUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogDebug("Discord avatar download returned {StatusCode} for user {DiscordUserId}.", response.StatusCode, normalizedUserId);
                    return;
                }

                var contentType = response.Content.Headers.ContentType?.MediaType;
                if (string.IsNullOrWhiteSpace(contentType) || !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogDebug("Discord avatar response had an invalid content type for user {DiscordUserId}.", normalizedUserId);
                    return;
                }

                var tempImagePath = imagePath + ".tmp-" + Guid.NewGuid().ToString("N");
                try
                {
                    await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
                    await using (var target = File.Create(tempImagePath))
                    {
                        await source.CopyToAsync(target, cancellationToken);
                    }

                    File.Move(tempImagePath, imagePath, true);
                    File.WriteAllText(GetContentTypePath(normalizedUserId), contentType);
                    File.WriteAllText(sourcePath, avatarUrl);
                }
                finally
                {
                    if (File.Exists(tempImagePath))
                        File.Delete(tempImagePath);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Could not cache Discord avatar for user {DiscordUserId}.", normalizedUserId);
            }
            finally
            {
                userLock.Release();
            }
        }

        public bool TryOpenCachedAvatar(string userId, out FileStream stream, out string contentType)
        {
            stream = null;
            contentType = null;
            if (!TryGetUserId(userId, out var normalizedUserId))
                return false;

            var imagePath = GetImagePath(normalizedUserId);
            if (!File.Exists(imagePath))
                return false;

            contentType = ReadText(GetContentTypePath(normalizedUserId));
            if (string.IsNullOrWhiteSpace(contentType) || !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                contentType = "image/webp";

            try
            {
                stream = File.Open(imagePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                return true;
            }
            catch (FileNotFoundException)
            {
                return false;
            }
        }

        public string GetFallbackUrl(string userId)
        {
            if (!TryGetUserId(userId, out var normalizedUserId))
                return GetDefaultAvatarUrl(userId);

            return ReadText(GetSourcePath(normalizedUserId)) ?? GetDefaultAvatarUrl(normalizedUserId);
        }

        public static string GetDefaultAvatarUrl(string userId)
        {
            return ulong.TryParse(userId, out var discordUserId)
                ? $"https://cdn.discordapp.com/embed/avatars/{discordUserId % 6}.png"
                : "https://cdn.discordapp.com/embed/avatars/0.png";
        }

        private string GetImagePath(string userId) => Path.Combine(_cacheDirectory, userId + ".avatar");
        private string GetSourcePath(string userId) => Path.Combine(_cacheDirectory, userId + ".url");
        private string GetContentTypePath(string userId) => Path.Combine(_cacheDirectory, userId + ".type");

        private static bool TryGetUserId(string userId, out string normalizedUserId)
        {
            normalizedUserId = null;
            if (!ulong.TryParse(userId, out var parsed))
                return false;
            normalizedUserId = parsed.ToString();
            return true;
        }

        private static bool IsDiscordCdnUrl(string value)
        {
            return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
                uri.Scheme == Uri.UriSchemeHttps &&
                (uri.Host.EndsWith(".discordapp.com", StringComparison.OrdinalIgnoreCase) ||
                 uri.Host.EndsWith(".discordapp.net", StringComparison.OrdinalIgnoreCase));
        }

        private static string ReadText(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path) : null; }
            catch (IOException) { return null; }
        }
    }
}
