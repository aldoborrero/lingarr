using Lingarr.Core.Data;
using Lingarr.Core.Entities;
using Lingarr.Core.Enum;
using Lingarr.Server.Attributes;
using Lingarr.Server.Interfaces.Providers;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Lingarr.Server.Controllers;

[ApiController]
[LingarrAuthorize]
[Route("api/[controller]")]
public class ImageController : ControllerBase
{
    private readonly IIntegrationSettingsProvider _settingsProvider;
    private readonly IImageService _imageService;
    private readonly LingarrDbContext _dbContext;

    public ImageController(
        IIntegrationSettingsProvider settingsProvider,
        IImageService imageService,
        LingarrDbContext dbContext)
    {
        _settingsProvider = settingsProvider;
        _imageService = imageService;
        _dbContext = dbContext;
    }

    /// <summary>
    /// Retrieves images related to a TV show based on the specified path.
    /// </summary>
    /// <param name="path">The API path for accessing the TV show images. This path is appended to the Sonarr API URL.</param>
    /// <returns>Returns an HTTP response with the images if the request is successful; otherwise, it returns an error response.</returns>
    [HttpGet("show/{*path}")]
    public async Task<IActionResult> ShowImages(string path, [FromQuery] int? instanceId)
    {
        var settings = await ResolveSettings(ArrKind.Sonarr, instanceId);
        if (settings == null)
        {
            return BadRequest("No Sonarr instance is configured.");
        }

        var strippedPath = StripBeforeMediaCover(path);
        var url = $"{settings.Url}/api/v3/{strippedPath}?apikey={settings.ApiKey}";

        return await _imageService.GetApiResponse(url);
    }

    /// <summary>
    /// Retrieves images related to a movie based on the specified path.
    /// </summary>
    /// <param name="path">The API path for accessing the movie images. This path is appended to the Radarr API URL.</param>
    /// <returns>Returns an HTTP response with the images if the request is successful; otherwise, it returns an error response.</returns>
    [HttpGet("movie/{*path}")]
    public async Task<IActionResult> MovieImages(string path, [FromQuery] int? instanceId)
    {
        var settings = await ResolveSettings(ArrKind.Radarr, instanceId);
        if (settings == null)
        {
            return BadRequest("No Radarr instance is configured.");
        }

        var strippedPath = StripBeforeMediaCover(path);
        var url = $"{settings.Url}/api/v3/{strippedPath}?apikey={settings.ApiKey}";

        return await _imageService.GetApiResponse(url);
    }

    /// <summary>
    /// Resolves the connection settings used to proxy an image. When the caller knows which
    /// instance owns the media it passes <paramref name="instanceId"/> so the right instance is
    /// used; otherwise the first configured instance of the kind is used as a fallback.
    /// </summary>
    private async Task<IntegrationSettings?> ResolveSettings(ArrKind kind, int? instanceId)
    {
        var configured = _dbContext.ArrInstances
            .Where(instance => instance.Kind == kind && instance.Url != string.Empty && instance.ApiKey != string.Empty);

        var instance = instanceId.HasValue
            ? await configured.FirstOrDefaultAsync(instance => instance.Id == instanceId.Value)
            : await configured.OrderBy(instance => instance.Id).FirstOrDefaultAsync();

        return instance == null ? null : _settingsProvider.GetSettings(instance);
    }

    /// <summary>
    /// Strips everything before /MediaCover in the path
    /// </summary>
    /// <param name="path">The original path</param>
    /// <returns>The path starting from MediaCover</returns>
    private static string StripBeforeMediaCover(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return path;
        }

        const string mediaCoverSegment = "MediaCover";
        var index = path.IndexOf(mediaCoverSegment, StringComparison.OrdinalIgnoreCase);
        
        return index >= 0 ? path.Substring(index) : path;
    }
}