using Lingarr.Core.Entities;
using Lingarr.Server.Models;

namespace Lingarr.Server.Interfaces.Providers;

public interface IIntegrationSettingsProvider
{
    /// <summary>
    /// Resolves the integration settings for a specific <see cref="ArrInstance"/>, decrypting its
    /// stored API key.
    /// </summary>
    /// <param name="instance">The Sonarr/Radarr instance to resolve settings for.</param>
    /// <returns>
    /// An <see cref="IntegrationSettings"/> object, or <c>null</c> if the instance is missing its
    /// URL or API key.
    /// </returns>
    IntegrationSettings? GetSettings(ArrInstance instance);
}