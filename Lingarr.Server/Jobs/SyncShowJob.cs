using Hangfire;
using Lingarr.Core.Data;
using Lingarr.Core.Enum;
using Lingarr.Server.Filters;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Interfaces.Services.Integration;
using Lingarr.Server.Interfaces.Services.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Extensions;

namespace Lingarr.Server.Jobs;

public class SyncShowJob
{
    private readonly LingarrDbContext _dbContext;
    private readonly ISonarrService _sonarrService;
    private readonly ILogger<SyncShowJob> _logger;
    private readonly IScheduleService _scheduleService;
    private readonly IShowSyncService _showSyncService;

    public SyncShowJob(
        LingarrDbContext dbContext,
        ISonarrService sonarrService,
        ILogger<SyncShowJob> logger,
        IScheduleService scheduleService,
        IShowSyncService showSyncService)
    {
        _dbContext = dbContext;
        _sonarrService = sonarrService;
        _logger = logger;
        _scheduleService = scheduleService;
        _showSyncService = showSyncService;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 5 * 60)]
    [AutomaticRetry(Attempts = 0)]
    [Queue("shows")]
    public async Task Execute()
    {
        var jobName = JobContextFilter.GetCurrentJobTypeName();
        _logger.LogInformation("Sonarr sync job initiated");

        try
        {
            await _scheduleService.UpdateJobState(jobName, JobStatus.Processing.GetDisplayName());

            var instances = await _dbContext.ArrInstances
                .Where(instance => instance.Kind == ArrKind.Sonarr)
                .ToListAsync();

            // Sync each Sonarr instance independently: one unreachable instance must not abort the
            // others, and each instance's reconciliation is scoped to its own shows.
            var failures = 0;
            foreach (var instance in instances)
            {
                // Start each instance with a clean change tracker: the scoped DbContext is shared
                // across the loop, so without this a failed instance's tracked (and rolled-back)
                // entities would be flushed into the next instance's transaction, and the tracker
                // would grow unbounded over a large multi-instance run.
                _dbContext.ChangeTracker.Clear();
                try
                {
                    var shows = await _sonarrService.GetShows(instance);
                    if (shows == null)
                    {
                        _logger.LogInformation(
                            "Sonarr instance '{Name}' returned no shows (unconfigured or unreachable), skipping",
                            instance.Name);
                        continue;
                    }

                    _logger.LogInformation("Fetched {ShowCount} shows from Sonarr instance '{Name}'",
                        shows.Count, instance.Name);

                    await using var transaction = await _dbContext.Database.BeginTransactionAsync();

                    await _showSyncService.SyncShows(instance, shows, instance.DefaultInclude);

                    // Only reconcile deletions when the fetch actually returned shows: a transient
                    // empty response from a reachable Sonarr must not wipe the instance's library.
                    if (shows.Count > 0)
                    {
                        await _showSyncService.RemoveNonExistentShows(instance.Id, shows.Select(s => s.Id).ToHashSet());
                    }

                    await transaction.CommitAsync();
                }
                catch (Exception ex)
                {
                    failures++;
                    _logger.LogError(ex, "An error occurred syncing Sonarr instance '{Name}': {ExceptionMessage}",
                        instance.Name, ex.Message);
                }
            }

            // Only report success if the whole thing didn't fail; a total outage must not read as Succeeded.
            if (instances.Count > 0 && failures == instances.Count)
            {
                await _scheduleService.UpdateJobState(jobName, JobStatus.Failed.GetDisplayName());
                _logger.LogError("All {Count} Sonarr instance(s) failed to sync.", instances.Count);
            }
            else
            {
                await _scheduleService.UpdateJobState(jobName, JobStatus.Succeeded.GetDisplayName());
                _logger.LogInformation("Shows synced successfully.");
            }
        }
        catch (Exception ex)
        {
            await _scheduleService.UpdateJobState(jobName, JobStatus.Failed.GetDisplayName());
            _logger.LogError(ex,
                "An error occurred when syncing shows. Exception details: {ExceptionMessage}, Stack Trace: {StackTrace}",
                ex.Message, ex.StackTrace);
        }
    }
}
