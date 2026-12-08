using System.Net;
using System.Reflection;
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

    private readonly WebApplication _app;
    public int Port { get; }

    private PadServer(WebApplication app, int port)
    {
        _app = app;
        Port = port;
    }

    private sealed record PairRequest(string? Code);
    private sealed record PressRequest(string? Id, int Version);
    private sealed record VolumeRequest(int Value);

    /// <summary>
    /// Starts listening on <paramref name="port"/> (0 = any free port). If the port
    /// is taken, the next ones are tried up to <paramref name="attempts"/> times.
    /// </summary>
    public static async Task<PadServer> StartAsync(
        ConfigStore config, DeviceStore devices, PairingManager pairing, ISystemActions sys,
        int port, int attempts = 10, Action<string>? log = null)
    {
        IOException? last = null;
        for (var i = 0; i < Math.Max(1, attempts); i++)
        {
            var tryPort = port == 0 ? 0 : port + i;
            var app = Build(config, devices, pairing, sys, tryPort, log);
            try
            {
                await app.StartAsync();
                var bound = app.Services.GetRequiredService<IServer>().Features
                    .Get<IServerAddressesFeature>()!.Addresses.First();
                return new PadServer(app, new Uri(bound.Replace("0.0.0.0", "127.0.0.1")).Port);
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
        int port, Action<string>? log)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o =>
        {
            o.Listen(IPAddress.Any, port);
            o.AddServerHeader = false;
            o.Limits.MaxRequestBodySize = 16 * 1024;
        });
        var app = builder.Build();

        bool Authed(HttpContext ctx) => devices.IsValid(ctx.Request.Headers[TokenHeader].ToString());

        object State() => new
        {
            volume = sys.GetVolume(),
            muted = sys.GetMuted(),
            micMuted = sys.GetMicMuted(),
            layoutVersion = Touch(config),
            // PC wall-clock time, so a tablet with a wrong clock still shows the right one.
            nowLocalMs = DateTimeOffset.Now.ToUnixTimeMilliseconds() + (long)DateTimeOffset.Now.Offset.TotalMilliseconds,
        };

        app.MapGet("/", () => Asset("index.html", "text/html; charset=utf-8"));
        app.MapGet("/app.css", () => Asset("app.css", "text/css; charset=utf-8"));
        app.MapGet("/app.js", () => Asset("app.js", "application/javascript; charset=utf-8"));

        app.MapPost("/api/pair", async (HttpContext ctx) =>
        {
            var req = await Read<PairRequest>(ctx);
            if (req == null) return Results.BadRequest();
            switch (pairing.TryConsume(req.Code))
            {
                case PairResult.Ok:
                    var agent = ctx.Request.Headers.UserAgent.ToString();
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
                        action = t.Type == "action" ? t.Action : null,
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
            if (tile == null || tile.Type != "action") return Results.NotFound();
            try
            {
                ActionDispatcher.Execute(tile, sys);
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

    private static int Touch(ConfigStore config)
    {
        _ = config.Current; // picks up edits to config.json
        return config.Version;
    }

    private static TileConfig? FindTile(PadConfig cfg, string id)
    {
        if (id.Length > 16 || id[0] != 'p') return null;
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

    private static IResult Asset(string name, string contentType)
    {
        var stream = typeof(PadServer).Assembly.GetManifestResourceStream("web/" + name);
        if (stream == null) return Results.NotFound();
        return new NoCacheStream(stream, contentType);
    }

    private sealed class NoCacheStream(Stream stream, string contentType) : IResult
    {
        public async Task ExecuteAsync(HttpContext ctx)
        {
            ctx.Response.ContentType = contentType;
            ctx.Response.Headers.CacheControl = "no-cache";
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
