using System;

namespace Requestrr.WebApi.RequestrrBot.ChatClients.Discord
{
    public enum DiscordDmCommandType { Unknown, Help, Ping, Movie, Tv, Music }

    public sealed class DiscordDmCommand
    {
        public DiscordDmCommandType Type { get; init; }
        public string Query { get; init; }
    }

    public static class DiscordDmCommandParser
    {
        public static bool TryParse(string content, out DiscordDmCommand command)
        {
            command = null;
            if (string.IsNullOrWhiteSpace(content)) return false;
            var input = content.Trim();
            if (input.StartsWith("/", StringComparison.Ordinal)) input = input.Substring(1).TrimStart();
            var separator = input.IndexOfAny(new[] { ' ', '\t', '\r', '\n' });
            var root = (separator < 0 ? input : input.Substring(0, separator)).ToLowerInvariant();
            var remainder = separator < 0 ? string.Empty : input.Substring(separator).Trim();

            if (root == "help" || root == "ping")
            {
                command = new DiscordDmCommand { Type = root == "help" ? DiscordDmCommandType.Help : DiscordDmCommandType.Ping };
                return true;
            }
            string requestType;
            string query;
            if (root == "request")
            {
                separator = remainder.IndexOfAny(new[] { ' ', '\t', '\r', '\n' });
                requestType = (separator < 0 ? remainder : remainder.Substring(0, separator)).ToLowerInvariant();
                query = separator < 0 ? string.Empty : remainder.Substring(separator).Trim();
            }
            else if (root is "movie" or "movies" or "tv" or "show" or "shows" or "series" or "music" or "artist")
            {
                requestType = root;
                query = remainder;
            }
            else
            {
                return false;
            }
            var type = requestType switch
            {
                "movie" or "movies" => DiscordDmCommandType.Movie,
                "tv" or "show" or "shows" or "series" => DiscordDmCommandType.Tv,
                "music" or "artist" => DiscordDmCommandType.Music,
                _ => DiscordDmCommandType.Unknown
            };
            if (type == DiscordDmCommandType.Unknown) return false;
            command = new DiscordDmCommand { Type = type, Query = query };
            return true;
        }
    }
}
