using Lingarr.Core.Entities;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Interfaces.Services.Integration;
using Lingarr.Server.Models.Integrations;

namespace Lingarr.Server.Services.Integration;

public class SonarrService : ISonarrService
{
    private readonly IIntegrationService _integrationService;

    public SonarrService(IIntegrationService integrationService)
    {
        _integrationService = integrationService;
    }

    /// <inheritdoc />
    public async Task<List<SonarrShow>?> GetShows(ArrInstance instance)
    {
        return await _integrationService.GetApiResponse<List<SonarrShow>>(
            "/api/v3/series/",
            instance);
    }

    /// <inheritdoc />
    public async Task<List<SonarrEpisode>?> GetEpisodes(ArrInstance instance, int seriesNumber, int seasonNumber)
    {
        return await _integrationService.GetApiResponse<List<SonarrEpisode>>(
            $"/api/v3/episode?seriesId={seriesNumber}&seasonNumber={seasonNumber}&includeImages=true",
            instance);
    }

    /// <inheritdoc />
    public async Task<SonarrEpisode?> GetEpisode(ArrInstance instance, int episodeNumber)
    {
        return await _integrationService.GetApiResponse<SonarrEpisode>(
            $"/api/v3/episode/{episodeNumber}?includeImages=true",
            instance);
    }

    /// <inheritdoc />
    public async Task<SonarrEpisodePath?> GetEpisodePath(ArrInstance instance, int episodeId)
    {
        return await _integrationService.GetApiResponse<SonarrEpisodePath>(
            $"/api/v3/episode/{episodeId}",
            instance);
    }
}
