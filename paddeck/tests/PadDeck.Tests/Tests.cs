using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PadDeck.Core;
using Xunit;

namespace PadDeck.Tests;

sealed class FakeClock : TimeProvider
{
    public DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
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
    public void Bad_config_is_rejected(string json) =>
        Assert.Throws<JsonException>(() => ConfigStore.Parse(json));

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
        _server = await PadServer.StartAsync(config, _devices, _pairing, _sys, port: 0);
        _http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{_server.Port}") };
    }

    public async Task DisposeAsync()
    {
        _http.Dispose();
        await _server.DisposeAsync();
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
}
