using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Requestrr.WebApi.RequestrrBot.DownloadClients.Overseerr
{
    public class OverseerrUserSyncService : BackgroundService
    {
        private readonly OverseerrClient _overseerrClient;
        private readonly ILogger<OverseerrUserSyncService> _logger;

        public OverseerrUserSyncService(OverseerrClient overseerrClient, ILogger<OverseerrUserSyncService> logger)
        {
            _overseerrClient = overseerrClient;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await SyncAsync(stoppingToken);

            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(10));
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await SyncAsync(stoppingToken);
            }
        }

        private async Task SyncAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _overseerrClient.SyncExternalUsersAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Unable to synchronize Discord users from Overseerr");
            }
        }
    }
}
