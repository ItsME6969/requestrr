using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Requestrr.WebApi.RequestrrBot.History
{
    public sealed class DiscordAvatarBackfillService : BackgroundService
    {
        private readonly HistoryRepository _historyRepository;
        private readonly ILogger<DiscordAvatarBackfillService> _logger;

        public DiscordAvatarBackfillService(HistoryRepository historyRepository, ILogger<DiscordAvatarBackfillService> logger)
        {
            _historyRepository = historyRepository;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                if (_historyRepository.IsAvatarBackfillCompleted())
                {
                    _logger.LogDebug("Discord avatar history backfill was already completed.");
                    return;
                }

                await _historyRepository.BackfillAvatarsAsync(stoppingToken);
                _historyRepository.MarkAvatarBackfillCompleted();
                _logger.LogInformation("Completed Discord avatar history backfill.");
            }
            catch (System.OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
            }
            catch (System.Exception ex)
            {
                _logger.LogWarning(ex, "Discord avatar history backfill did not complete.");
            }
        }
    }
}
