using System.Threading.Tasks;

using System;

namespace Requestrr.WebApi.RequestrrBot.TvShows.SeasonsRequestWorkflows
{
    public class NormalTvSeasonRequestingWorkflow
    {
        private readonly ITvShowSearcher _searcher;
        private readonly ITvShowRequester _requester;
        private readonly ITvShowUserInterface _userInterface;
        private readonly ITvShowNotificationWorkflow _tvShowNotificationWorkflow;
        private readonly Requestrr.WebApi.RequestrrBot.History.HistoryRepository _historyRepository;
        private readonly string _application;
        private readonly string _applicationBaseUrl;

        public NormalTvSeasonRequestingWorkflow(
            ITvShowSearcher searcher,
            ITvShowRequester requester,
            ITvShowUserInterface userInterface,
            ITvShowNotificationWorkflow tvShowNotificationWorkflow,
            Requestrr.WebApi.RequestrrBot.History.HistoryRepository historyRepository = null,
            string application = null,
            string applicationBaseUrl = null)
        {
            _searcher = searcher;
            _requester = requester;
            _userInterface = userInterface;
            _tvShowNotificationWorkflow = tvShowNotificationWorkflow;
            _historyRepository = historyRepository;
            _application = application;
            _applicationBaseUrl = applicationBaseUrl;
        }

        public async Task HandleSelectionAsync(TvShowRequest request, TvShow tvShow, NormalTvSeason selectedSeason)
        {
            if (selectedSeason.IsRequested == RequestedState.Full)
            {
                await RequestNotificationsForSeasonAsync(request, tvShow, selectedSeason);
            }
            else
            {
                await _userInterface.DisplayTvShowDetailsForSeasonAsync(request, tvShow, selectedSeason);
            }
        }

        public async Task RequestAsync(TvShowRequest request, TvShow tvShow, NormalTvSeason selectedSeason)
        {
            var result = await _requester.RequestTvShowAsync(request, tvShow, selectedSeason);

            if (result.WasDenied)
            {
                await _userInterface.DisplayRequestDeniedForSeasonAsync(tvShow, selectedSeason);
            }
            else
            {
                _historyRepository?.Add(new Requestrr.WebApi.RequestrrBot.History.RequestHistoryEntry
                {
                    RequestedAt = System.DateTime.UtcNow,
                    MediaType = "TV Show",
                    MediaTitle = tvShow.Title,
                    MediaId = tvShow.TheTvDbId.ToString(),
                    Season = $"Season {selectedSeason.SeasonNumber}",
                    UserId = request.User.UserId,
                    Username = request.User.Username,
                    AvatarUrl = request.User.AvatarUrl,
                    Application = _application,
                    ApplicationUrl = string.IsNullOrWhiteSpace(_applicationBaseUrl) ? null : $"{_applicationBaseUrl}/{(string.Equals(_application, "Sonarr", StringComparison.OrdinalIgnoreCase) ? "series" : "tv")}/{(string.Equals(_application, "Sonarr", StringComparison.OrdinalIgnoreCase) ? tvShow.DownloadClientId : tvShow.TheTvDbId)}"
                });
                await _userInterface.DisplayRequestSuccessForSeasonAsync(tvShow, selectedSeason);
                await _tvShowNotificationWorkflow.NotifyForNewRequestAsync(request.User.UserId, tvShow, selectedSeason);
            }
        }

        private async Task RequestNotificationsForSeasonAsync(TvShowRequest request, TvShow tvShow, TvSeason selectedSeason)
        {
            if (selectedSeason.IsAvailable)
            {
                await _userInterface.WarnSeasonAlreadyAvailableAsync(tvShow, selectedSeason);
            }
            else
            {
                await _tvShowNotificationWorkflow.NotifyForExistingRequestAsync(request.User.UserId, tvShow, selectedSeason);
            }
        }
    }
}
