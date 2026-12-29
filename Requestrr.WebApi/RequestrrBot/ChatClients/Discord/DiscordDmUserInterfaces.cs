using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DSharpPlus;
using DSharpPlus.Entities;
using Requestrr.WebApi.RequestrrBot.Movies;
using Requestrr.WebApi.RequestrrBot.Music;
using Requestrr.WebApi.RequestrrBot.TvShows;

namespace Requestrr.WebApi.RequestrrBot.ChatClients.Discord
{
    internal abstract class DiscordDmUserInterfaceBase
    {
        protected readonly DiscordChannel Channel;
        protected readonly ulong UserId;
        protected DiscordDmUserInterfaceBase(DiscordChannel channel, ulong userId) { Channel = channel; UserId = userId; }
        protected Task SendAsync(string content, params DiscordComponent[] components)
        {
            var builder = new DiscordMessageBuilder().WithContent(content ?? string.Empty);
            if (components?.Length > 0) builder.AddComponents(components);
            return Channel.SendMessageAsync(builder);
        }
        protected static string Title(string value) => string.IsNullOrWhiteSpace(value) ? "(untitled)" : value;
        protected static string TitleWithYear(string title, string date)
        {
            var year = !string.IsNullOrWhiteSpace(date) && date.Length >= 4 && int.TryParse(date.Substring(0, 4), out _)
                ? date.Substring(0, 4)
                : null;

            return year == null ? Title(title) : $"{Title(title)} ({year})";
        }
    }

    internal sealed class DiscordDmMovieUserInterface : DiscordDmUserInterfaceBase, IMovieUserInterface
    {
        public DiscordDmMovieUserInterface(DiscordChannel channel, ulong userId) : base(channel, userId) { }
        public Task ShowMovieSelection(MovieRequest request, IReadOnlyList<Movie> movies) => SendAsync("I found several movies. Please choose one:", new DiscordSelectComponent($"MRS/{UserId}/{request.CategoryId}", "Select a movie", movies.Take(25).Select(x => new DiscordSelectComponentOption(TitleWithYear(x.Title, x.ReleaseDate), $"{request.CategoryId}/{x.TheMovieDbId}")).ToList()));
        public Task ShowMovieIssueSelection(MovieRequest request, IReadOnlyList<Movie> movies) => ShowMovieSelection(request, movies);
        public Task WarnNoMovieFoundByTheMovieDbIdAsync(string id) => SendAsync($"No movie was found for TMDB ID `{id}`.");
        public Task WarnNoMovieFoundAsync(string name) => SendAsync($"I could not find a movie matching **{name}**.");
        public Task WarnMovieAlreadyAvailableAsync(Movie movie) => SendAsync($"**{Title(movie.Title)}** is already available.");
        public Task DisplayMovieDetailsAsync(MovieRequest request, Movie movie) => SendAsync($"I found **{Title(movie.Title)}**. Press Request to continue.", new DiscordButtonComponent(ButtonStyle.Primary, $"MRC/{UserId}/{request.CategoryId}/{movie.TheMovieDbId}", "Request"));
        public Task DisplayMovieIssueDetailsAsync(MovieRequest request, Movie movie, string issue) => SendAsync($"Issue reporting for **{Title(movie.Title)}** is available through the server command.");
        public Task DisplayMovieIssueModalAsync(MovieRequest request, Movie movie, string issue) => SendAsync("Issue forms are available from the server slash command.");
        public Task CompleteMovieIssueModalRequestAsync(Movie movie, bool success) => SendAsync(success ? "The issue was submitted." : "The issue could not be submitted.");
        public Task DisplayRequestDeniedAsync(Movie movie) => SendAsync($"The request for **{Title(movie.Title)}** was denied.");
        public Task DisplayRequestSuccessAsync(Movie movie) => SendAsync($"Your request for **{Title(movie.Title)}** was submitted.");
        public Task WarnMovieUnavailableAndAlreadyHasNotificationAsync(Movie movie) => SendAsync($"**{Title(movie.Title)}** already has a notification request.");
        public Task WarnMovieAlreadyRequestedAsync(Movie movie) => SendAsync($"**{Title(movie.Title)}** has already been requested.");
        public Task DisplayNotificationSuccessAsync(Movie movie) => SendAsync($"You will be notified when **{Title(movie.Title)}** is available.");
        public Task AskForNotificationRequestAsync(Movie movie) => SendAsync($"You can request a notification for **{Title(movie.Title)}** from the server command.");
    }

    internal sealed class DiscordDmTvShowUserInterface : DiscordDmUserInterfaceBase, ITvShowUserInterface
    {
        public DiscordDmTvShowUserInterface(DiscordChannel channel, ulong userId) : base(channel, userId) { }
        public Task ShowTvShowSelection(TvShowRequest request, IReadOnlyList<SearchedTvShow> shows) => SendAsync("I found several TV shows. Please choose one:", new DiscordSelectComponent($"TRS/{UserId}/{request.CategoryId}", "Select a TV show", shows.Take(25).Select(x => new DiscordSelectComponentOption(TitleWithYear(x.Title, x.FirstAired), $"{request.CategoryId}/{x.TheTvDbId}")).ToList()));
        public Task ShowTvShowIssueSelection(TvShowRequest request, IReadOnlyList<SearchedTvShow> shows) => ShowTvShowSelection(request, shows);
        public Task WarnNoTvShowFoundAsync(string name) => SendAsync($"I could not find a TV show matching **{name}**.");
        public Task WarnNoTvShowFoundByTvDbIdAsync(int id) => SendAsync($"No TV show was found for TVDB ID `{id}`.");
        public Task WarnShowCannotBeRequestedAsync(TvShow tvShow) => SendAsync($"**{Title(tvShow.Title)}** cannot currently be requested.");
        public Task WarnShowHasEndedAsync(TvShow tvShow) => SendAsync($"All available seasons of **{Title(tvShow.Title)}** have already ended.");
        public Task WarnAlreadySeasonAlreadyRequestedAsync(TvShow tvShow, TvSeason season) => SendAsync($"That season of **{Title(tvShow.Title)}** has already been requested.");
        public Task WarnSeasonAlreadyAvailableAsync(TvShow tvShow, TvSeason season) => SendAsync($"That season of **{Title(tvShow.Title)}** is already available.");
        public Task DisplayTvShowDetailsForSeasonAsync(TvShowRequest request, TvShow tvShow, TvSeason season) => SendAsync($"I found **{Title(tvShow.Title)}**, season {season.SeasonNumber}. Press Request to continue.", new DiscordButtonComponent(ButtonStyle.Primary, $"TRC/{UserId}/{request.CategoryId}/{tvShow.TheTvDbId}/{season.SeasonNumber}", "Request"));
        public Task DisplayTvShowIssueDetailsAsync(TvShowRequest request, TvShow tvShow, string issue, int? seasonNumber, int? episodeNumber, int seasonPage = 0, int episodePage = 0) => SendAsync("Issue reporting is available through the server slash command.");
        public Task DisplayTvShowIssueModalAsync(TvShowRequest request, TvShow tvShow, string issue, int? seasonNumber, int? episodeNumber) => SendAsync("Issue forms are available through the server slash command.");
        public Task CompleteTvShowIssueModalRequestAsync(TvShow tvShow, bool success) => SendAsync(success ? "The issue was submitted." : "The issue could not be submitted.");
        public Task DisplayMultiSeasonSelectionAsync(TvShowRequest request, TvShow tvShow, TvSeason[] seasons, int page = 0) => SendAsync($"Choose a season of **{Title(tvShow.Title)}**:", new DiscordSelectComponent($"TSS/{UserId}/{request.CategoryId}/{tvShow.TheTvDbId}", "Select a season", seasons.Take(25).Select(x => new DiscordSelectComponentOption($"Season {x.SeasonNumber}", $"{request.CategoryId}/{tvShow.TheTvDbId}/{x.SeasonNumber}")).ToList()));
        public Task DisplayRequestDeniedForSeasonAsync(TvShow tvShow, TvSeason season) => SendAsync($"The request for **{Title(tvShow.Title)}**, season {season.SeasonNumber}, was denied.");
        public Task DisplayRequestSuccessForSeasonAsync(TvShow tvShow, TvSeason season) => SendAsync($"Your request for **{Title(tvShow.Title)}**, season {season.SeasonNumber}, was submitted.");
        public Task WarnAlreadyNotifiedForSeasonsAsync(TvShow tvShow, TvSeason season) => SendAsync("You already have a notification for that season.");
        public Task AskForSeasonNotificationRequestAsync(TvShow tvShow, TvSeason season) => SendAsync("You can request a notification from the server slash command.");
        public Task DisplayNotificationSuccessForSeasonAsync(TvShow tvShow, TvSeason season) => SendAsync("You will be notified when that season is available.");
    }

    internal sealed class DiscordDmMusicUserInterface : DiscordDmUserInterfaceBase, IMusicUserInterface
    {
        public DiscordDmMusicUserInterface(DiscordChannel channel, ulong userId) : base(channel, userId) { }
        public Task ShowMusicArtistSelection(MusicRequest request, IReadOnlyList<MusicArtist> artists) => SendAsync("I found several artists. Please choose one:", new DiscordSelectComponent($"MURSA/{UserId}/{request.CategoryId}", "Select an artist", artists.Take(25).Select(x => new DiscordSelectComponentOption(Title(x.ArtistName), $"{request.CategoryId}/{x.ArtistId}")).ToList()));
        public Task WarnNoMusicArtistFoundAsync(string name) => SendAsync($"I could not find an artist matching **{name}**.");
        public Task DisplayMusicArtistDetailsAsync(MusicRequest request, MusicArtist artist) => SendAsync($"I found **{Title(artist.ArtistName)}**. Press Request to continue.", new DiscordButtonComponent(ButtonStyle.Primary, $"MURCA/{UserId}/{request.CategoryId}/{artist.ArtistId}", "Request"));
        public Task DisplayArtistRequestDeniedAsync(MusicArtist artist) => SendAsync($"The request for **{Title(artist.ArtistName)}** was denied.");
        public Task DisplayArtistRequestSuccessAsync(MusicArtist artist) => SendAsync($"Your request for **{Title(artist.ArtistName)}** was submitted.");
        public Task WarnMusicArtistAlreadyAvailableAsync(MusicArtist artist) => SendAsync($"**{Title(artist.ArtistName)}** is already available.");
        public Task WarnMusicArtistUnavailableAndAlreadyHasNotificationAsync(MusicArtist artist) => SendAsync("You already have a notification for that artist.");
        public Task AskForNotificationArtistRequestAsync(MusicArtist artist) => SendAsync("You can request a notification from the server slash command.");
        public Task DisplayNotificationArtistSuccessAsync(MusicArtist artist) => SendAsync("You will be notified when that artist is available.");
    }
}
