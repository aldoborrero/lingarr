using Lingarr.Core.Enum;
using Lingarr.Server.Models.Api;

namespace Lingarr.Server.Interfaces.Services;

/// <summary>
/// Manages the configured Sonarr/Radarr instances that the sync jobs iterate over.
/// </summary>
public interface IArrInstanceService
{
    /// <summary>Lists all instances, optionally filtered by kind.</summary>
    Task<List<ArrInstanceResponse>> GetInstances(ArrKind? kind = null);

    /// <summary>Gets a single instance, or <c>null</c> if it does not exist.</summary>
    Task<ArrInstanceResponse?> GetInstance(int id);

    /// <summary>Creates a new instance, encrypting the supplied API key.</summary>
    Task<ArrInstanceResponse> CreateInstance(ArrKind kind, ArrInstanceRequest request);

    /// <summary>
    /// Updates an instance. A null or empty <see cref="ArrInstanceRequest.ApiKey"/> keeps the
    /// stored key. Returns <c>null</c> if the instance does not exist.
    /// </summary>
    Task<ArrInstanceResponse?> UpdateInstance(int id, ArrInstanceRequest request);

    /// <summary>
    /// Deletes an instance and the media synced from it. Returns <c>false</c> if it does not exist.
    /// </summary>
    Task<bool> DeleteInstance(int id);
}
