using NidaConnect.Core.HomeAssistant;

namespace NidaConnect.Core.Tests;

public class DiscoveredServerTests
{
    private static readonly string[] Txt =
    [
        "location_name=Thuis",
        "uuid=abc123",
        "version=2026.11.3",
        "external_url=https://ha.example.nl",
        "internal_url=http://192.168.0.20:8123",
        "base_url=http://192.168.0.20:8123",
        "requires_api_password=True",
    ];

    [Fact]
    public void Reads_name_uuid_version_and_the_internal_address()
    {
        var server = DiscoveredServer.FromAnnouncement(DiscoveredServer.ParseTxt(Txt), "Thuis", hostName: null)!;

        Assert.Equal(new DiscoveredServer("abc123", "Thuis", "http://192.168.0.20:8123", "2026.11.3", null), server);
    }

    [Fact]
    public void Prefers_the_local_host_name_over_the_announced_ip()
    {
        var server = DiscoveredServer.FromAnnouncement(DiscoveredServer.ParseTxt(Txt), "Thuis", "homeassistant.local.")!;

        Assert.Equal("http://homeassistant.local:8123", server.Address);
        Assert.Equal("192.168.0.20", server.IpAddress);
    }

    [Fact]
    public void Keeps_a_named_address_and_ignores_other_host_names()
    {
        var named = DiscoveredServer.FromAnnouncement(DiscoveredServer.ParseTxt(["internal_url=http://ha.lan:8123"]), "HA", "homeassistant.local")!;
        var odd = DiscoveredServer.FromAnnouncement(DiscoveredServer.ParseTxt(Txt), "Thuis", "evil.example.com")!;

        Assert.Equal("http://ha.lan:8123", named.Address);
        Assert.Equal("http://192.168.0.20:8123", odd.Address);
    }

    [Fact]
    public void Keeps_the_ip_when_the_host_name_is_home_assistants_uuid()
    {
        var server = DiscoveredServer.FromAnnouncement(DiscoveredServer.ParseTxt(["internal_url=http://192.168.0.200"]), "ha",
            "f29e6837917a4cc0bd67e37eb3b1dddf.local")!;

        Assert.Equal("http://192.168.0.200", server.Address);
    }

    [Fact]
    public void Falls_back_to_the_instance_name_and_the_address_as_id()
    {
        var server = DiscoveredServer.FromAnnouncement(DiscoveredServer.ParseTxt(["base_url=http://10.0.0.5:8123"]), "Home", null)!;

        Assert.Equal("Home", server.Name);
        Assert.Equal("http://10.0.0.5:8123", server.Id);
    }

    [Fact]
    public void Without_a_usable_address_it_is_not_a_server()
    {
        Assert.Null(DiscoveredServer.FromAnnouncement(DiscoveredServer.ParseTxt(["location_name=Thuis", "base_url="]), "Thuis", null));
    }
}
