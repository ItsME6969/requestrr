using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Requestrr.WebApi.Storage
{
    public sealed class SqliteMaintenanceService : BackgroundService
    {
        private static readonly TimeSpan OptimizeInterval = TimeSpan.FromDays(7);
        private readonly ILogger<SqliteMaintenanceService> _logger;

        public SqliteMaintenanceService(ILogger<SqliteMaintenanceService> logger)
        {
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await OptimizeIfDue();

            using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
            while (await timer.WaitForNextTickAsync(stoppingToken))
                await OptimizeIfDue();
        }

        private Task OptimizeIfDue()
        {
            try
            {
                if (SqliteStore.OptimizeIfDue(OptimizeInterval))
                    _logger.LogInformation("SQLite optimization completed.");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "SQLite optimization failed; it will be retried later.");
            }

            return Task.CompletedTask;
        }
    }
}
