using Lingarr.Core.Entities;
using Lingarr.Core.Enum;
using Lingarr.Server.Interfaces.Providers;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Providers;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Lingarr.Server.Tests.Services;

public class IntegrationSettingsProviderTests
{
    private static IntegrationSettingsProvider CreateProvider(Mock<IEncryptionService> encryption)
    {
        return new IntegrationSettingsProvider(
            Mock.Of<ISettingService>(),
            encryption.Object,
            NullLogger<IIntegrationSettingsProvider>.Instance);
    }

    [Fact]
    public void GetSettings_ForConfiguredInstance_DecryptsApiKey()
    {
        var encryption = new Mock<IEncryptionService>();
        encryption.Setup(e => e.Decrypt("cipher")).Returns("secret");
        var provider = CreateProvider(encryption);

        var instance = new ArrInstance
        {
            Kind = ArrKind.Sonarr,
            Name = "Sonarr",
            Url = "http://sonarr:8989",
            ApiKey = "cipher"
        };

        var settings = provider.GetSettings(instance);

        Assert.NotNull(settings);
        Assert.Equal("http://sonarr:8989", settings!.Url);
        Assert.Equal("secret", settings.ApiKey);
    }

    [Fact]
    public void GetSettings_WhenUrlMissing_ReturnsNull()
    {
        var encryption = new Mock<IEncryptionService>();
        encryption.Setup(e => e.Decrypt(It.IsAny<string>())).Returns("secret");
        var provider = CreateProvider(encryption);

        var instance = new ArrInstance
        {
            Kind = ArrKind.Radarr,
            Name = "Radarr",
            Url = "",
            ApiKey = "cipher"
        };

        Assert.Null(provider.GetSettings(instance));
    }

    [Fact]
    public void GetSettings_WhenApiKeyMissing_ReturnsNullWithoutDecrypting()
    {
        var encryption = new Mock<IEncryptionService>();
        var provider = CreateProvider(encryption);

        var instance = new ArrInstance
        {
            Kind = ArrKind.Sonarr,
            Name = "Sonarr",
            Url = "http://sonarr:8989",
            ApiKey = ""
        };

        Assert.Null(provider.GetSettings(instance));
        encryption.Verify(e => e.Decrypt(It.IsAny<string>()), Times.Never);
    }
}
