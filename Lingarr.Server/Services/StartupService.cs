using Lingarr.Core.Configuration;
using Lingarr.Core.Data;
using Lingarr.Core.Entities;
using Lingarr.Core.Enum;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Services.Plugins;
using Lingarr.Server.Services.Translation;
using Microsoft.EntityFrameworkCore;

namespace Lingarr.Server.Services;

public class StartupService : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<StartupService> _logger;

    public StartupService(IServiceProvider serviceProvider, ILogger<StartupService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    /// <summary>
    /// Initializes the application by validating and updating integration settings for integration services.
    /// This method is part of the application startup process and ensures all required service
    /// configurations are properly set.
    /// </summary>
    /// <param name="cancellationToken">Allows for cancellation of the startup process.</param>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<LingarrDbContext>();

        await NormaliseServiceType(dbContext);
        await ApplySettingsFromEnvironment(dbContext);

        var pluginRegistry = scope.ServiceProvider.GetService<IPluginRegistry>();
        var pluginLoader = scope.ServiceProvider.GetService<PluginLoader>();
        if (pluginRegistry is not null)
        {
            await SyncPluginSettings(dbContext, pluginRegistry, pluginLoader?.LoadingEnabled ?? false);
        }

        // Env vars are applied to the flat settings above, but the M0019 migration that seeds the
        // default instances runs earlier (before env vars), so on an env-configured fresh install
        // those instances are created empty. Fill them from the flat settings here.
        var encryptionService = scope.ServiceProvider.GetRequiredService<IEncryptionService>();
        await SeedInstanceFromFlatSettings(dbContext, encryptionService, ArrKind.Radarr);
        await SeedInstanceFromFlatSettings(dbContext, encryptionService, ArrKind.Sonarr);

        await UpdateCompletionFromInstances(dbContext, ArrKind.Radarr);
        await UpdateCompletionFromInstances(dbContext, ArrKind.Sonarr);
    }

    /// <summary>
    /// Bridges the flat <c>{kind}_url</c>/<c>{kind}_api_key</c> settings (populated from env vars)
    /// into the default instance the M0019 migration seeded. Only fills an instance that is still
    /// empty, so an instance already configured through the UI/API is never clobbered.
    /// </summary>
    private async Task SeedInstanceFromFlatSettings(
        LingarrDbContext dbContext,
        IEncryptionService encryptionService,
        ArrKind kind)
    {
        var (urlKey, apiKeyKey) = kind == ArrKind.Radarr
            ? (SettingKeys.Integration.RadarrUrl, SettingKeys.Integration.RadarrApiKey)
            : (SettingKeys.Integration.SonarrUrl, SettingKeys.Integration.SonarrApiKey);

        var flat = await dbContext.Settings
            .Where(s => s.Key == urlKey || s.Key == apiKeyKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value);

        var url = flat.GetValueOrDefault(urlKey);
        var apiKey = flat.GetValueOrDefault(apiKeyKey);
        if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(apiKey))
        {
            return;
        }

        // If a usable instance of this kind already exists (configured via the UI/API), do nothing:
        // env config must only fill the still-empty default, never add a second connection.
        var alreadyConfigured = await dbContext.ArrInstances
            .AnyAsync(i => i.Kind == kind && i.Url != string.Empty && i.ApiKey != string.Empty);
        if (alreadyConfigured)
        {
            return;
        }

        // Fill only a completely empty default (lowest id). If it was deleted, don't resurrect it;
        // if partially filled through the UI, don't clobber it.
        var instance = await dbContext.ArrInstances
            .Where(i => i.Kind == kind)
            .OrderBy(i => i.Id)
            .FirstOrDefaultAsync();
        if (instance == null || !string.IsNullOrEmpty(instance.Url) || !string.IsNullOrEmpty(instance.ApiKey))
        {
            return;
        }

        instance.Url = url;
        // Env-applied flat keys are stored in clear text; Encrypt(Decrypt(...)) normalises a
        // plaintext-or-already-encrypted value to ciphertext, matching UI-created instances.
        instance.ApiKey = encryptionService.Encrypt(encryptionService.Decrypt(apiKey));
        await dbContext.SaveChangesAsync();

        _logger.LogInformation("Seeded the default {Kind} instance from environment configuration.", kind);
    }

    /// <summary>
    /// Synchronizes plugin-declared settings with the database, creating missing rows and
    /// removing rows for plugins that are no longer loaded.
    /// </summary>
    private async Task SyncPluginSettings(
        LingarrDbContext dbContext,
        IPluginRegistry pluginRegistry,
        bool pluginLoadingEnabled)
    {
        var pluginEntries = pluginRegistry.All
            .Where(plugin => !plugin.IsBuiltIn)
            .ToList();

        await AddDeclaredSettings(dbContext, pluginEntries);

        if (pluginLoadingEnabled)
        {
            await RemoveOrphanedSettings(dbContext, pluginEntries);
        }
    }

    private async Task AddDeclaredSettings(LingarrDbContext dbContext, IReadOnlyList<RegisteredPlugin> pluginEntries)
    {
        var declaredKeys = pluginEntries
            .SelectMany(plugin => plugin.Manifest.Settings.Select(field => field.Key))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existingByKey = await dbContext.Settings
            .Where(setting => declaredKeys.Contains(setting.Key))
            .ToDictionaryAsync(
                setting => setting.Key,
                StringComparer.OrdinalIgnoreCase);

        foreach (var plugin in pluginEntries)
        {
            var provider = plugin.Manifest.Provider;
            foreach (var field in plugin.Manifest.Settings)
            {
                if (!existingByKey.TryGetValue(field.Key, out var existing))
                {
                    dbContext.Settings.Add(new Setting
                    {
                        Key = field.Key,
                        Value = field.Default ?? string.Empty,
                        Provider = provider
                    });
                    _logger.LogInformation("Added plugin setting {Key} for {Provider}.", field.Key, provider);
                    continue;
                }

                if (existing.Provider is null)
                {
                    _logger.LogWarning(
                        "Plugin {Provider} declares key {Key} but a built-in setting with that key already exists; skipping.",
                        provider,
                        field.Key);
                    continue;
                }

                if (!string.Equals(existing.Provider, provider, StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning(
                        "Plugin {Provider} declares key {Key} but it is already owned by {Owner}; skipping.",
                        provider,
                        field.Key,
                        existing.Provider);
                }
            }
        }

        await dbContext.SaveChangesAsync();
    }

    private async Task RemoveOrphanedSettings(LingarrDbContext dbContext, IReadOnlyList<RegisteredPlugin> pluginEntries)
    {
        var loadedProviders = new HashSet<string>(
            pluginEntries.Select(plugin => plugin.Manifest.Provider),
            StringComparer.OrdinalIgnoreCase);

        var ownedRows = await dbContext.Settings
            .Where(setting => setting.Provider != null)
            .ToListAsync();

        var orphaned = ownedRows
            .Where(setting => !loadedProviders.Contains(setting.Provider!))
            .ToList();

        if (orphaned.Count == 0)
        {
            return;
        }

        dbContext.Settings.RemoveRange(orphaned);
        await dbContext.SaveChangesAsync();

        foreach (var setting in orphaned)
        {
            _logger.LogInformation(
                "Removed orphaned setting {Key} owned by {Owner} (plugin not loaded).",
                setting.Key,
                setting.Provider);
        }
    }

    /// <summary>
    /// Ensures the service_type setting is stored as a JSON array. The setting historically held a
    /// single service identifier; on every startup we promote legacy single-value rows (existing
    /// installs and fresh seeds alike) to the ordered-list form used by the rest of the system.
    /// </summary>
    /// <param name="dbContext">The database context used to access and update settings.</param>
    private async Task NormaliseServiceType(LingarrDbContext dbContext)
    {
        var setting = await dbContext.Settings
            .FirstOrDefaultAsync(s => s.Key == SettingKeys.Translation.ServiceType);

        if (setting == null || string.IsNullOrEmpty(setting.Value))
        {
            return;
        }

        if (setting.Value.TrimStart().StartsWith('['))
        {
            return;
        }

        setting.Value = TranslationServices.Normalise(setting.Value, _logger);
        await dbContext.SaveChangesAsync();

        _logger.LogInformation("Normalised service_type setting to JSON-array.");
    }

    /// <summary>
    /// Reflects whether any usable instance of the given kind exists into the legacy
    /// <c>{kind}_settings_completed</c> flag that the Shows/Movies pages still gate on, so an
    /// existing deployment configured only through instances shows its media after a restart.
    /// "Usable" means the instance has both a URL and an API key.
    /// </summary>
    private async Task UpdateCompletionFromInstances(LingarrDbContext dbContext, ArrKind kind)
    {
        var completedKey = kind == ArrKind.Radarr
            ? SettingKeys.Integration.RadarrSettingsCompleted
            : SettingKeys.Integration.SonarrSettingsCompleted;

        var completed = await dbContext.ArrInstances
            .AnyAsync(instance => instance.Kind == kind && instance.Url != string.Empty && instance.ApiKey != string.Empty);
        var value = completed ? "true" : "false";

        var setting = await dbContext.Settings.FindAsync(completedKey);
        if (setting == null)
        {
            dbContext.Settings.Add(new Setting { Key = completedKey, Value = value });
            await dbContext.SaveChangesAsync();
            return;
        }

        if (setting.Value != value)
        {
            setting.Value = value;
            await dbContext.SaveChangesAsync();
            _logger.LogInformation("{Kind} settings completed = {Value}.", kind, value);
        }
    }

    /// <summary>
    /// Applies settings from environment variables to the database.
    /// </summary>
    /// <param name="dbContext">The database context used to access and update settings.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async Task ApplySettingsFromEnvironment(LingarrDbContext dbContext)
    {
        var environmentSettings = new Dictionary<string, string>
        {
            { "RADARR_URL", SettingKeys.Integration.RadarrUrl },
            { "RADARR_API_KEY", SettingKeys.Integration.RadarrApiKey },
            { "SONARR_URL", SettingKeys.Integration.SonarrUrl },
            { "SONARR_API_KEY", SettingKeys.Integration.SonarrApiKey },
            { "SOURCE_LANGUAGES", SettingKeys.Translation.SourceLanguages },
            { "TARGET_LANGUAGES", SettingKeys.Translation.TargetLanguages },

            { "SERVICE_TYPE", SettingKeys.Translation.ServiceType },
            { "LIBRE_TRANSLATE_URL", SettingKeys.Translation.LibreTranslate.Url },
            { "LIBRE_TRANSLATE_API_KEY", SettingKeys.Translation.LibreTranslate.ApiKey },
            { "AI_PROMPT", SettingKeys.Translation.AiPrompt },
            { "AI_USER_PROMPT", SettingKeys.Translation.AiUserPrompt },
            { "PROOFREAD_PROMPT", SettingKeys.Translation.ProofreadPrompt },
            { "PROOFREAD_USER_PROMPT", SettingKeys.Translation.ProofreadUserPrompt },

            { "OPENAI_MODEL", SettingKeys.Translation.OpenAi.Model },
            { "OPENAI_API_KEY", SettingKeys.Translation.OpenAi.ApiKey },

            { "ANTHROPIC_MODEL", SettingKeys.Translation.Anthropic.Model },
            { "ANTHROPIC_API_KEY", SettingKeys.Translation.Anthropic.ApiKey },
            { "ANTHROPIC_VERSION", SettingKeys.Translation.Anthropic.Version },

            { "LOCAL_AI_MODEL", SettingKeys.Translation.LocalAi.Model },
            { "LOCAL_AI_API_KEY", SettingKeys.Translation.LocalAi.ApiKey },
            { "LOCAL_AI_ENDPOINT", SettingKeys.Translation.LocalAi.Endpoint },

            { "GEMINI_MODEL", SettingKeys.Translation.Gemini.Model },
            { "GEMINI_API_KEY", SettingKeys.Translation.Gemini.ApiKey },

            { "DEEPSEEK_MODEL", SettingKeys.Translation.DeepSeek.Model },
            { "DEEPSEEK_API_KEY", SettingKeys.Translation.DeepSeek.ApiKey },

            { "MISTRAL_MODEL", SettingKeys.Translation.Mistral.Model },
            { "MISTRAL_API_KEY", SettingKeys.Translation.Mistral.ApiKey },

            { "XAI_MODEL", SettingKeys.Translation.XAi.Model },
            { "XAI_API_KEY", SettingKeys.Translation.XAi.ApiKey },

            { "DEEPL_API_KEY", SettingKeys.Translation.DeepL.DeeplApiKey },

            { "AUTH_ENABLED", SettingKeys.Authentication.AuthEnabled },
            { "TELEMETRY_ENABLED", SettingKeys.Telemetry.TelemetryEnabled }
        };

        foreach (var (envVar, settingKey) in environmentSettings)
        {
            var value = ReadFromFileEnv(envVar + "_FILE") ?? Environment.GetEnvironmentVariable(envVar);
            if (string.IsNullOrEmpty(value))
            {
                continue;
            }
            
            if (settingKey == SettingKeys.Translation.ServiceType)
            {
                value = TranslationServices.Normalise(value, _logger);
            }

            var setting = await dbContext.Settings.FirstOrDefaultAsync(s => s.Key == settingKey);
            if (setting != null)
            {
                setting.Value = value;
                await dbContext.SaveChangesAsync();
            }

            _logger.LogInformation($"Updated setting '{settingKey}' from environment variable '{envVar}'.");
        }
    }

    private static string? ReadFromFileEnv(string fileEnvVar)
    {
        var path = Environment.GetEnvironmentVariable(fileEnvVar);
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        try
        {
            return File.ReadAllText(path).TrimEnd('\r', '\n');
        }
        catch
        {
            return null;
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
