using Lingarr.Core.Enum;
using Lingarr.Server.Attributes;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Models.Api;
using Microsoft.AspNetCore.Mvc;

namespace Lingarr.Server.Controllers;

[ApiController]
[LingarrAuthorize]
[Route("api/instances")]
public class ArrInstancesController : ControllerBase
{
    private readonly IArrInstanceService _instanceService;

    public ArrInstancesController(IArrInstanceService instanceService)
    {
        _instanceService = instanceService;
    }

    /// <summary>
    /// Lists the configured Sonarr/Radarr instances, optionally filtered by kind.
    /// </summary>
    /// <param name="kind">Optional filter, "sonarr" or "radarr".</param>
    [HttpGet]
    public async Task<ActionResult<List<ArrInstanceResponse>>> GetInstances([FromQuery] string? kind)
    {
        ArrKind? kindFilter = null;
        if (!string.IsNullOrEmpty(kind))
        {
            if (!TryParseKind(kind, out var parsed))
            {
                return BadRequest("kind must be 'sonarr' or 'radarr'.");
            }

            kindFilter = parsed;
        }

        return Ok(await _instanceService.GetInstances(kindFilter));
    }

    /// <summary>
    /// Retrieves a single instance by id.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ArrInstanceResponse>> GetInstance(int id)
    {
        var instance = await _instanceService.GetInstance(id);
        return instance == null ? NotFound() : Ok(instance);
    }

    /// <summary>
    /// Creates a new instance. The API key is encrypted before storage.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ArrInstanceResponse>> CreateInstance([FromBody] ArrInstanceRequest request)
    {
        if (!TryParseKind(request.Kind, out var kind))
        {
            return BadRequest("kind must be 'sonarr' or 'radarr'.");
        }

        if (!IsValidUrl(request.Url))
        {
            return BadRequest("url must be an absolute http or https URL.");
        }

        var created = await _instanceService.CreateInstance(kind, request);
        return CreatedAtAction(nameof(GetInstance), new { id = created.Id }, created);
    }

    /// <summary>
    /// Updates an instance. An empty API key keeps the stored one.
    /// </summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ArrInstanceResponse>> UpdateInstance(int id, [FromBody] ArrInstanceRequest request)
    {
        if (!IsValidUrl(request.Url))
        {
            return BadRequest("url must be an absolute http or https URL.");
        }

        var updated = await _instanceService.UpdateInstance(id, request);
        return updated == null ? NotFound() : Ok(updated);
    }

    /// <summary>
    /// Deletes an instance and the media synced from it.
    /// </summary>
    [HttpDelete("{id:int}")]
    public async Task<ActionResult> DeleteInstance(int id)
    {
        var deleted = await _instanceService.DeleteInstance(id);
        return deleted ? NoContent() : NotFound();
    }

    // Require an absolute http(s) URL. This rejects malformed input and non-http schemes; it does
    // not block internal/LAN hosts, since a Sonarr/Radarr instance normally lives on the LAN.
    private static bool IsValidUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    // Match the kind names explicitly. Enum.TryParse would also accept numeric strings ("1") and
    // comma-separated flag lists ("sonarr,radarr") as "valid", which we must reject.
    private static bool TryParseKind(string? kind, out ArrKind parsed)
    {
        switch (kind?.Trim().ToLowerInvariant())
        {
            case "sonarr":
                parsed = ArrKind.Sonarr;
                return true;
            case "radarr":
                parsed = ArrKind.Radarr;
                return true;
            default:
                parsed = default;
                return false;
        }
    }
}
