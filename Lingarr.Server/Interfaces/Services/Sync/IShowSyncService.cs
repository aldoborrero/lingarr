using Lingarr.Core.Entities;
using Lingarr.Server.Models.Integrations;

namespace Lingarr.Server.Interfaces.Services.Sync;

public interface IShowSyncService
{
    /// <summary>
    /// Synchronizes multiple shows from Sonarr
    /// </summary>
    /// <param name="instance">The Sonarr instance the shows belong to</param>
    /// <param name="shows">The list of Sonarr shows to sync</param>
    /// <param name="defaultInclude">Whether new shows/seasons/episodes should be included in translation by default</param>
    /// <returns>A task representing the asynchronous operation</returns>
    Task SyncShows(ArrInstance instance, List<SonarrShow> shows, bool defaultInclude);

    /// <summary>
    /// Synchronizes a single show from Sonarr
    /// </summary>
    /// <param name="instance">The Sonarr instance the show belongs to</param>
    /// <param name="show">The show to sync</param>
    /// <param name="defaultInclude">Whether new shows/seasons/episodes should be included in translation by default</param>
    /// <returns>A task representing the asynchronous operation</returns>
    Task<Show> SyncShow(ArrInstance instance, SonarrShow show, bool defaultInclude);

    /// <summary>
    /// Removes shows that no longer exist in the given Sonarr instance
    /// </summary>
    /// <param name="arrInstanceId">The instance whose shows are being reconciled</param>
    /// <param name="existingSonarrIds">The set of currently existing Sonarr show IDs</param>
    /// <returns>A task representing the asynchronous operation</returns>
    Task RemoveNonExistentShows(int arrInstanceId, HashSet<int> existingSonarrIds);
}