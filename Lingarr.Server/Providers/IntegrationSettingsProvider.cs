using Lingarr.Core.Entities;
using Lingarr.Server.Interfaces.Providers;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Models;

namespace Lingarr.Server.Providers;

public class IntegrationSettingsProvider : IIntegrationSettingsProvider
{
    private readonly ISettingService _settingService;
    private readonly IEncryptionService _encryptionService;
    private readonly ILogger<IIntegrationSettingsProvider> _logger;

    public IntegrationSettingsProvider(
        ISettingService settingService,
        IEncryptionService encryptionService,
        ILogger<IIntegrationSettingsProvider> logger)
    {
        _settingService = settingService;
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

    /// <inheritdoc />
    public async Task<IntegrationSettings?> GetSettings(IntegrationSettingKeys settingKeys)
    {
        var url = await _settingService.GetSetting(settingKeys.Url);
        var apiKey = await _settingService.GetEncryptedSetting(settingKeys.ApiKey);

        var variables = new Dictionary<string, string?>
        {
            { "Url", url },
            { "ApiKey", apiKey }
        };

        var missingVariables = variables.Where(kv => string.IsNullOrEmpty(kv.Value)).Select(kv => kv.Key).ToList();
        if (missingVariables.Any())
        {
            _logger.LogError("API settings are not configured correctly.");
            return null;
        }

        return new IntegrationSettings 
        { 
            Url = variables["Url"], 
            ApiKey = variables["ApiKey"] 
        };
    }
}

