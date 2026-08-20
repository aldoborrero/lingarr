using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lingarr.Core.Data;
using Lingarr.Core.Entities;
using Lingarr.Core.Enum;
using Lingarr.Server.Interfaces.Services.Sync;
using Lingarr.Server.Services.Sync;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Lingarr.Server.Tests.Services;

/// <summary>
/// Regression tests for the cross-instance deletion bug: reconciling one instance must never
/// remove media belonging to another instance, even when the two share a Sonarr/Radarr id.
/// </summary>
public class SyncInstanceScopingTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly LingarrDbContext _context;

    public SyncInstanceScopingTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        // Match production's naming convention so EnsureCreated builds the same snake_case schema
        // the FluentMigrator migration creates.
        var options = new DbContextOptionsBuilder<LingarrDbContext>()
            .UseSqlite(_connection)
            .UseSnakeCaseNamingConvention()
            .Options;

        _context = new LingarrDbContext(options);
        _context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task RemoveNonExistentShows_OnlyDeletesTheGivenInstancesShows()
    {
        var instanceA = new ArrInstance { Kind = ArrKind.Sonarr, Name = "A", Url = "http://a", ApiKey = "k" };
        var instanceB = new ArrInstance { Kind = ArrKind.Sonarr, Name = "B", Url = "http://b", ApiKey = "k" };
        _context.ArrInstances.AddRange(instanceA, instanceB);
        await _context.SaveChangesAsync();

        // Same SonarrId 1 on both instances, plus a second show on B.
        _context.Shows.AddRange(
            new Show { ArrInstanceId = instanceA.Id, SonarrId = 1, Title = "A/1", Path = "/a/1", DateAdded = DateTime.UtcNow },
            new Show { ArrInstanceId = instanceB.Id, SonarrId = 1, Title = "B/1", Path = "/b/1", DateAdded = DateTime.UtcNow },
            new Show { ArrInstanceId = instanceB.Id, SonarrId = 2, Title = "B/2", Path = "/b/2", DateAdded = DateTime.UtcNow });
        await _context.SaveChangesAsync();

        var service = new ShowSyncService(
            _context,
            Mock.Of<IShowSync>(),
            Mock.Of<ISeasonSync>(),
            Mock.Of<IEpisodeSync>(),
            NullLogger<ShowSyncService>.Instance);

        // Instance A reports no shows: only A's show must be removed; B's are untouched.
        await service.RemoveNonExistentShows(instanceA.Id, new HashSet<int>());

        var remaining = await _context.Shows.ToListAsync();
        Assert.Equal(2, remaining.Count);
        Assert.All(remaining, show => Assert.Equal(instanceB.Id, show.ArrInstanceId));
    }

    [Fact]
    public async Task RemoveNonExistentMovies_OnlyDeletesTheGivenInstancesMovies()
    {
        var instanceA = new ArrInstance { Kind = ArrKind.Radarr, Name = "A", Url = "http://a", ApiKey = "k" };
        var instanceB = new ArrInstance { Kind = ArrKind.Radarr, Name = "B", Url = "http://b", ApiKey = "k" };
        _context.ArrInstances.AddRange(instanceA, instanceB);
        await _context.SaveChangesAsync();

        _context.Movies.AddRange(
            new Movie { ArrInstanceId = instanceA.Id, RadarrId = 1, Title = "A/1", FileName = null, Path = null, DateAdded = DateTime.UtcNow },
            new Movie { ArrInstanceId = instanceB.Id, RadarrId = 1, Title = "B/1", FileName = null, Path = null, DateAdded = DateTime.UtcNow },
            new Movie { ArrInstanceId = instanceB.Id, RadarrId = 2, Title = "B/2", FileName = null, Path = null, DateAdded = DateTime.UtcNow });
        await _context.SaveChangesAsync();

        var service = new MovieSyncService(
            _context,
            Mock.Of<IMovieSync>(),
            NullLogger<MovieSyncService>.Instance);

        await service.RemoveNonExistentMovies(instanceA.Id, new List<int>());

        var remaining = await _context.Movies.ToListAsync();
        Assert.Equal(2, remaining.Count);
        Assert.All(remaining, movie => Assert.Equal(instanceB.Id, movie.ArrInstanceId));
    }
}
