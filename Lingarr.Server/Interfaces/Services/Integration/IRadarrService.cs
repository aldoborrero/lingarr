using Lingarr.Core.Entities;
using Lingarr.Server.Models.Integrations;

namespace Lingarr.Server.Interfaces.Services.Integration;

/// <summary>
/// Defines a service for interacting with the Radarr API.
/// </summary>
public interface IRadarrService
{
    /// <summary>
    /// Asynchronously retrieves a list of movies from the given Radarr instance.
    /// </summary>
    /// <param name="instance">The Radarr instance to query.</param>
    /// <returns>
    /// This method calls the Radarr API to fetch movies
    /// The task result contains a <see cref="List{T}"/> of <see cref="RadarrMovie"/>
    /// objects representing all movies, or <c>null</c> if the API call fails.
    /// </returns>
    Task<List<RadarrMovie>?> GetMovies(ArrInstance instance);

    /// <summary>
    /// Asynchronously retrieves a movie from the given Radarr instance.
    /// </summary>
    /// <param name="instance">The Radarr instance to query.</param>
    /// <param name="movieId">The Radarr id of the movie to fetch.</param>
    /// <returns>
    /// This method calls the Radarr API to fetch a movie
    /// The task result contains a <see cref="RadarrMovie"/>
    /// objects representing the movie, or <c>null</c> if the API call fails.
    /// </returns>
    Task<RadarrMovie?> GetMovie(ArrInstance instance, int movieId);
}
