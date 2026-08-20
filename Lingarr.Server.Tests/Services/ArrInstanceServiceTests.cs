using System;
using System.Threading.Tasks;
using Lingarr.Core.Configuration;
using Lingarr.Core.Data;
using Lingarr.Core.Entities;
using Lingarr.Core.Enum;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Models.Api;
using Lingarr.Server.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Lingarr.Server.Tests.Services;

public class ArrInstanceServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly LingarrDbContext _context;
    private readonly ArrInstanceService _service;

    public ArrInstanceServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        // Match production's naming convention so EnsureCreated builds the same snake_case schema
        // the FluentMigrator migration creates (arr_instances, arr_instance_id, ...).
        var options = new DbContextOptionsBuilder<LingarrDbContext>()
            .UseSqlite(_connection)
            .UseSnakeCaseNamingConvention()
            .Options;

        _context = new LingarrDbContext(options);
        _context.Database.EnsureCreated();

        var encryption = new Mock<IEncryptionService>();
        encryption.Setup(e => e.Encrypt(It.IsAny<string>())).Returns<string>(value => $"enc({value})");

        _service = new ArrInstanceService(_context, encryption.Object, NullLogger<ArrInstanceService>.Instance);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task CreateInstance_EncryptsKeyAndNeverReturnsIt()
    {
        var response = await _service.CreateInstance(ArrKind.Sonarr, new ArrInstanceRequest
        {
            Name = "Main",
            Url = "http://sonarr:8989",
            ApiKey = "secret"
        });

        Assert.Equal("sonarr", response.Kind);
        Assert.True(response.HasApiKey);

        var stored = await _context.ArrInstances.FindAsync(response.Id);
        Assert.Equal("enc(secret)", stored!.ApiKey);
    }

    [Fact]
    public async Task UpdateInstance_WithoutApiKey_KeepsStoredKey()
    {
        var created = await _service.CreateInstance(ArrKind.Radarr, new ArrInstanceRequest
        {
            Name = "Main",
            Url = "http://radarr:7878",
            ApiKey = "original"
        });

        var updated = await _service.UpdateInstance(created.Id, new ArrInstanceRequest
        {
            Name = "Renamed",
            Url = "http://radarr:7878",
            ApiKey = null
        });

        Assert.NotNull(updated);
        Assert.Equal("Renamed", updated!.Name);
        Assert.True(updated.HasApiKey);

        var stored = await _context.ArrInstances.FindAsync(created.Id);
        Assert.Equal("enc(original)", stored!.ApiKey);
    }

    [Fact]
    public async Task DeleteInstance_RemovesInstanceAndItsMedia()
    {
        var created = await _service.CreateInstance(ArrKind.Sonarr, new ArrInstanceRequest
        {
            Name = "Main",
            Url = "http://sonarr:8989",
            ApiKey = "secret"
        });

        // Build a show with a season, episode and image so the delete exercises the DB-level
        // cascade to seasons/episodes/images (not just the top-level show row).
        var show = new Show
        {
            ArrInstanceId = created.Id,
            SonarrId = 1,
            Title = "Show",
            Path = "/show",
            DateAdded = DateTime.UtcNow
        };
        var season = new Season { SeasonNumber = 1, Show = show };
        season.Episodes.Add(new Episode { SonarrId = 10, EpisodeNumber = 1, Title = "Ep", Season = season });
        show.Seasons.Add(season);
        show.Images.Add(new Image { Type = "poster", Path = "/poster", Show = show });
        _context.Shows.Add(show);
        await _context.SaveChangesAsync();

        var deleted = await _service.DeleteInstance(created.Id);

        Assert.True(deleted);
        Assert.Empty(await _context.ArrInstances.ToListAsync());
        Assert.Empty(await _context.Shows.ToListAsync());
        Assert.Empty(await _context.Seasons.ToListAsync());
        Assert.Empty(await _context.Episodes.ToListAsync());
        Assert.Empty(await _context.Images.ToListAsync());
    }

    [Fact]
    public async Task DeleteInstance_WhenMissing_ReturnsFalse()
    {
        Assert.False(await _service.DeleteInstance(999));
    }

    [Fact]
    public async Task CreateInstance_MarksTheKindSettingsCompleted()
    {
        await _service.CreateInstance(ArrKind.Sonarr, new ArrInstanceRequest
        {
            Name = "Main",
            Url = "http://sonarr:8989",
            ApiKey = "secret"
        });

        var flag = await _context.Settings.FindAsync(SettingKeys.Integration.SonarrSettingsCompleted);
        Assert.Equal("true", flag?.Value);
    }

    [Fact]
    public async Task DeleteInstance_ClearsCompletedWhenNoInstancesRemain()
    {
        var created = await _service.CreateInstance(ArrKind.Radarr, new ArrInstanceRequest
        {
            Name = "Movies",
            Url = "http://radarr:7878",
            ApiKey = "secret"
        });

        await _service.DeleteInstance(created.Id);

        var flag = await _context.Settings.FindAsync(SettingKeys.Integration.RadarrSettingsCompleted);
        Assert.Equal("false", flag?.Value);
    }
}
