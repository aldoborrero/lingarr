using Lingarr.Core.Entities;
using Lingarr.Server.Interfaces.Providers;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Models;

namespace Lingarr.Server.Providers;

public class IntegrationSettingsProvider : IIntegrationSettingsProvider
{
    private readonly IEncryptionService _encryptionService;
    private readonly ILogger<IIntegrationSettingsProvider> _logger;

    public IntegrationSettingsProvider(
        IEncryptionService encryptionService,
        ILogger<IIntegrationSettingsProvider> logger)
    {
        _encryptionService = encryptionService;
        _logger = logger;
    }

    /// <inheritdoc />
    public IntegrationSettings? GetSettings(ArrInstance instance)
    {
        var apiKey = string.IsNullOrEmpty(instance.ApiKey)
            ? null
            : _encryptionService.Decrypt(instance.ApiKey);

        if (string.IsNullOrEmpty(instance.Url) || string.IsNullOrEmpty(apiKey))
        {
            _logger.LogError("API settings for instance '{Name}' are not configured correctly.", instance.Name);
            return null;
        }

        return new IntegrationSettings
        {
            Url = instance.Url,
            ApiKey = apiKey
        };
    }
}

