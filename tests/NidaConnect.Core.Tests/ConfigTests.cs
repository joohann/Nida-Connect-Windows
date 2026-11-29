using NidaConnect.Core.Configuration;

namespace NidaConnect.Core.Tests;

public class ConfigTests
{
    [Fact]
    public void Reads_the_central_config()
    {
        var config = new JsonConfigLoader(Path.Combine(AppContext.BaseDirectory, "config.json")).Load();

        Assert.False(string.IsNullOrWhiteSpace(config.AppName));
        Assert.False(string.IsNullOrWhiteSpace(config.ExecutableName));
        Assert.Equal("nida", config.HomeAssistant.IntegrationDomain);
        Assert.Equal(15, config.Away.DistanceKm);
        Assert.Equal("https", config.Standalone.SoundLibraryUrl.Scheme);
        Assert.Equal("https", config.Standalone.PlaceSearchUrl.Scheme);
    }
}
