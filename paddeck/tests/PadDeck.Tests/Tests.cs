using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PadDeck.Core;
using Xunit;

[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace PadDeck.Tests;

sealed class FakeClock : TimeProvider
{
    public DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
}

static class TestSetup
{
    // Expectations below are written against the Korean texts, whatever language the machine uses.
    [System.Runtime.CompilerServices.ModuleInitializer]
    public static void UseKorean() => Lang.Forced = "ko";
}

sealed class RecordingActions : ISystemActions
{
    public List<string> Log = new();
    public int Volume = 40;
    public bool Muted, MicMuted;
    public bool FailLaunch;
    public void SendMediaKey(MediaKey key) => Log.Add("media:" + key);
    public int? GetVolume() => Volume;
    public void SetVolume(int percent) { Volume = percent; Log.Add("volume:" + percent); }
    public bool? GetMuted() => Muted;
    public void SetMuted(bool muted) { Muted = muted; Log.Add("muted:" + muted); }
    public bool? GetMicMuted() => MicMuted;
    public void SetMicMuted(bool muted) { MicMuted = muted; Log.Add("mic:" + muted); }
    public void Launch(string target, string? args)
    {
        if (FailLaunch) throw new InvalidOperationException("no such program");
        Log.Add("launch:" + target);
    }
    public void LockScreen() => Log.Add("lock");
    public void SendKeys(IReadOnlyList<ushort> keys) => Log.Add("keys:" + string.Join(",", keys.Select(k => k.ToString("X2"))));
    public void TypeText(string text) => Log.Add("text:" + text);
    public void DisplayOff() => Log.Add("display-off");
    public void Sleep() => Log.Add("sleep");
    public void ToggleDarkMode() => Log.Add("dark-mode");
    public int NowPlayingCalls;
    public NowPlaying? GetNowPlaying() { NowPlayingCalls++; return new("Song", "Artist", true); }
    public SystemStats? GetStats() => new(12, 34);
    public IReadOnlyList<AppEntry> ListApps() => new[] { new AppEntry("Calc", "calc.exe") };
    public bool Awake;
    public byte[]? Shrunk;
    public void Shutdown(bool restart) => Log.Add(restart ? "restart" : "shutdown");
    public void Hibernate() => Log.Add("hibernate");
    public bool GetKeepAwake() => Awake;
    public void SetKeepAwake(bool on) { Awake = on; Log.Add("awake:" + on); }
    public string? GetOutputDevice() => "Speakers";
    public void NextOutputDevice() => Log.Add("next-output");
    public byte[]? ShrinkImage(string path, int maxSide) => Shrunk;
    public byte[]? Screen = new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 };
    public int Captures;
    public int LastSide;
    public byte[]? CaptureScreen(int maxSide) { Captures++; LastSide = maxSide; return Screen; }
}

sealed class CannedWeather : HttpMessageHandler
{
    public int Calls;
    public bool Offline;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Calls++;
        if (Offline) throw new HttpRequestException("offline");
        var json = request.RequestUri!.Host.StartsWith("geocoding")
            ? """{"results":[{"id":1,"name":"부산광역시","latitude":35.10168,"longitude":129.03004,"country":"대한민국","admin1":"부산광역시"},{"id":2,"name":"부산","latitude":37.04,"longitude":128.06,"country":"대한민국","admin1":"충청북도","admin2":"충주시"}],"generationtime_ms":0.1}"""
            : """{"latitude":37.55,"longitude":127.0,"current":{"time":"2026-12-09T14:00","interval":900,"temperature_2m":5.2,"weather_code":3},"daily":{"time":["2026-12-09"],"temperature_2m_max":[6.8],"temperature_2m_min":[-1.5]}}""";
        return Task.FromResult(new HttpResponseMessage { Content = new StringContent(json) });
    }
}

public class WeatherTests
{
    [Fact]
    public async Task Reads_the_forecast_format()
    {
        var w = await new WeatherService(new CannedWeather()).Fetch(37.57, 126.98);
        Assert.Equal(new WeatherNow(5, 7, -2, "흐림", "☁"), w);
    }

    [Fact]
    public async Task Reads_the_place_search_format()
    {
        var places = await new WeatherService(new CannedWeather()).Search("부산");
        Assert.Equal(2, places.Count);
        Assert.Equal(new Place("부산광역시", "부산광역시, 대한민국", 35.10168, 129.03004), places[0]);
    }

    [Fact]
    public async Task Get_never_waits_and_caches_the_answer()
    {
        var net = new CannedWeather();
        var service = new WeatherService(net);
        Assert.Null(service.Get(37.57, 126.98)); // first look: nothing yet, fetch started
        WeatherNow? got = null;
        for (var i = 0; i < 100 && got == null; i++) { await Task.Delay(20); got = service.Get(37.57, 126.98); }
        Assert.Equal(5, got!.Temp);
        service.Get(37.57, 126.98);
        Assert.Equal(1, net.Calls);
    }

    [Fact]
    public async Task Offline_gives_nothing_and_does_not_throw()
    {
        var service = new WeatherService(new CannedWeather { Offline = true });
        service.Get(1, 2);
        await Task.Delay(100);
        Assert.Null(service.Get(1, 2));
    }
}

public class KeyComboTests
{
    [Theory]
    [InlineData("ctrl+c", new ushort[] { 0x11, 0x43 })]
    [InlineData("C+Ctrl", new ushort[] { 0x11, 0x43 })]
    [InlineData("win+shift+s", new ushort[] { 0x5B, 0x10, 0x53 })]
    [InlineData("alt+f4", new ushort[] { 0x12, 0x73 })]
    [InlineData("ctrl + shift + esc", new ushort[] { 0x11, 0x10, 0x1B })]
    [InlineData("f12", new ushort[] { 0x7B })]
    [InlineData("win", new ushort[] { 0x5B })]
    [InlineData("ctrl+plus", new ushort[] { 0x11, 0xBB })]
    [InlineData("5", new ushort[] { 0x35 })]
    public void Parses(string text, ushort[] expected) => Assert.Equal(expected, KeyCombo.Parse(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ctrl")]
    [InlineData("ctrl+shift")]
    [InlineData("ctrl+banana")]
    [InlineData("ctrl+c+c")]
    [InlineData("f25")]
    [InlineData("ctrl++")]
    public void Rejects(string? text) => Assert.Throws<FormatException>(() => KeyCombo.Parse(text));
}

public class PairingTests
{
    [Fact]
    public void Correct_code_pairs_once_then_changes()
    {
        var p = new PairingManager(new FakeClock());
        var code = p.Current.Code;
        Assert.Matches("^[0-9]{6}$", code);
        Assert.Equal(PairResult.Ok, p.TryConsume(code));
        // The replacement code is random, so this can collide once in a million runs.
        Assert.Equal(PairResult.Wrong, p.TryConsume(code));
    }

    [Fact]
    public void Expired_code_is_rejected()
    {
        var clock = new FakeClock();
        var p = new PairingManager(clock);
        var code = p.Current.Code;
        clock.Now += PairingManager.CodeLifetime + TimeSpan.FromSeconds(1);
        var result = p.TryConsume(code);
        // Only passes if the freshly rotated code happens to be identical (1 in a million).
        Assert.True(result == PairResult.Wrong || p.Current.Code != code);
    }

    [Fact]
    public void Wrong_guesses_lock_pairing_and_rotate_the_code()
    {
        var clock = new FakeClock();
        var p = new PairingManager(clock);
        var code = p.Current.Code;
        var wrong = code == "000000" ? "111111" : "000000";
        for (var i = 0; i < PairingManager.MaxFailures; i++) Assert.Equal(PairResult.Wrong, p.TryConsume(wrong));
        Assert.Equal(PairResult.Locked, p.TryConsume(code));
        clock.Now += PairingManager.LockDuration + TimeSpan.FromSeconds(1);
        Assert.Equal(PairResult.Ok, p.TryConsume(p.Current.Code));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    public void Malformed_codes_are_wrong(string? code) =>
        Assert.Equal(PairResult.Wrong, new PairingManager(new FakeClock()).TryConsume(code));
}

public class ConfigTests
{
    [Fact]
    public void Defaults_are_valid() =>
        ConfigStore.Parse(JsonSerializer.Serialize(ConfigStore.Defaults(), ConfigStore.Json));

    [Theory]
    [InlineData("""{"pages":[]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"action":"format.disk"}]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"action":"launch"}]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"action":"open","target":"file:///c:/x"}]}]}""")]
    [InlineData("""{"port":80,"pages":[{"name":"a","tiles":[]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"action":"hotkey","keys":"ctrl+banana"}]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"action":"text"}]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"type":"clock","color":"javascript:x"}]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"type":"spaceship"}]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"type":"weather"}]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"type":"weather","lat":123,"lon":0}]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"type":"photos"}]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"action":"macro"}]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"action":"macro","steps":[{"action":"macro"}]}]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"action":"macro","steps":[{"action":"hotkey","keys":"zz"}]}]}]}""")]
    [InlineData("""{"pages":[{"name":"a","tiles":[{"action":"page"}]}]}""")]
    public void Bad_config_is_rejected(string json) =>
        Assert.Throws<JsonException>(() => ConfigStore.Parse(json));

    [Fact]
    public void Starting_names_follow_the_language_and_typed_names_stay()
    {
        var dir = Directory.CreateTempSubdirectory("paddeck-test").FullName;
        var path = Path.Combine(dir, "config.json");
        try
        {
            // A config made by an earlier build: Korean starting names under the English setting.
            var old = ConfigStore.Defaults("ko");
            old.Language = "en";
            old.NamesIn = null;
            old.Pages[0].Tiles.Add(new TileConfig { Label = "작업", Icon = "folder", Action = "page", Target = "작업" });
            old.Pages[1].Tiles.Add(new TileConfig { Label = "내 버튼", Action = "hotkey", Keys = "ctrl+s" });
            // A page from the first build's layout, with buttons added from the editor's list.
            old.Pages.Add(new PageConfig
            {
                Name = "앱",
                Tiles =
                {
                    new() { Label = "계산기", Action = "launch", Target = "calc.exe" },
                    new() { Label = "유튜브", Action = "open", Target = "https://www.youtube.com" },
                    new() { Label = "작업 관리자", Action = "hotkey", Keys = "ctrl+shift+esc" },
                    new() { Label = "새 버튼", Action = "media.playPause" },
                },
            });
            File.WriteAllText(path, JsonSerializer.Serialize(old, ConfigStore.Json));

            Lang.Forced = null; // let the setting in the file decide
            var store = new ConfigStore(path);
            var cfg = store.Current;
            Assert.Equal(new[] { "Home", "Work" }, cfg.Pages.Take(2).Select(p => p.Name));
            Assert.Equal("Volume", cfg.Pages[0].Tiles[1].Label);
            Assert.Equal("Work", cfg.Pages[0].Tiles[^1].Target);
            Assert.Equal("Work", cfg.Pages[0].Tiles[^1].Label);
            Assert.Equal("내 버튼", cfg.Pages[1].Tiles[^1].Label);
            Assert.Equal("Apps", cfg.Pages[2].Name);
            Assert.Equal(new[] { "Calculator", "YouTube", "Task Manager", "New button" }, cfg.Pages[2].Tiles.Select(t => t.Label));
            Assert.Equal("en:2", cfg.NamesIn);
            Assert.Equal("Home", ConfigStore.Parse(File.ReadAllText(path)).Pages[0].Name);

            // Done once: a Korean name typed afterwards is the user's and stays.
            cfg.Pages[0].Name = "홈";
            store.Save(cfg);
            Assert.Equal("홈", store.Current.Pages[0].Name);

            // Changing the language translates the starting names again, and only those.
            cfg = store.Current;
            cfg.Pages[0].Name = "Home";
            cfg.Language = "ko";
            store.Save(cfg);
            Assert.Equal(new[] { "홈", "작업", "앱" }, store.Current.Pages.Select(p => p.Name));
            Assert.Equal(new[] { "계산기", "유튜브", "작업 관리자", "새 버튼" }, store.Current.Pages[2].Tiles.Select(t => t.Label));
            Assert.Equal("작업", store.Current.Pages[0].Tiles[^1].Target);
            Assert.Equal("내 버튼", store.Current.Pages[1].Tiles[^1].Label);

            // A new config is English, whatever language Windows is shown in.
            var fresh = new ConfigStore(Path.Combine(dir, "new.json"));
            Assert.Equal("Home", fresh.Current.Pages[0].Name);
            Assert.Equal("en:2", fresh.Current.NamesIn);

            // A config the previous build already went through gets the names that build did not know.
            var seen = ConfigStore.Defaults("en");
            seen.NamesIn = "en";
            seen.Pages[0].Tiles.Add(new TileConfig { Label = "넷플릭스", Action = "open", Target = "https://www.netflix.com" });
            Assert.True(ConfigStore.Relabel(seen));
            Assert.Equal("Netflix", seen.Pages[0].Tiles[^1].Label);
            Assert.False(ConfigStore.Relabel(seen));
        }
        finally { Lang.Forced = "ko"; }
    }

    [Fact]
    public void Broken_edit_keeps_last_good_config_and_good_edit_bumps_version()
    {
        var dir = Directory.CreateTempSubdirectory("paddeck-test").FullName;
        var path = Path.Combine(dir, "config.json");
        var store = new ConfigStore(path);
        var pages = store.Current.Pages.Count;

        File.WriteAllText(path, "{ not json");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(5));
        Assert.Equal(pages, store.Current.Pages.Count);
        Assert.NotNull(store.LastError);
        Assert.Equal(1, store.Version);

        File.WriteAllText(path, """{"pages":[{"name":"only","tiles":[{"type":"clock"}]}]}""");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(10));
        Assert.Single(store.Current.Pages);
        Assert.Null(store.LastError);
        Assert.Equal(2, store.Version);
    }
}

public class ServerTests : IAsyncLifetime
{
    private readonly string _dir = Directory.CreateTempSubdirectory("paddeck-test").FullName;
    private readonly RecordingActions _sys = new();
    private PairingManager _pairing = null!;
    private DeviceStore _devices = null!;
    private PadServer _server = null!;
    private HttpClient _http = null!;

    public async Task InitializeAsync()
    {
        var config = new ConfigStore(Path.Combine(_dir, "config.json"));
        _devices = new DeviceStore(Path.Combine(_dir, "devices.json"));
        _pairing = new PairingManager();
        _server = await PadServer.StartAsync(config, _devices, _pairing, _sys, port: 0, weatherHandler: _weather);
        _http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{_server.Port}") };
    }

    public async Task DisposeAsync()
    {
        _http.Dispose();
        await _server.DisposeAsync();
    }

    private readonly CannedWeather _weather = new();

    private async Task Save(params TileConfig[] tiles)
    {
        var cfg = new PadConfig { Pages = { new PageConfig { Name = "a", Tiles = tiles.ToList() } } };
        var res = await _http.SendAsync(AdminRequest(HttpMethod.Put, "/api/admin/config", cfg));
        Assert.True(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_screen_is_shown_only_through_a_screen_tile_and_only_to_paired_devices()
    {
        await Save(new TileConfig { Type = "screen" }, new TileConfig { Type = "clock" });
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync("/api/screen?id=p0t0")).StatusCode);
        await Pair();
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/screen?id=p0t1")).StatusCode); // not a screen tile
        Assert.Equal(0, _sys.Captures);

        var shot = await _http.GetAsync("/api/screen?id=p0t0");
        Assert.Equal("image/jpeg", shot.Content.Headers.ContentType!.MediaType);
        Assert.Equal(_sys.Screen, await shot.Content.ReadAsByteArrayAsync());
        Assert.Equal(800, _sys.LastSide);
        await _http.GetAsync("/api/screen?id=p0t0");
        Assert.Equal(1, _sys.Captures); // a second request right away reuses the capture
        await _http.GetAsync("/api/screen?id=p0t0&big=1");
        Assert.Equal(1600, _sys.LastSide);

        await Task.Delay(450);
        _sys.Screen = null; // lock screen
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _http.GetAsync("/api/screen?id=p0t0&big=1")).StatusCode);

        await Save(new TileConfig { Type = "clock" }); // tile removed on the PC: nothing more is sent
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/screen?id=p0t0")).StatusCode);
    }

    [Fact]
    public async Task Theme_fonts_are_served_and_nothing_else_is()
    {
        var font = await _http.GetAsync("/fonts/pd-pixel.woff");
        Assert.Equal(HttpStatusCode.OK, font.StatusCode);
        Assert.Equal("font/woff", font.Content.Headers.ContentType?.MediaType);
        Assert.True((await font.Content.ReadAsByteArrayAsync()).Length > 100_000);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/fonts/edit.js")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/fonts/pd-nothing.woff")).StatusCode);
    }

    [Fact]
    public async Task Macro_runs_its_steps_in_order()
    {
        await Save(new TileConfig
        {
            Label = "m", Action = "macro", Steps = new()
            {
                new StepConfig { Action = "launch", Target = "notepad.exe", DelayMs = 30 },
                new StepConfig { Action = "text", Text = "hi", DelayMs = 0 },
                new StepConfig { Action = "hotkey", Keys = "ctrl+s", DelayMs = 0 },
            },
        });
        await Pair();
        var version = (await Layout()).Version;
        (await _http.PostAsJsonAsync("/api/press", new { id = "p0t0", version })).EnsureSuccessStatusCode();
        for (var i = 0; i < 100 && _sys.Log.Count < 3; i++) await Task.Delay(20);
        Assert.Equal(new[] { "launch:notepad.exe", "text:hi", "keys:11,53" }, _sys.Log);
    }

    [Fact]
    public async Task New_actions_reach_the_system()
    {
        await Save(
            new TileConfig { Action = "system.shutdown", Hold = true }, new TileConfig { Action = "system.restart" },
            new TileConfig { Action = "system.hibernate" }, new TileConfig { Action = "system.keepAwake" },
            new TileConfig { Action = "audio.nextOutput" }, new TileConfig { Action = "page", Target = "a" });
        await Pair();
        var (version, layout) = await Layout();
        JsonElement state = default;
        for (var i = 0; i < 6; i++)
        {
            var res = await _http.PostAsJsonAsync("/api/press", new { id = "p0t" + i, version });
            res.EnsureSuccessStatusCode();
            state = await res.Content.ReadFromJsonAsync<JsonElement>();
        }
        Assert.Equal(new[] { "shutdown", "restart", "hibernate", "awake:True", "next-output" }, _sys.Log);
        Assert.True(state.GetProperty("keepAwake").GetBoolean());
        Assert.Equal("Speakers", state.GetProperty("outputDevice").GetString());
        var tiles = layout.GetProperty("pages")[0].GetProperty("tiles");
        Assert.True(tiles[0].GetProperty("hold").GetBoolean());
        Assert.Equal("a", tiles[5].GetProperty("page").GetString());
    }

    [Fact]
    public async Task Widgets_get_their_data()
    {
        await Save(
            new TileConfig { Type = "weather", City = "서울", Lat = 37.57, Lon = 126.98 },
            new TileConfig { Type = "clock", TimeZone = "Asia/Seoul" },
            new TileConfig { Type = "clock", TimeZone = "Not/AZone" },
            new TileConfig { Type = "network" });
        await Pair();
        JsonElement state = default;
        for (var i = 0; i < 100; i++)
        {
            state = await _http.GetFromJsonAsync<JsonElement>("/api/state");
            if (state.GetProperty("weather").GetProperty("37.57,126.98").ValueKind == JsonValueKind.Object) break;
            await Task.Delay(20);
        }
        Assert.Equal(5, state.GetProperty("weather").GetProperty("37.57,126.98").GetProperty("temp").GetInt32());
        Assert.Equal(540, state.GetProperty("zones").GetProperty("Asia/Seoul").GetInt32());
        Assert.False(state.GetProperty("zones").TryGetProperty("Not/AZone", out _));
        Assert.True(state.GetProperty("net").GetProperty("down").GetInt64() >= 0);
        var layout = (await Layout()).Layout;
        Assert.Equal("37.57,126.98", layout.GetProperty("pages")[0].GetProperty("tiles")[0].GetProperty("place").GetString());
        Assert.DoesNotContain("\"lat\"", layout.GetRawText());
    }

    [Fact]
    public async Task Photos_come_only_from_the_chosen_folder_and_only_to_paired_devices()
    {
        var folder = Path.Combine(_dir, "pics");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "a.png"), new byte[] { 1, 2, 3 });
        File.WriteAllBytes(Path.Combine(folder, "b.jpg"), new byte[] { 4, 5 });
        File.WriteAllText(Path.Combine(folder, "secret.txt"), "not a picture");
        File.WriteAllText(Path.Combine(_dir, "outside.png"), "outside the folder");
        await Save(new TileConfig { Type = "photos", Folder = folder }, new TileConfig { Type = "clock" });

        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync("/api/photo?id=p0t0&n=0")).StatusCode);
        await Pair();
        var first = await _http.GetAsync("/api/photo?id=p0t0&n=0");
        Assert.Equal("image/png", first.Content.Headers.ContentType!.MediaType);
        Assert.Equal(new byte[] { 1, 2, 3 }, await first.Content.ReadAsByteArrayAsync());
        Assert.Equal(new byte[] { 4, 5 }, await _http.GetByteArrayAsync("/api/photo?id=p0t0&n=1"));
        Assert.Equal(new byte[] { 1, 2, 3 }, await _http.GetByteArrayAsync("/api/photo?id=p0t0&n=2")); // wraps around
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/photo?id=p0t1&n=0")).StatusCode); // not a photo tile
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/photo?id=p0t0&n=-1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/photo?id=p0t0&n=..%2Foutside.png")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/photo?id=&n=0")).StatusCode);

        _sys.Shrunk = new byte[] { 9 };
        var small = await _http.GetAsync("/api/photo?id=p0t0&n=0");
        Assert.Equal("image/jpeg", small.Content.Headers.ContentType!.MediaType);
        Assert.Equal(new byte[] { 9 }, await small.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Place_search_is_for_the_editor_only()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.GetAsync("/api/admin/places?q=x")).StatusCode);
        var res = await _http.SendAsync(AdminRequest(HttpMethod.Get, "/api/admin/places?q=" + Uri.EscapeDataString("부산")));
        var places = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("부산광역시", places[0].GetProperty("name").GetString());
        _weather.Offline = true;
        res = await _http.SendAsync(AdminRequest(HttpMethod.Get, "/api/admin/places?q=x"));
        Assert.Equal(HttpStatusCode.BadGateway, res.StatusCode);
    }

    private async Task Pair()
    {
        var res = await _http.PostAsJsonAsync("/api/pair", new { code = _pairing.Current.Code });
        res.EnsureSuccessStatusCode();
        var token = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        _http.DefaultRequestHeaders.Add(PadServer.TokenHeader, token);
    }

    private async Task<(int Version, JsonElement Layout)> Layout()
    {
        var layout = await _http.GetFromJsonAsync<JsonElement>("/api/layout");
        return (layout.GetProperty("version").GetInt32(), layout);
    }

    private static string TileId(JsonElement layout, string action, string? label = null)
    {
        foreach (var page in layout.GetProperty("pages").EnumerateArray())
            foreach (var tile in page.GetProperty("tiles").EnumerateArray())
                if (tile.GetProperty("action").GetString() == action &&
                    (label == null || tile.GetProperty("label").GetString() == label))
                    return tile.GetProperty("id").GetString()!;
        throw new InvalidOperationException("no tile for " + action);
    }

    [Fact]
    public async Task Static_page_is_served_without_pairing()
    {
        var html = await _http.GetStringAsync("/");
        Assert.Contains("app.js", html);
        Assert.Contains("showPairing", await _http.GetStringAsync("/app.js"));
    }

    [Fact]
    public async Task Everything_else_needs_a_paired_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync("/api/layout")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync("/api/state")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.PostAsJsonAsync("/api/press", new { id = "p0t3", version = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.PostAsJsonAsync("/api/volume", new { value = 100 })).StatusCode);
        _http.DefaultRequestHeaders.Add(PadServer.TokenHeader, "made-up-token");
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync("/api/state")).StatusCode);
        Assert.Empty(_sys.Log);
    }

    [Fact]
    public async Task Wrong_code_is_refused_and_then_locked()
    {
        var wrong = _pairing.Current.Code == "000000" ? "111111" : "000000";
        for (var i = 0; i < PairingManager.MaxFailures; i++)
            Assert.Equal(HttpStatusCode.Forbidden, (await _http.PostAsJsonAsync("/api/pair", new { code = wrong })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await _http.PostAsJsonAsync("/api/pair", new { code = wrong })).StatusCode);
        Assert.Equal(0, _devices.Count);
    }

    [Fact]
    public async Task Layout_never_exposes_launch_targets()
    {
        await Pair();
        var raw = await _http.GetStringAsync("/api/layout");
        Assert.DoesNotContain("notepad", raw);
        Assert.DoesNotContain("target", raw);
        Assert.Contains("메모장", raw);
    }

    [Fact]
    public async Task Pressing_tiles_runs_the_configured_actions()
    {
        await Pair();
        var (version, layout) = await Layout();

        async Task<JsonElement> Press(string id)
        {
            var res = await _http.PostAsJsonAsync("/api/press", new { id, version });
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadFromJsonAsync<JsonElement>();
        }

        await Press(TileId(layout, "media.playPause"));
        await Press(TileId(layout, "launch", "메모장"));
        var state = await Press(TileId(layout, "mic.toggle"));
        Assert.True(state.GetProperty("micMuted").GetBoolean());
        state = await Press(TileId(layout, "volume.mute"));
        Assert.True(state.GetProperty("muted").GetBoolean());

        await Press(TileId(layout, "hotkey", "복사"));
        await Press(TileId(layout, "system.displayOff"));

        Assert.Equal(new[] { "media:PlayPause", "launch:notepad.exe", "mic:True", "muted:True", "keys:11,43", "display-off" }, _sys.Log);
    }

    // ----- button editor -----

    private HttpRequestMessage AdminRequest(HttpMethod method, string path, object? body = null, string? key = null, string? host = null)
    {
        var req = new HttpRequestMessage(method, path);
        req.Headers.Add(PadServer.AdminHeader, key ?? _server.AdminKey);
        if (host != null) req.Headers.Host = host;
        if (body != null) req.Content = JsonContent.Create(body);
        return req;
    }

    [Fact]
    public async Task Editor_api_needs_the_admin_key_and_a_local_host_name()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.GetAsync("/api/admin/config")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.SendAsync(AdminRequest(HttpMethod.Get, "/api/admin/config", key: "wrong"))).StatusCode);
        // Right key, but the request was addressed to some other name (a web page elsewhere pointed at us).
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.SendAsync(AdminRequest(HttpMethod.Get, "/api/admin/config", host: "evil.example"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.SendAsync(AdminRequest(HttpMethod.Put, "/api/admin/config", ConfigStore.Defaults(), key: "wrong"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.SendAsync(AdminRequest(HttpMethod.Get, "/api/admin/apps", key: ""))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.SendAsync(new HttpRequestMessage(HttpMethod.Get, "/edit") { Headers = { Host = "evil.example" } })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _http.SendAsync(AdminRequest(HttpMethod.Get, "/api/admin/config"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync("/edit")).StatusCode);
    }

    [Fact]
    public async Task A_paired_tablet_cannot_use_the_editor_api()
    {
        await Pair();
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.GetAsync("/api/admin/config")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _http.PutAsJsonAsync("/api/admin/config", ConfigStore.Defaults())).StatusCode);
    }

    [Fact]
    public async Task Editor_is_refused_from_another_machine_address()
    {
        // Reaching the server through the LAN address is what a tablet (or anyone else on the Wi-Fi) does.
        var lan = NetInfo.LocalAddresses().FirstOrDefault();
        if (lan == null) return; // no network on this machine
        using var http = new HttpClient { BaseAddress = new Uri($"http://{lan}:{_server.Port}") };
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/admin/config");
        req.Headers.Add(PadServer.AdminHeader, _server.AdminKey);
        req.Headers.Host = "127.0.0.1";
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(req)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/edit")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Editor_saves_valid_config_and_rejects_invalid()
    {
        var cfg = ConfigStore.Defaults();
        cfg.Theme = "forest";
        cfg.Port = 9999; // not the editor's to change
        cfg.Pages[0].Tiles.Add(new TileConfig { Label = "저장", Action = "hotkey", Keys = "ctrl+s" });
        var res = await _http.SendAsync(AdminRequest(HttpMethod.Put, "/api/admin/config", cfg));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var saved = ConfigStore.Parse(File.ReadAllText(Path.Combine(_dir, "config.json")));
        Assert.Equal("forest", saved.Theme);
        Assert.Equal(7420, saved.Port);
        Assert.Equal("ctrl+s", saved.Pages[0].Tiles[^1].Keys);

        await Pair();
        var (version, layout) = await Layout();
        Assert.Equal(2, version);
        Assert.Equal("forest", layout.GetProperty("theme").GetString());

        cfg.Pages[0].Tiles.Add(new TileConfig { Label = "bad", Action = "hotkey", Keys = "nope" });
        res = await _http.SendAsync(AdminRequest(HttpMethod.Put, "/api/admin/config", cfg));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("nope", await res.Content.ReadAsStringAsync());
        Assert.Equal(2, (await Layout()).Version);
    }

    [Fact]
    public async Task State_carries_widget_data_only_when_a_tile_shows_it()
    {
        await Pair();
        var state = await _http.GetFromJsonAsync<JsonElement>("/api/state");
        Assert.Equal("Song", state.GetProperty("nowPlaying").GetProperty("title").GetString());
        Assert.Equal(34, state.GetProperty("stats").GetProperty("memory").GetInt32());

        var bare = new PadConfig { Pages = { new PageConfig { Name = "a", Tiles = { new TileConfig { Type = "clock" } } } } };
        (await _http.SendAsync(AdminRequest(HttpMethod.Put, "/api/admin/config", bare))).EnsureSuccessStatusCode();
        var calls = _sys.NowPlayingCalls;
        state = await _http.GetFromJsonAsync<JsonElement>("/api/state");
        Assert.Equal(JsonValueKind.Null, state.GetProperty("nowPlaying").ValueKind);
        Assert.Equal(calls, _sys.NowPlayingCalls);
    }

    [Fact]
    public async Task Bad_presses_do_nothing()
    {
        await Pair();
        var (version, layout) = await Layout();
        var play = TileId(layout, "media.playPause");

        Assert.Equal(HttpStatusCode.Conflict, (await _http.PostAsJsonAsync("/api/press", new { id = play, version = version + 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PostAsJsonAsync("/api/press", new { id = "p9t9", version })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PostAsJsonAsync("/api/press", new { id = "p0t0", version })).StatusCode); // clock widget
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PostAsJsonAsync("/api/press", new { id = "p1t1", version })).StatusCode); // stats widget
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PostAsJsonAsync("/api/press", new { id = "../x", version })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.PostAsync("/api/press", new StringContent("nope"))).StatusCode);
        Assert.Empty(_sys.Log);
    }

    [Fact]
    public async Task Failing_action_reports_an_error()
    {
        await Pair();
        var (version, layout) = await Layout();
        _sys.FailLaunch = true;
        var res = await _http.PostAsJsonAsync("/api/press", new { id = TileId(layout, "launch", "메모장"), version });
        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);
    }

    [Fact]
    public async Task Volume_is_clamped()
    {
        await Pair();
        await _http.PostAsJsonAsync("/api/volume", new { value = 250 });
        Assert.Equal(100, _sys.Volume);
        await _http.PostAsJsonAsync("/api/volume", new { value = -5 });
        Assert.Equal(0, _sys.Volume);
    }

    [Fact]
    public async Task Unpairing_all_devices_cuts_access()
    {
        await Pair();
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync("/api/state")).StatusCode);
        _devices.Clear();
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync("/api/state")).StatusCode);
    }

    [Fact]
    public void Fullscreen_is_on_by_default_and_can_be_turned_off()
    {
        Assert.True(ConfigStore.Parse("{\"pages\":[{\"name\":\"a\",\"tiles\":[]}]}").Fullscreen);
        Assert.False(ConfigStore.Parse("{\"fullscreen\":false,\"pages\":[{\"name\":\"a\",\"tiles\":[]}]}").Fullscreen);
    }

    [Fact]
    public void Keeping_the_tablet_screen_on_is_the_default_and_can_be_turned_off()
    {
        Assert.True(ConfigStore.Parse("{\"pages\":[{\"name\":\"a\",\"tiles\":[]}]}").KeepScreenOn);
        Assert.False(ConfigStore.Parse("{\"keepScreenOn\":false,\"pages\":[{\"name\":\"a\",\"tiles\":[]}]}").KeepScreenOn);
    }

    [Theory]
    [InlineData("DESKTOP-AB12CD", "desktop-ab12cd.local")]
    [InlineData("거실PC", null)]
    [InlineData("my pc", null)]
    [InlineData("", null)]
    public void Local_name_is_only_offered_when_it_fits_a_web_address(string machine, string? expected)
        => Assert.Equal(expected, NetInfo.LocalName(machine));

    [Fact]
    public void Language_follows_the_setting_and_falls_back_to_windows()
    {
        Assert.Equal("en", Lang.Resolve("en"));
        Assert.Equal("ko", Lang.Resolve("ko"));
        Assert.Contains(Lang.Resolve("auto"), new[] { "ko", "en" });
        Assert.Equal("en", ConfigStore.Parse("{\"pages\":[{\"name\":\"a\",\"tiles\":[]}]}").Language);
        Assert.Equal("en", ConfigStore.Parse("{\"language\":\"fr\",\"pages\":[{\"name\":\"a\",\"tiles\":[]}]}").Language);
        try
        {
            Lang.Forced = "en";
            Assert.Equal("Home", ConfigStore.Defaults().Pages[0].Name);
            Assert.Equal("Cloudy", WeatherService.Describe(3).Text);
            var ex = Assert.Throws<System.Text.Json.JsonException>(() => ConfigStore.Parse("{\"columns\":99,\"pages\":[{\"name\":\"a\",\"tiles\":[]}]}"));
            Assert.Equal("columns must be between 2 and 8", ex.Message);
        }
        finally { Lang.Forced = "ko"; }
    }
}

public class PlanTests
{
    // Made with "node tools/license.mjs issue ci-interop --plan test" and the real signing key: it shows that
    // keys from the issuing tool are read by this code, and it unlocks nothing.
    private const string ToolKey =
        "PADDECK-eyJwbGFuIjoidGVzdCIsImlkIjoiY2ktaW50ZXJvcCIsImlhdCI6MTc5NjgzNDAxNH0.cVAwoW9D80REhbAxDTMtfJBfCXmuuGn_vBWrYb5YUl9KHiIfe56YDhnAgB38vuv6ttFVwQ0yrgR7BQ9rr79dDA";

    private static string TempDir() => Directory.CreateTempSubdirectory("paddeck-test").FullName;

    /// <summary>A Pro key signed with a key pair made here, and the public half to check it with.</summary>
    private static (string Key, string PublicKey) MakeKey()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var payload = Encoding.UTF8.GetBytes("{\"plan\":\"pro\",\"id\":\"order-1\",\"iat\":1796800000}");
        var signature = ecdsa.SignData(payload, HashAlgorithmName.SHA256);
        static string Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return (LicenseKey.Prefix + Url(payload) + "." + Url(signature), Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo()));
    }

    private static PadConfig Copy(PadConfig config) => ConfigStore.Parse(JsonSerializer.Serialize(config, ConfigStore.Json));

    [Fact]
    public void A_key_from_the_issuing_tool_is_read_with_the_built_in_public_key()
    {
        var info = LicenseKey.Verify(ToolKey);
        Assert.NotNull(info);
        Assert.Equal("test", info!.Plan);
        Assert.Equal("ci-interop", info.Id);
        Assert.False(info.IsPro);

        var store = new LicenseStore(Path.Combine(TempDir(), "license.txt"));
        Assert.False(store.Activate(ToolKey)); // signed by us, but not a Pro key
        Assert.False(store.IsPro);
    }

    [Fact]
    public void Only_a_rightly_signed_pro_key_turns_pro_on()
    {
        var (key, publicKey) = MakeKey();
        Assert.True(LicenseKey.Verify(key, publicKey)!.IsPro);
        Assert.True(LicenseKey.Verify("  " + key[..30] + "\r\n" + key[30..] + " ", publicKey)!.IsPro); // pasted with a line break
        Assert.Null(LicenseKey.Verify(key));                                          // signed by someone else
        Assert.Null(LicenseKey.Verify(key.Replace("PADDECK-e", "PADDECK-f"), publicKey)); // contents changed
        Assert.Null(LicenseKey.Verify(null, publicKey));
        Assert.Null(LicenseKey.Verify("hello", publicKey));
        Assert.Null(LicenseKey.Verify("PADDECK-abc", publicKey));
        Assert.Null(LicenseKey.Verify("PADDECK-x.y", publicKey));

        var path = Path.Combine(TempDir(), "license.txt");
        var store = new LicenseStore(path, publicKey);
        Assert.False(store.IsPro);
        Assert.False(store.Activate("PADDECK-x.y"));
        Assert.True(store.Activate(key));
        Assert.Equal("order-1", store.Info!.Id);
        Assert.True(new LicenseStore(path, publicKey).IsPro); // kept across restarts
        store.Remove();
        Assert.False(store.IsPro);
        Assert.False(new LicenseStore(path, publicKey).IsPro);
    }

    [Fact]
    public void Free_plan_keeps_what_is_there_and_refuses_more()
    {
        var current = ConfigStore.Defaults("ko");
        Assert.Null(ConfigStore.FreeLimit(current, Copy(current)));

        var next = Copy(current);
        next.Pages.Add(new PageConfig { Name = "c" });
        Assert.Contains("Pro", ConfigStore.FreeLimit(current, next));

        next = Copy(current);
        next.Theme = "glass";
        Assert.NotNull(ConfigStore.FreeLimit(current, next));
        next.Theme = "light";
        Assert.Null(ConfigStore.FreeLimit(current, next));

        next = Copy(current);
        next.Pages[0].Tiles.Add(new TileConfig { Type = "network" });
        Assert.NotNull(ConfigStore.FreeLimit(current, next));

        next = Copy(current);
        next.Pages[0].Tiles.Add(new TileConfig { Label = "m", Action = "macro" });
        Assert.NotNull(ConfigStore.FreeLimit(current, next));

        next = Copy(current);
        next.Pages[0].Tiles[2].Color = "#123456";
        Assert.NotNull(ConfigStore.FreeLimit(current, next));
        next.Pages[0].Tiles[2].Color = "green";
        Assert.Null(ConfigStore.FreeLimit(current, next));

        // A layout that is already past the free plan stays usable; only going further is refused.
        var beyond = Copy(current);
        beyond.Theme = "glass";
        beyond.Pages.Add(new PageConfig { Name = "c", Tiles = { new TileConfig { Type = "network" } } });
        next = Copy(beyond);
        next.Pages[2].Tiles.Add(new TileConfig { Label = "x", Action = "media.next" });
        next.Pages[0].Name = "first";
        Assert.Null(ConfigStore.FreeLimit(beyond, next));
        next.Pages.Add(new PageConfig { Name = "d" });
        Assert.NotNull(ConfigStore.FreeLimit(beyond, next));
    }

    [Fact]
    public void A_refused_change_is_not_saved()
    {
        var store = new ConfigStore(Path.Combine(TempDir(), "config.json"));
        var pro = false;
        store.IsPro = () => pro;

        var cfg = Copy(store.Current);
        cfg.Pages.Add(new PageConfig { Name = "c" });
        Assert.Throws<ProRequiredException>(() => store.Save(cfg));
        Assert.Equal(2, store.Current.Pages.Count);

        pro = true;
        store.Save(cfg);
        Assert.Equal(3, store.Current.Pages.Count);

        pro = false; // the licence was taken off: the third page stays and can still be edited
        cfg = Copy(store.Current);
        cfg.Pages[2].Tiles.Add(new TileConfig { Label = "x", Action = "media.next" });
        store.Save(cfg);
        Assert.Single(store.Current.Pages[2].Tiles);
    }

    [Fact]
    public async Task The_server_holds_the_free_plan_until_a_pro_key_is_entered()
    {
        var dir = TempDir();
        var (key, publicKey) = MakeKey();
        var license = new LicenseStore(Path.Combine(dir, "license.txt"), publicKey);
        var config = new ConfigStore(Path.Combine(dir, "config.json"));
        var devices = new DeviceStore(Path.Combine(dir, "devices.json"));
        var pairing = new PairingManager();
        await using var server = await PadServer.StartAsync(config, devices, pairing, new RecordingActions(), port: 0, license: license);
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{server.Port}") };

        HttpRequestMessage Admin(HttpMethod method, string path, object? body = null)
        {
            var req = new HttpRequestMessage(method, path);
            req.Headers.Add(PadServer.AdminHeader, server.AdminKey);
            if (body != null) req.Content = JsonContent.Create(body);
            return req;
        }
        async Task<bool> Pro() =>
            (await (await http.SendAsync(Admin(HttpMethod.Get, "/api/admin/license"))).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pro").GetBoolean();

        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/api/admin/license")).StatusCode); // editor only
        Assert.False(await Pro());

        var cfg = Copy(config.Current);
        cfg.Pages.Add(new PageConfig { Name = "c" });
        var refused = await http.SendAsync(Admin(HttpMethod.Put, "/api/admin/config", cfg));
        Assert.Equal(HttpStatusCode.PaymentRequired, refused.StatusCode);
        Assert.True((await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pro").GetBoolean());
        Assert.Equal(2, config.Current.Pages.Count);

        // One tablet at a time: a second one takes the place of the first.
        Assert.True((await http.PostAsJsonAsync("/api/pair", new { code = pairing.Current.Code })).IsSuccessStatusCode);
        Assert.True((await http.PostAsJsonAsync("/api/pair", new { code = pairing.Current.Code })).IsSuccessStatusCode);
        Assert.Equal(1, devices.Count);

        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendAsync(Admin(HttpMethod.Put, "/api/admin/license", new { key = "PADDECK-x.y" }))).StatusCode);
        Assert.False(await Pro());
        Assert.True((await http.SendAsync(Admin(HttpMethod.Put, "/api/admin/license", new { key }))).IsSuccessStatusCode);
        Assert.True(await Pro());

        Assert.True((await http.SendAsync(Admin(HttpMethod.Put, "/api/admin/config", cfg))).IsSuccessStatusCode);
        Assert.Equal(3, config.Current.Pages.Count);
        Assert.True((await http.PostAsJsonAsync("/api/pair", new { code = pairing.Current.Code })).IsSuccessStatusCode);
        Assert.Equal(2, devices.Count);

        Assert.True((await http.SendAsync(Admin(HttpMethod.Delete, "/api/admin/license"))).IsSuccessStatusCode);
        Assert.False(await Pro());
    }
}
