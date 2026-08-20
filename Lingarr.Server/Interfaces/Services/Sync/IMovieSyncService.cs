using Lingarr.Core.Entities;
using Lingarr.Server.Models.Integrations;

namespace Lingarr.Server.Interfaces.Services.Sync;

public interface IMovieSyncService
{
    /// <summary>
    /// Synchronizes multiple movies from Radarr
    /// </summary>
    /// <param name="instance">The Radarr instance the movies belong to</param>
    /// <param name="movies">The list of Radarr movies to sync</param>
    /// <param name="defaultInclude">Whether new movies should be included in translation by default</param>
    /// <returns>A task representing the asynchronous operation</returns>
    Task SyncMovies(ArrInstance instance, List<RadarrMovie> movies, bool defaultInclude);

    /// <summary>
    /// Synchronizes a movie from Radarr
    /// </summary>
    /// <param name="instance">The Radarr instance the movie belongs to</param>
    /// <param name="movie">The Radarr movie to sync</param>
    /// <param name="defaultInclude">Whether new movies should be included in translation by default</param>
    /// <returns>A task representing the asynchronous operation</returns>
    Task<Movie?> SyncMovie(ArrInstance instance, RadarrMovie movie, bool defaultInclude);

    /// <summary>
    /// Removes movies that no longer exist in the given Radarr instance
    /// </summary>
    /// <param name="arrInstanceId">The instance whose movies are being reconciled</param>
    /// <param name="existingRadarrIds">The collection of currently existing Radarr movie IDs</param>
    /// <returns>A task representing the asynchronous operation</returns>
    Task RemoveNonExistentMovies(int arrInstanceId, IEnumerable<int> existingRadarrIds);
}