using Lingarr.Core.Configuration;
using Lingarr.Core.Data;
using Lingarr.Core.Entities;
using Lingarr.Core.Enum;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Models.Api;
using Microsoft.EntityFrameworkCore;

namespace Lingarr.Server.Services;

public class ArrInstanceService : IArrInstanceService
{
    private readonly LingarrDbContext _dbContext;
    private readonly IEncryptionService _encryptionService;
    private readonly ILogger<ArrInstanceService> _logger;

    public ArrInstanceService(
        LingarrDbContext dbContext,
        IEncryptionService encryptionService,
        ILogger<ArrInstanceService> logger)
    {
        _dbContext = dbContext;
        _encryptionService = encryptionService;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<List<ArrInstanceResponse>> GetInstances(ArrKind? kind = null)
    {
        var query = _dbContext.ArrInstances.AsQueryable();
        if (kind.HasValue)
        {
            query = query.Where(instance => instance.Kind == kind.Value);
        }

        var instances = await query.OrderBy(instance => instance.Id).ToListAsync();
        return instances.Select(ToResponse).ToList();
    }

    /// <inheritdoc />
    public async Task<ArrInstanceResponse?> GetInstance(int id)
    {
        var instance = await _dbContext.ArrInstances.FindAsync(id);
        return instance == null ? null : ToResponse(instance);
    }

    /// <inheritdoc />
    public async Task<ArrInstanceResponse> CreateInstance(ArrKind kind, ArrInstanceRequest request)
    {
        var instance = new ArrInstance
        {
            Kind = kind,
            Name = request.Name,
            Url = request.Url,
            ApiKey = Encrypt(request.ApiKey),
            DefaultInclude = request.DefaultInclude,
            SettingsCompleted = request.SettingsCompleted
        };

        _dbContext.ArrInstances.Add(instance);
        await _dbContext.SaveChangesAsync();
        await RefreshCompletionFlag(kind);

        return ToResponse(instance);
    }

    /// <inheritdoc />
    public async Task<ArrInstanceResponse?> UpdateInstance(int id, ArrInstanceRequest request)
    {
        var instance = await _dbContext.ArrInstances.FindAsync(id);
        if (instance == null)
        {
            return null;
        }

        instance.Name = request.Name;
        instance.Url = request.Url;
        instance.DefaultInclude = request.DefaultInclude;
        instance.SettingsCompleted = request.SettingsCompleted;

        // Only overwrite the key when a new one is supplied, so callers can update other fields
        // without resending the secret.
        if (!string.IsNullOrEmpty(request.ApiKey))
        {
            instance.ApiKey = _encryptionService.Encrypt(request.ApiKey);
        }

        await _dbContext.SaveChangesAsync();
        await RefreshCompletionFlag(instance.Kind);

        return ToResponse(instance);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteInstance(int id)
    {
        var instance = await _dbContext.ArrInstances.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id);
        if (instance == null)
        {
            return false;
        }

        // Set-based deletes so a large library isn't materialised just to be removed; seasons,
        // episodes and images cascade at the DB level (foreign keys on the shows/movies tables).
        // Wrapped in a transaction so the instance and its media are removed atomically.
        await using (var transaction = await _dbContext.Database.BeginTransactionAsync())
        {
            await _dbContext.Shows.Where(show => show.ArrInstanceId == id).ExecuteDeleteAsync();
            await _dbContext.Movies.Where(movie => movie.ArrInstanceId == id).ExecuteDeleteAsync();
            await _dbContext.ArrInstances.Where(i => i.Id == id).ExecuteDeleteAsync();
            await transaction.CommitAsync();
        }

        await RefreshCompletionFlag(instance.Kind);

        return true;
    }

    /// <summary>
    /// Keeps the legacy <c>{kind}_settings_completed</c> flag in sync with the instances, so the
    /// Shows/Movies pages (which still gate on it) reflect whether any usable instance of that kind
    /// exists. "Usable" means it has both a URL and an API key.
    /// </summary>
    private async Task RefreshCompletionFlag(ArrKind kind)
    {
        // Best-effort: the instance mutation is already committed, so a failure here must not fail
        // the request. The flag is derived state and StartupService reconciles it on the next boot.
        try
        {
            var key = kind == ArrKind.Sonarr
                ? SettingKeys.Integration.SonarrSettingsCompleted
                : SettingKeys.Integration.RadarrSettingsCompleted;

            var completed = await _dbContext.ArrInstances
                .AnyAsync(instance => instance.Kind == kind && instance.Url != string.Empty && instance.ApiKey != string.Empty);
            var value = completed ? "true" : "false";

            var setting = await _dbContext.Settings.FindAsync(key);
            if (setting == null)
            {
                _dbContext.Settings.Add(new Setting { Key = key, Value = value });
                await _dbContext.SaveChangesAsync();
            }
            else if (setting.Value != value)
            {
                setting.Value = value;
                await _dbContext.SaveChangesAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to refresh the {Kind} settings-completed flag; it will be reconciled on next startup.", kind);
        }
    }

    private string Encrypt(string? plaintext) =>
        string.IsNullOrEmpty(plaintext) ? string.Empty : _encryptionService.Encrypt(plaintext);

    private static ArrInstanceResponse ToResponse(ArrInstance instance) => new()
    {
        Id = instance.Id,
        Kind = instance.Kind.ToString().ToLowerInvariant(),
        Name = instance.Name,
        Url = instance.Url,
        DefaultInclude = instance.DefaultInclude,
        SettingsCompleted = instance.SettingsCompleted,
        HasApiKey = !string.IsNullOrEmpty(instance.ApiKey)
    };
}
