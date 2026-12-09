using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace PadDeck.Core;

/// <summary>The local web server the tablet talks to.</summary>
public sealed class PadServer : IAsyncDisposable
{
    public const string TokenHeader = "X-Pad-Token";

    public const string AdminHeader = "X-Pad-Admin";

    private readonly WebApplication _app;
    public int Port { get; }

    /// <summary>
    /// Secret for the button editor. It is only handed out on the PC itself (tray menu),
    /// and the server only honours it for requests coming from the PC itself.
    /// </summary>
    public string AdminKey { get; }

    public string EditorUrl => $"http://127.0.0.1:{Port}/edit#k={AdminKey}";

    private PadServer(WebApplication app, int port, string adminKey)
    {
        _app = app;
        Port = port;
        AdminKey = adminKey;
    }

    private sealed record PairRequest(string? Code);
    private sealed record PressRequest(string? Id, int Version);
    private sealed record VolumeRequest(int Value);
    private sealed record LicenseRequest(string? Key);

    /// <summary>
    /// Starts listening on <paramref name="port"/> (0 = any free port). If the port
    /// is taken, the next ones are tried up to <paramref name="attempts"/> times.
    /// </summary>
    public static async Task<PadServer> StartAsync(
        ConfigStore config, DeviceStore devices, PairingManager pairing, ISystemActions sys,
        int port, int attempts = 10, Action<string>? log = null, HttpMessageHandler? weatherHandler = null, LicenseStore? license = null)
    {
        // With a licence store the free plan's limits apply until a Pro key is entered; without one there are none.
        if (license != null) config.IsPro = () => license.IsPro;
        var weather = new WeatherService(weatherHandler);
        var adminKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        IOException? last = null;
        for (var i = 0; i < Math.Max(1, attempts); i++)
        {
            var tryPort = port == 0 ? 0 : port + i;
            var app = Build(config, devices, pairing, sys, tryPort, adminKey, log, weather, license);
            try
            {
                await app.StartAsync();
                var bound = app.Services.GetRequiredService<IServer>().Features
                    .Get<IServerAddressesFeature>()!.Addresses.First();
                return new PadServer(app, new Uri(bound.Replace("0.0.0.0", "127.0.0.1")).Port, adminKey);
            }
            catch (IOException ex)
            {
                last = ex;
                await app.DisposeAsync();
            }
        }
        throw last!;
    }

    private static WebApplication Build(
        ConfigStore config, DeviceStore devices, PairingManager pairing, ISystemActions sys,
        int port, string adminKey, Action<string>? log, WeatherService weather, LicenseStore? license)
    {
        var net = new NetMeter();
        var photos = new PhotoStore();
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o =>
        {
            o.Listen(IPAddress.Any, port);
            o.AddServerHeader = false;
            o.Limits.MaxRequestBodySize = 256 * 1024;
        });
        var app = builder.Build();

        // The editor can rewrite what every button does, so it is held to three things at once:
        // the request comes from this PC, it was addressed to this PC by name (which stops a
        // web page elsewhere from being pointed at us), and it carries the key from the tray menu.
        bool Local(HttpContext ctx)
        {
            var ip = ctx.Connection.RemoteIpAddress;
            if (ip == null) return false;
            if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
            return IPAddress.IsLoopback(ip) && ctx.Request.Host.Host is "127.0.0.1" or "localhost";
        }

        bool Admin(HttpContext ctx)
        {
            if (!Local(ctx)) return false;
            var given = Encoding.UTF8.GetBytes(ctx.Request.Headers[AdminHeader].ToString());
            return CryptographicOperations.FixedTimeEquals(given, Encoding.UTF8.GetBytes(adminKey));
        }

        bool Authed(HttpContext ctx) =>
            devices.IsValid(ctx.Request.Headers[TokenHeader].ToString()) || Admin(ctx);

        object State()
        {
            var cfg = config.Current;
            var tiles = cfg.Pages.SelectMany(p => p.Tiles).ToList();
            bool Any(string type) => tiles.Exists(t => t.Type == type);
            bool AnyAction(string action) => tiles.Exists(t => t.Type == "action" && t.Action == action);

            // Other cities' clocks: minutes ahead of UTC right now (daylight saving included).
            Dictionary<string, int>? zones = null;
            foreach (var id in tiles.Where(t => t.Type == "clock" && !string.IsNullOrEmpty(t.TimeZone)).Select(t => t.TimeZone!).Distinct())
            {
                if (!TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)) continue;
                (zones ??= new())[id] = (int)zone.GetUtcOffset(DateTimeOffset.UtcNow).TotalMinutes;
            }

            Dictionary<string, WeatherNow?>? forecasts = null;
            foreach (var t in tiles.Where(t => t.Type == "weather" && t.Lat != null && t.Lon != null))
                (forecasts ??= new())[WeatherService.Key(t.Lat!.Value, t.Lon!.Value)] = weather.Get(t.Lat.Value, t.Lon.Value);

            return new
            {
                volume = sys.GetVolume(),
                muted = sys.GetMuted(),
                micMuted = sys.GetMicMuted(),
                // The rest is only looked up when a tile shows it.
                nowPlaying = Any("nowPlaying") ? sys.GetNowPlaying() : null,
                stats = Any("stats") ? sys.GetStats() : null,
                net = Any("network") ? net.Read() : null,
                keepAwake = AnyAction("system.keepAwake") ? sys.GetKeepAwake() : (bool?)null,
                outputDevice = AnyAction("audio.nextOutput") ? sys.GetOutputDevice() : null,
                zones,
                weather = forecasts,
                layoutVersion = config.Version,
                // PC wall-clock time, so a tablet with a wrong clock still shows the right one.
                nowLocalMs = DateTimeOffset.Now.ToUnixTimeMilliseconds() + (long)DateTimeOffset.Now.Offset.TotalMilliseconds,
                nowUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            };
        }

        app.MapGet("/", () => Asset("index.html", "text/html; charset=utf-8"));
        app.MapGet("/app.css", () => Asset("app.css", "text/css; charset=utf-8"));
        app.MapGet("/app.js", () => Asset("app.js", "application/javascript; charset=utf-8"));
        app.MapGet("/themes.js", () => Asset("themes.js", "application/javascript; charset=utf-8"));
        // Loaded first by both pages, so every script knows the language before it builds anything.
        app.MapGet("/lang.js", () =>
        {
            _ = config.Current; // picks up a language changed by hand in the settings file
            return Results.Text($"window.PadLang = \"{Lang.Current}\";", "application/javascript; charset=utf-8");
        });
        app.MapGet("/i18n.js", () => Asset("i18n.js", "application/javascript; charset=utf-8"));
        // A silent, black half-minute of video. A tablet that is playing video keeps its screen on, and on a
        // plain http address that is the only way a page can ask for that. Not a secret, like the fonts.
        app.MapGet("/awake.mp4", () => Asset("awake.mp4", "video/mp4", cache: true));
        // Theme fonts. A browser cannot send the pairing token with a font request, and the files are public anyway.
        app.MapGet("/fonts/{name}", (string name) =>
            name.Length <= 24 && name.StartsWith("pd-") && name.EndsWith(".woff") && name.All(c => char.IsAsciiLetterLower(c) || c is '-' or '.')
                ? Asset(name, "font/woff", cache: true)
                : Results.NotFound());

        // ----- button editor: this PC only -----
        app.MapGet("/edit", (HttpContext ctx) => Local(ctx) ? Asset("edit.html", "text/html; charset=utf-8") : Results.StatusCode(403));
        app.MapGet("/edit.css", (HttpContext ctx) => Local(ctx) ? Asset("edit.css", "text/css; charset=utf-8") : Results.StatusCode(403));
        app.MapGet("/edit.js", (HttpContext ctx) => Local(ctx) ? Asset("edit.js", "application/javascript; charset=utf-8") : Results.StatusCode(403));

        app.MapGet("/api/admin/config", (HttpContext ctx) =>
        {
            if (!Admin(ctx)) return Results.StatusCode(403);
            var cfg = config.Current;
            return Results.Json(new { version = config.Version, error = config.LastError, config = cfg }, ConfigStore.Json);
        });

        app.MapPut("/api/admin/config", async (HttpContext ctx) =>
        {
            if (!Admin(ctx)) return Results.StatusCode(403);
            var incoming = await Read<PadConfig>(ctx);
            if (incoming == null) return Results.Json(new { error = Lang.L("설정을 읽을 수 없습니다", "The settings could not be read") }, statusCode: 400);
            try
            {
                config.Save(incoming);
            }
            catch (ProRequiredException ex)
            {
                // The editor puts back what is saved, so its screen does not keep a change that was refused.
                return Results.Json(new { error = ex.Message, pro = true }, statusCode: 402);
            }
            catch (JsonException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 400);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Results.Json(new { error = Lang.L("설정 파일을 저장하지 못했습니다: ", "The settings file could not be saved: ") + ex.Message }, statusCode: 500);
            }
            return Results.Json(new { version = config.Version });
        });

        // ----- PadDeck Pro: the key is checked on this PC and goes nowhere else -----
        object Plan() => new
        {
            pro = license == null || license.IsPro,
            id = license?.Info is { IsPro: true } info ? info.Id : null,
            freePages = ConfigStore.FreePages,
            freeThemes = ConfigStore.FreeThemes,
        };

        app.MapGet("/api/admin/license", (HttpContext ctx) => Admin(ctx) ? Results.Json(Plan()) : Results.StatusCode(403));

        app.MapPut("/api/admin/license", async (HttpContext ctx) =>
        {
            if (!Admin(ctx)) return Results.StatusCode(403);
            if (license == null) return Results.Json(Plan());
            var req = await Read<LicenseRequest>(ctx);
            try
            {
                if (req == null || !license.Activate(req.Key))
                    return Results.Json(new { error = Lang.L("PadDeck Pro 키가 아닙니다. 받은 키를 처음부터 끝까지 그대로 붙여 넣었는지 확인하세요.",
                        "That is not a PadDeck Pro key. Check that the whole key was pasted, from start to end.") }, statusCode: 400);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Results.Json(new { error = Lang.L("키를 저장하지 못했습니다: ", "The key could not be saved: ") + ex.Message }, statusCode: 500);
            }
            return Results.Json(Plan());
        });

        app.MapDelete("/api/admin/license", (HttpContext ctx) =>
        {
            if (!Admin(ctx)) return Results.StatusCode(403);
            try
            {
                license?.Remove();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 500);
            }
            return Results.Json(Plan());
        });

        app.MapGet("/api/admin/apps", (HttpContext ctx) =>
            Admin(ctx) ? Results.Json(sys.ListApps()) : Results.StatusCode(403));

        app.MapGet("/api/admin/places", async (HttpContext ctx) =>
        {
            if (!Admin(ctx)) return Results.StatusCode(403);
            var q = ctx.Request.Query["q"].ToString().Trim();
            if (q.Length is 0 or > 60) return Results.Json(Array.Empty<Place>());
            try
            {
                return Results.Json(await weather.Search(q));
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                return Results.Json(new { error = Lang.L("도시를 찾지 못했습니다. PC의 인터넷 연결을 확인하세요.", "No city found. Check the PC's internet connection.") }, statusCode: 502);
            }
        });

        // One picture of a slideshow tile. Named by position, never by path, so the
        // tablet can only ever get image files from the folder chosen on the PC.
        app.MapGet("/api/photo", (HttpContext ctx) =>
        {
            if (!Authed(ctx)) return Results.Unauthorized();
            var tile = FindTile(config.Current, ctx.Request.Query["id"].ToString());
            if (tile == null || tile.Type != "photos" || string.IsNullOrWhiteSpace(tile.Folder)) return Results.NotFound();
            var files = photos.Files(tile.Folder);
            if (files.Length == 0 || !int.TryParse(ctx.Request.Query["n"], out var n) || n < 0) return Results.NotFound();
            var path = files[n % files.Length];
            ctx.Response.Headers.CacheControl = "private, max-age=600";
            try
            {
                var small = sys.ShrinkImage(path, 1600);
                if (small != null) return Results.Bytes(small, "image/jpeg");
                var info = new FileInfo(path);
                if (!info.Exists || info.Length > PhotoStore.MaxBytes) return Results.NotFound();
                return Results.File(path, PhotoStore.ContentType(path) ?? "application/octet-stream");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Results.NotFound();
            }
        });

        // View only: a picture of the PC screen for a "screen" tile. Nothing is sent unless the PC
        // owner put such a tile on the pad, and the tablet has no way to click or type through it.
        object screenLock = new();
        (int Side, long At, byte[] Jpeg)? lastShot = null;
        app.MapGet("/api/screen", (HttpContext ctx) =>
        {
            if (!Authed(ctx)) return Results.Unauthorized();
            var tile = FindTile(config.Current, ctx.Request.Query["id"].ToString());
            if (tile == null || tile.Type != "screen") return Results.NotFound();
            var side = ctx.Request.Query["big"] == "1" ? 1600 : 800;
            ctx.Response.Headers.CacheControl = "no-store";
            lock (screenLock)
            {
                // Several tablets, or a tile and its enlarged view, share one capture.
                var now = Environment.TickCount64;
                if (lastShot is { } shot && shot.Side == side && now - shot.At < 400) return Results.Bytes(shot.Jpeg, "image/jpeg");
                var jpeg = sys.CaptureScreen(side);
                if (jpeg == null) return Results.StatusCode(503);
                lastShot = (side, now, jpeg);
                return Results.Bytes(jpeg, "image/jpeg");
            }
        });

        app.MapPost("/api/pair", async (HttpContext ctx) =>
        {
            var req = await Read<PairRequest>(ctx);
            if (req == null) return Results.BadRequest();
            switch (pairing.TryConsume(req.Code))
            {
                case PairResult.Ok:
                    var agent = ctx.Request.Headers.UserAgent.ToString();
                    // The free plan runs one tablet at a time: pairing another one takes the place of the one before.
                    if (license is { IsPro: false } && devices.Count >= 1) devices.Clear();
                    var token = devices.Add(agent.Length > 80 ? agent[..80] : agent);
                    log?.Invoke("새 기기가 페어링되었습니다.");
                    return Results.Json(new { token });
                case PairResult.Locked:
                    return Results.Json(
                        new { error = "locked", retryAfter = (int)Math.Ceiling(pairing.LockRemaining.TotalSeconds) },
                        statusCode: 429);
                default:
                    return Results.Json(new { error = "wrong" }, statusCode: 403);
            }
        });

        app.MapGet("/api/layout", (HttpContext ctx) =>
        {
            if (!Authed(ctx)) return Results.Unauthorized();
            var cfg = config.Current;
            // Launch targets and arguments stay on the PC; the tablet only gets what it draws.
            return Results.Json(new
            {
                version = config.Version,
                theme = cfg.Theme,
                rounded = cfg.Rounded,
                lang = Lang.Current,
                fullscreen = cfg.Fullscreen,
                keepScreenOn = cfg.KeepScreenOn,
                columns = cfg.Columns,
                pages = cfg.Pages.Select((p, pi) => new
                {
                    name = p.Name,
                    tiles = p.Tiles.Select((t, ti) => new
                    {
                        id = $"p{pi}t{ti}",
                        type = t.Type,
                        label = t.Label,
                        icon = t.Icon,
                        color = t.Color,
                        span = t.Span,
                        minutes = t.Minutes,
                        action = t.Type == "action" ? t.Action : null,
                        hold = t.Hold == true ? true : (bool?)null,
                        // A page name is not a secret; every other target stays on the PC.
                        page = t.Type == "action" && t.Action == "page" ? t.Target : null,
                        zone = t.Type == "clock" ? t.TimeZone : null,
                        hour12 = t.Hour12 == true ? true : (bool?)null,
                        seconds = t.Seconds,
                        city = t.Type == "weather" ? t.City : null,
                        place = t.Type == "weather" && t.Lat != null && t.Lon != null ? WeatherService.Key(t.Lat.Value, t.Lon.Value) : null,
                    }),
                }),
            });
        });

        app.MapGet("/api/state", (HttpContext ctx) =>
            Authed(ctx) ? Results.Json(State()) : Results.Unauthorized());

        app.MapPost("/api/press", async (HttpContext ctx) =>
        {
            if (!Authed(ctx)) return Results.Unauthorized();
            var req = await Read<PressRequest>(ctx);
            if (req?.Id == null) return Results.BadRequest();
            var cfg = config.Current;
            // The tablet may still be showing an older layout; never press the wrong tile.
            if (req.Version != config.Version) return Results.Json(new { error = "stale" }, statusCode: 409);
            var tile = FindTile(cfg, req.Id);
            if (tile == null || tile.Type is not ("action" or "nowPlaying")) return Results.NotFound();
            try
            {
                ActionDispatcher.Execute(tile, sys, log);
            }
            catch (Exception ex)
            {
                log?.Invoke($"'{tile.Label ?? tile.Action}' 실행 실패: {ex.Message}");
                return Results.Json(new { error = "failed", message = ex.Message }, statusCode: 500);
            }
            return Results.Json(State());
        });

        app.MapPost("/api/volume", async (HttpContext ctx) =>
        {
            if (!Authed(ctx)) return Results.Unauthorized();
            var req = await Read<VolumeRequest>(ctx);
            if (req == null) return Results.BadRequest();
            sys.SetVolume(Math.Clamp(req.Value, 0, 100));
            return Results.Json(State());
        });

        return app;
    }

    private static TileConfig? FindTile(PadConfig cfg, string id)
    {
        if (id.Length is 0 or > 16 || id[0] != 'p') return null;
        var sep = id.IndexOf('t');
        if (sep < 2) return null;
        if (!int.TryParse(id.AsSpan(1, sep - 1), out var pi) || !int.TryParse(id.AsSpan(sep + 1), out var ti)) return null;
        if (pi < 0 || pi >= cfg.Pages.Count) return null;
        var tiles = cfg.Pages[pi].Tiles;
        return ti < 0 || ti >= tiles.Count ? null : tiles[ti];
    }

    private static async Task<T?> Read<T>(HttpContext ctx) where T : class
    {
        try
        {
            return await JsonSerializer.DeserializeAsync<T>(ctx.Request.Body, ConfigStore.Json);
        }
        catch (Exception ex) when (ex is JsonException or BadHttpRequestException or IOException)
        {
            return null;
        }
    }

    private static IResult Asset(string name, string contentType, bool cache = false)
    {
        var stream = typeof(PadServer).Assembly.GetManifestResourceStream("web/" + name);
        if (stream == null) return Results.NotFound();
        return new NoCacheStream(stream, contentType, cache);
    }

    private sealed class NoCacheStream(Stream stream, string contentType, bool cache) : IResult
    {
        public async Task ExecuteAsync(HttpContext ctx)
        {
            ctx.Response.ContentType = contentType;
            ctx.Response.Headers.CacheControl = cache ? "public, max-age=604800" : "no-cache";
            ctx.Response.Headers.XContentTypeOptions = "nosniff";
            await using (stream) await stream.CopyToAsync(ctx.Response.Body);
        }
    }

    public async ValueTask DisposeAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await _app.StopAsync(cts.Token);
        await _app.DisposeAsync();
    }
}
