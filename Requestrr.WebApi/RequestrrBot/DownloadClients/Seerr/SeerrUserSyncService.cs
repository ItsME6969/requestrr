using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Requestrr.WebApi.RequestrrBot.DownloadClients.Seerr
{
    public class SeerrUserSyncService : BackgroundService
    {
        private readonly SeerrClient _seerrClient;
        private readonly ILogger<SeerrUserSyncService> _logger;

        public SeerrUserSyncService(SeerrClient seerrClient, ILogger<SeerrUserSyncService> logger)
        {
            _seerrClient = seerrClient;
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
                await _seerrClient.SyncExternalUsersAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Unable to synchronize Discord users from Seerr");
            }
        }
    }
}
