using Lingarr.Core.Entities;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Interfaces.Services.Integration;
using Lingarr.Server.Models.Integrations;

namespace Lingarr.Server.Services.Integration;

public class RadarrService : IRadarrService
{
    private readonly IIntegrationService _integrationService;

    public RadarrService(IIntegrationService integrationService)
    {
        _integrationService = integrationService;
    }

    /// <inheritdoc />
    public async Task<List<RadarrMovie>?> GetMovies(ArrInstance instance)
    {
        return await _integrationService.GetApiResponse<List<RadarrMovie>>(
            "/api/v3/movie/",
            instance);
    }

    /// <inheritdoc />
    public async Task<RadarrMovie?> GetMovie(ArrInstance instance, int moveId)
    {
        return await _integrationService.GetApiResponse<RadarrMovie>(
            $"/api/v3/movie/{moveId}",
            instance);
    }
}
