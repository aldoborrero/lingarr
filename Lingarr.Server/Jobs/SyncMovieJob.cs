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

public class SyncMovieJob
{
    private readonly IRadarrService _radarrService;
    private readonly ILogger<SyncMovieJob> _logger;
    private readonly IScheduleService _scheduleService;
    private readonly IMovieSyncService _movieSyncService;
    private readonly LingarrDbContext _dbContext;

    public SyncMovieJob(
        IRadarrService radarrService,
        ILogger<SyncMovieJob> logger,
        IScheduleService scheduleService,
        IMovieSyncService movieSyncService,
        LingarrDbContext dbContext)
    {
        _radarrService = radarrService;
        _logger = logger;
        _scheduleService = scheduleService;
        _movieSyncService = movieSyncService;
        _dbContext = dbContext;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 5 * 60)]
    [AutomaticRetry(Attempts = 0)]
    [Queue("movies")]
    public async Task Execute()
    {
        var jobName = JobContextFilter.GetCurrentJobTypeName();
        _logger.LogInformation("Radarr sync job initiated");

        try
        {
            await _scheduleService.UpdateJobState(jobName, JobStatus.Processing.GetDisplayName());

            var instances = await _dbContext.ArrInstances
                .Where(instance => instance.Kind == ArrKind.Radarr)
                .ToListAsync();

            // Sync each Radarr instance independently: one unreachable instance must not abort the
            // others, and each instance's reconciliation is scoped to its own movies.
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
                    var movies = await _radarrService.GetMovies(instance);
                    if (movies == null)
                    {
                        _logger.LogInformation(
                            "Radarr instance '{Name}' returned no movies (unconfigured or unreachable), skipping",
                            instance.Name);
                        continue;
                    }

                    _logger.LogInformation("Fetched {Count} movies from Radarr instance '{Name}'",
                        movies.Count, instance.Name);

                    await using var transaction = await _dbContext.Database.BeginTransactionAsync();

                    await _movieSyncService.SyncMovies(instance, movies, instance.DefaultInclude);

                    // Only reconcile deletions when the fetch actually returned movies: a transient
                    // empty response from a reachable Radarr must not wipe the instance's library.
                    if (movies.Count > 0)
                    {
                        await _movieSyncService.RemoveNonExistentMovies(instance.Id, movies.Select(m => m.Id));
                    }

                    await transaction.CommitAsync();
                }
                catch (Exception ex)
                {
                    failures++;
                    _logger.LogError(ex, "An error occurred syncing Radarr instance '{Name}': {ExceptionMessage}",
                        instance.Name, ex.Message);
                }
            }

            // Only report success if the whole thing didn't fail; a total outage must not read as Succeeded.
            if (instances.Count > 0 && failures == instances.Count)
            {
                await _scheduleService.UpdateJobState(jobName, JobStatus.Failed.GetDisplayName());
                _logger.LogError("All {Count} Radarr instance(s) failed to sync.", instances.Count);
            }
            else
            {
                await _scheduleService.UpdateJobState(jobName, JobStatus.Succeeded.GetDisplayName());
                _logger.LogInformation("Movies synced successfully.");
            }
        }
        catch (Exception ex)
        {
            await _scheduleService.UpdateJobState(jobName, JobStatus.Failed.GetDisplayName());
            _logger.LogError(ex,
                "An error occurred when syncing movies. Exception details: {ExceptionMessage}, Stack Trace: {StackTrace}",
                ex.Message, ex.StackTrace);
        }
    }
}
