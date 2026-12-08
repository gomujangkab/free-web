using System.Text.Encodings.Web;
using System.Text.Json;

namespace PadDeck.Core;

public sealed class PadConfig
{
    public int Port { get; set; } = 7420;
    public string Theme { get; set; } = "dark";
    public int Columns { get; set; } = 4;
    public List<PageConfig> Pages { get; set; } = new();
}

public sealed class PageConfig
{
    public string Name { get; set; } = "";
    public List<TileConfig> Tiles { get; set; } = new();
}

public sealed class TileConfig
{
    /// <summary>action | clock | volume</summary>
    public string Type { get; set; } = "action";
    public string? Label { get; set; }
    public string? Icon { get; set; }
    public string? Color { get; set; }
    public int Span { get; set; } = 1;
    public string? Action { get; set; }
    public string? Target { get; set; }
    public string? Args { get; set; }
}

/// <summary>
/// Loads config.json and reloads it when the file changes on disk.
/// A broken edit never takes the pad down: the last good config stays in use
/// and <see cref="LastError"/> says what is wrong.
/// </summary>
public sealed class ConfigStore
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly object _lock = new();
    private PadConfig _current;
    private DateTime _stamp;

    public string Path { get; }
    public int Version { get; private set; } = 1;
    public string? LastError { get; private set; }

    public ConfigStore(string path)
    {
        Path = path;
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
        if (!File.Exists(path))
            File.WriteAllText(path, JsonSerializer.Serialize(Defaults(), Json));
        _stamp = File.GetLastWriteTimeUtc(path);
        try
        {
            _current = Parse(File.ReadAllText(path));
        }
        catch (Exception ex)
        {
            _current = Defaults();
            LastError = ex.Message;
        }
    }

    public PadConfig Current
    {
        get
        {
            lock (_lock)
            {
                DateTime stamp;
                try { stamp = File.GetLastWriteTimeUtc(Path); }
                catch { return _current; }
                if (stamp == _stamp) return _current;
                _stamp = stamp;
                try
                {
                    _current = Parse(File.ReadAllText(Path));
                    LastError = null;
                    Version++;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                }
                return _current;
            }
        }
    }

    public static PadConfig Parse(string text)
    {
        var cfg = JsonSerializer.Deserialize<PadConfig>(text, Json)
                  ?? throw new JsonException("config.json is empty");
        if (cfg.Port is < 1024 or > 65535) throw new JsonException("port must be between 1024 and 65535");
        if (cfg.Columns is < 2 or > 8) throw new JsonException("columns must be between 2 and 8");
        cfg.Pages ??= new();
        if (cfg.Pages.Count == 0) throw new JsonException("at least one page is required");
        foreach (var page in cfg.Pages)
        {
            page.Tiles ??= new();
            foreach (var t in page.Tiles)
            {
                t.Span = Math.Clamp(t.Span, 1, cfg.Columns);
                var name = t.Label ?? t.Action ?? t.Type;
                switch (t.Type)
                {
                    case "clock":
                    case "volume":
                        break;
                    case "action":
                        if (!ActionDispatcher.IsKnown(t.Action))
                            throw new JsonException($"tile '{name}': unknown action '{t.Action}'");
                        if (t.Action is "launch" or "open" && string.IsNullOrWhiteSpace(t.Target))
                            throw new JsonException($"tile '{name}': '{t.Action}' needs a target");
                        if (t.Action == "open" && !IsWebUrl(t.Target))
                            throw new JsonException($"tile '{name}': 'open' target must be an http(s) address");
                        break;
                    default:
                        throw new JsonException($"tile '{name}': unknown type '{t.Type}'");
                }
            }
        }
        return cfg;
    }

    private static bool IsWebUrl(string? s) =>
        Uri.TryCreate(s, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);

    public static PadConfig Defaults() => new()
    {
        Pages =
        {
            new PageConfig
            {
                Name = "홈",
                Tiles =
                {
                    new() { Type = "clock", Span = 2 },
                    new() { Type = "volume", Span = 2, Label = "볼륨" },
                    new() { Label = "이전 곡", Icon = "prev", Action = "media.prev" },
                    new() { Label = "재생 / 정지", Icon = "play", Action = "media.playPause", Color = "blue" },
                    new() { Label = "다음 곡", Icon = "next", Action = "media.next" },
                    new() { Label = "음소거", Icon = "mute", Action = "volume.mute" },
                    new() { Label = "마이크", Icon = "mic", Action = "mic.toggle", Span = 2 },
                    new() { Label = "화면 잠금", Icon = "lock", Action = "system.lock" },
                    new() { Label = "메모장", Icon = "app", Action = "launch", Target = "notepad.exe", Color = "amber" },
                },
            },
            new PageConfig
            {
                Name = "앱",
                Tiles =
                {
                    new() { Label = "탐색기", Icon = "folder", Action = "launch", Target = "explorer.exe", Color = "amber" },
                    new() { Label = "계산기", Icon = "app", Action = "launch", Target = "calc.exe", Color = "green" },
                    new() { Label = "작업 관리자", Icon = "app", Action = "launch", Target = "taskmgr.exe", Color = "purple" },
                    new() { Label = "설정", Icon = "gear", Action = "launch", Target = "ms-settings:" },
                    new() { Label = "웹 검색", Icon = "link", Action = "open", Target = "https://www.google.com", Color = "blue" },
                },
            },
        },
    };
}
