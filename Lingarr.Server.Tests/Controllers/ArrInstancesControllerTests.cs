using System.Threading.Tasks;
using Lingarr.Core.Enum;
using Lingarr.Server.Controllers;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Models.Api;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace Lingarr.Server.Tests.Controllers;

public class ArrInstancesControllerTests
{
    [Theory]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData("sonarr,radarr")]
    [InlineData("")]
    [InlineData("plex")]
    public async Task CreateInstance_RejectsNonSonarrRadarrKind(string kind)
    {
        var service = new Mock<IArrInstanceService>();
        var controller = new ArrInstancesController(service.Object);

        var result = await controller.CreateInstance(new ArrInstanceRequest
        {
            Kind = kind,
            Name = "Main",
            Url = "http://host"
        });

        Assert.IsType<BadRequestObjectResult>(result.Result);
        service.Verify(s => s.CreateInstance(It.IsAny<ArrKind>(), It.IsAny<ArrInstanceRequest>()), Times.Never);
    }

    [Theory]
    [InlineData("sonarr", ArrKind.Sonarr)]
    [InlineData("Radarr", ArrKind.Radarr)]
    public async Task CreateInstance_AcceptsValidKind(string kind, ArrKind expected)
    {
        var service = new Mock<IArrInstanceService>();
        service
            .Setup(s => s.CreateInstance(expected, It.IsAny<ArrInstanceRequest>()))
            .ReturnsAsync(new ArrInstanceResponse { Id = 1, Kind = kind.ToLowerInvariant() });
        var controller = new ArrInstancesController(service.Object);

        var result = await controller.CreateInstance(new ArrInstanceRequest
        {
            Kind = kind,
            Name = "Main",
            Url = "http://host"
        });

        Assert.IsType<CreatedAtActionResult>(result.Result);
        service.Verify(s => s.CreateInstance(expected, It.IsAny<ArrInstanceRequest>()), Times.Once);
    }
}
