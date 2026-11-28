using System.Text.Json;
using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Sounds;

namespace NidaConnect.Core.Tests;

public class HomeAssistantParsingTests
{
    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement.Clone();

    [Theory]
    [InlineData("homeassistant.local:8123", "http://homeassistant.local:8123", true)]
    [InlineData("192.168.0.200:8123/", "http://192.168.0.200:8123", true)]
    [InlineData("ha.example.nl", "https://ha.example.nl", false)]
    [InlineData("https://abc.ui.nabu.casa", "https://abc.ui.nabu.casa", false)]
    public void Server_address_gets_the_right_scheme(string input, string expected, bool local)
    {
        var address = ServerAddress.Parse(input)!;

        Assert.Equal(expected, address.ToString());
        Assert.Equal(local, address.IsLocal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ftp://ha.example.nl")]
    [InlineData("https://ha.example.nl/?x=1")]
    [InlineData("https://user@ha.example.nl")]
    public void Server_address_rejects_what_is_not_an_address(string input)
    {
        Assert.Null(ServerAddress.Parse(input));
    }

    [Fact]
    public void Server_address_builds_the_websocket_and_auth_addresses()
    {
        Assert.Equal("ws://homeassistant.local:8123/api/websocket", ServerAddress.Parse("homeassistant.local:8123")!.WebSocketUri.ToString());
        Assert.Equal("wss://ha.example.nl/api/websocket", ServerAddress.Parse("ha.example.nl")!.WebSocketUri.ToString());
        Assert.Equal("https://ha.example.nl/auth/token", ServerAddress.Parse("ha.example.nl")!.Resolve("auth/token").ToString());
    }

    [Fact]
    public void Routes_try_home_first_and_skip_duplicates()
    {
        var endpoints = new HaEndpoints("http://192.168.0.200:8123", "https://ha.example.nl", "https://abc.ui.nabu.casa", "Thuis");

        var routes = endpoints.Routes(ServerAddress.Parse("https://ha.example.nl")!);

        Assert.Equal(["http://192.168.0.200:8123", "https://ha.example.nl", "https://abc.ui.nabu.casa"], routes.Select(r => r.ToString()));
        Assert.True(endpoints.IsCloud(ServerAddress.Parse("abc.ui.nabu.casa")!));
    }

    [Fact]
    public void Entities_come_from_the_registry_by_unique_id_even_when_renamed()
    {
        var registry = Json("""
            [
              {"platform":"nida","entity_id":"sensor.ochtendgebed","unique_id":"E1_fajr","config_entry_id":"E1"},
              {"platform":"nida","entity_id":"sensor.nida_dhuhr","unique_id":"E1_dhuhr","config_entry_id":"E1"},
              {"platform":"nida","entity_id":"sensor.nida_asr","unique_id":"E1_asr","config_entry_id":"E1"},
              {"platform":"nida","entity_id":"sensor.nida_maghrib","unique_id":"E1_maghrib","config_entry_id":"E1"},
              {"platform":"nida","entity_id":"sensor.nida_isha","unique_id":"E1_isha","config_entry_id":"E1"},
              {"platform":"nida","entity_id":"sensor.nida_hijri_date","unique_id":"E1_hijri_date","config_entry_id":"E1"},
              {"platform":"nida","entity_id":"switch.nida_fajr_enabled","unique_id":"E1_fajr_enabled","config_entry_id":"E1"},
              {"platform":"other","entity_id":"sensor.other_fajr","unique_id":"X_fajr","config_entry_id":"X"}
            ]
            """);

        var entities = NidaEntities.FromRegistry(registry, "nida");

        Assert.True(entities.IsComplete);
        Assert.Equal("sensor.ochtendgebed", entities.Prayers[Prayer.Fajr]);
        Assert.Equal("sensor.nida_hijri_date", entities.HijriDate);
        Assert.Equal("E1", entities.EntryId);
    }

    [Fact]
    public void Day_comes_from_the_sensor_states()
    {
        var entities = NidaEntities.Defaults("nida", "E1");
        var states = new Dictionary<string, string>
        {
            ["sensor.nida_fajr"] = "2026-11-28T05:19:00+00:00",
            ["sensor.nida_dhuhr"] = "2026-11-28T11:28:00+00:00",
            ["sensor.nida_asr"] = "2026-11-28T13:17:00+00:00",
            ["sensor.nida_maghrib"] = "2026-11-28T15:34:00+00:00",
            ["sensor.nida_isha"] = "2026-11-28T17:30:00+00:00",
            ["sensor.nida_hijri_date"] = "18-06-1448",
            ["sensor.nida_hijri_holiday"] = "None",
        };

        var day = entities.Day(states);

        Assert.True(day.IsComplete);
        Assert.Equal(new DateTimeOffset(2026, 11, 28, 14, 17, 0, TimeSpan.FromHours(1)), day.TimeOf(Prayer.Asr));
        Assert.Equal(new HijriDate(18, 6, 1448, null), day.Hijri);
    }

    [Fact]
    public void Entity_states_follow_added_changed_and_removed()
    {
        var states = new EntityStates();

        states.Apply(Json("""{"a":{"sensor.nida_asr":{"s":"2026-11-28T13:17:00+00:00","a":{}}}}"""));
        states.Apply(Json("""{"c":{"sensor.nida_asr":{"+":{"s":"2026-11-29T13:16:00+00:00","lc":1}}}}"""));
        Assert.Equal("2026-11-29T13:16:00+00:00", states.Current["sensor.nida_asr"]);

        states.Apply(Json("""{"r":["sensor.nida_asr"]}"""));
        Assert.Empty(states.Current);
    }

    [Fact]
    public void Options_use_nidas_defaults_for_missing_keys()
    {
        var options = NidaOptions.Parse(Json("{}"));

        Assert.Equal(PreAdhanSettings.NidaDefault, options.PreAdhan());
        Assert.Equal(3, options.Method);
        Assert.Null(options.Home);
        Assert.Equal(NidaAudioSettings.NidaDefault, options.Audio());
    }

    [Fact]
    public void Options_read_pre_adhan_sounds_and_place()
    {
        var options = NidaOptions.Parse(Json("""
            {"pre_adhan_minutes":"20","pre_adhan_two_enabled":true,"pre_adhan_minutes_2":5,"pre_adhan_enabled_fajr":false,
             "method":13,"latitude":52.18,"longitude":5.0,
             "sound_adhan":"adhan/a.mp3","sound_fajr_adhan":"../../etc/passwd","volume_adhan":150,"enabled_isha":false,
             "guest_mode_enabled":true,"guest_mode_until":"2026-11-28T20:00:00+01:00"}
            """));

        Assert.Equal(new PreAdhanSettings(20, true, 5, [Prayer.Fajr]), options.PreAdhan());
        Assert.Equal(13, options.Method);
        Assert.Equal(new Coordinate(52.18, 5.0), options.Home);
        var audio = options.Audio();
        Assert.Equal("adhan/a.mp3", audio.File(SoundCategory.Adhan));
        Assert.Equal(NidaAudioSettings.NidaDefault.File(SoundCategory.FajrAdhan), audio.File(SoundCategory.FajrAdhan));
        Assert.Equal(100, audio.Volume(SoundCategory.Adhan));
        Assert.Contains(Prayer.Isha, audio.AdhanDisabled);
        Assert.True(audio.GuestModeActive(new DateTimeOffset(2026, 11, 28, 19, 0, 0, TimeSpan.FromHours(1))));
    }

    [Theory]
    [InlineData("GET /callback?code=abc&state=xyz HTTP/1.1\r\nHost: 127.0.0.1", typeof(CallbackRequest.Code))]
    [InlineData("GET /callback?error=access_denied&state=xyz HTTP/1.1\r\n", typeof(CallbackRequest.Denied))]
    [InlineData("GET /favicon.ico HTTP/1.1\r\n", typeof(CallbackRequest.Other))]
    [InlineData("POST /callback?code=abc&state=xyz HTTP/1.1\r\n", typeof(CallbackRequest.Other))]
    public void Callback_requests_are_recognised(string raw, Type expected)
    {
        Assert.IsType(expected, CallbackRequest.Parse(raw));
    }

    [Fact]
    public void Callback_reads_code_and_state()
    {
        Assert.Equal(new CallbackRequest.Code("a b", "s%"), CallbackRequest.Parse("GET /callback?code=a%20b&state=s%25 HTTP/1.1\r\n"));
    }

    [Fact]
    public void Pkce_challenge_matches_the_rfc_example()
    {
        // RFC 7636, appendix B.
        Assert.Equal("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM", Pkce.Challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"));
        Assert.Equal(43, Pkce.RandomToken().Length);
    }
}
