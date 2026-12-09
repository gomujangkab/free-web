using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace PadDeck.Core;

public sealed class PadConfig
{
    public int Port { get; set; } = 7420;
    public string Theme { get; set; } = "slate";
    public bool Rounded { get; set; } = true;
    /// <summary>Ask the tablet browser to hide its bars on the first touch, where it can.</summary>
    public bool Fullscreen { get; set; } = true;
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
    /// <summary>action | clock | volume | nowPlaying | stats | timer</summary>
    public string Type { get; set; } = "action";
    public string? Label { get; set; }
    public string? Icon { get; set; }
    /// <summary>A palette name (blue, green, red, amber, purple, teal, pink) or #rrggbb.</summary>
    public string? Color { get; set; }
    public int Span { get; set; } = 1;
    public string? Action { get; set; }
    public string? Target { get; set; }
    public string? Args { get; set; }
    /// <summary>For the hotkey action, e.g. "ctrl+shift+s".</summary>
    public string? Keys { get; set; }
    /// <summary>For the text action.</summary>
    public string? Text { get; set; }
    /// <summary>For the timer widget.</summary>
    public int? Minutes { get; set; }
    /// <summary>The tablet only runs this tile after a long press (for shutdown and the like).</summary>
    public bool? Hold { get; set; }
    /// <summary>For the macro action.</summary>
    public List<StepConfig>? Steps { get; set; }
    /// <summary>Weather widget: place name shown, and where it is.</summary>
    public string? City { get; set; }
    public double? Lat { get; set; }
    public double? Lon { get; set; }
    /// <summary>Clock widget: an IANA zone such as Asia/Seoul; empty = the PC's own time.</summary>
    public string? TimeZone { get; set; }
    public bool? Hour12 { get; set; }
    /// <summary>Photo widget: folder on the PC and seconds per picture.</summary>
    public string? Folder { get; set; }
    public int? Seconds { get; set; }
}

public sealed class StepConfig
{
    public string? Action { get; set; }
    public string? Target { get; set; }
    public string? Args { get; set; }
    public string? Keys { get; set; }
    public string? Text { get; set; }
    /// <summary>Pause after this step, in milliseconds.</summary>
    public int? DelayMs { get; set; }
}

/// <summary>
/// Loads config.json and reloads it when the file changes on disk.
/// A broken edit never takes the pad down: the last good config stays in use
/// and <see cref="LastError"/> says what is wrong.
/// </summary>
public sealed partial class ConfigStore
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static readonly string[] Colors = { "blue", "green", "red", "amber", "purple", "teal", "pink" };
    public static readonly string[] TileTypes = { "action", "clock", "volume", "nowPlaying", "stats", "timer", "weather", "photos", "network", "label", "screen" };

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

    /// <summary>Validates and stores a config coming from the editor.</summary>
    /// <exception cref="JsonException">The config is not valid; nothing was saved.</exception>
    public void Save(PadConfig config)
    {
        var text = JsonSerializer.Serialize(config, Json);
        var parsed = Parse(text);
        lock (_lock)
        {
            // The port is only read at start-up and is not the editor's to change.
            parsed.Port = _current.Port;
            text = JsonSerializer.Serialize(parsed, Json);
            File.WriteAllText(Path, text);
            _stamp = File.GetLastWriteTimeUtc(Path);
            _current = parsed;
            LastError = null;
            Version++;
        }
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();

    public static PadConfig Parse(string text)
    {
        var cfg = JsonSerializer.Deserialize<PadConfig>(text, Json)
                  ?? throw new JsonException("설정이 비어 있습니다");
        if (cfg.Port is < 1024 or > 65535) throw new JsonException("port 는 1024~65535 사이여야 합니다");
        if (cfg.Columns is < 2 or > 8) throw new JsonException("columns 는 2~8 사이여야 합니다");
        if (string.IsNullOrWhiteSpace(cfg.Theme) || cfg.Theme.Length > 24) cfg.Theme = "slate";
        cfg.Pages ??= new();
        if (cfg.Pages.Count == 0) throw new JsonException("페이지가 하나 이상 있어야 합니다");
        if (cfg.Pages.Count > 12) throw new JsonException("페이지는 12개까지 만들 수 있습니다");
        foreach (var page in cfg.Pages)
        {
            page.Name ??= "";
            if (page.Name.Length > 20) throw new JsonException("페이지 이름은 20자까지입니다");
            page.Tiles ??= new();
            if (page.Tiles.Count > 48) throw new JsonException($"'{page.Name}' 페이지: 버튼은 48개까지입니다");
            foreach (var t in page.Tiles)
            {
                t.Span = Math.Clamp(t.Span, 1, cfg.Columns);
                var name = string.IsNullOrWhiteSpace(t.Label) ? (t.Action ?? t.Type) : t.Label;
                if (t.Label is { Length: > 40 }) throw new JsonException($"'{name[..12]}…': 이름은 40자까지입니다");
                if (t.Icon is { Length: > 16 }) throw new JsonException($"'{name}': 아이콘 글자가 너무 깁니다");
                if (string.IsNullOrEmpty(t.Color)) t.Color = null;
                else if (!Colors.Contains(t.Color) && !HexColor().IsMatch(t.Color))
                    throw new JsonException($"'{name}': 색 '{t.Color}' 을(를) 알 수 없습니다");

                if (!TileTypes.Contains(t.Type)) throw new JsonException($"'{name}': 알 수 없는 종류 '{t.Type}'");
                if (t.Type == "timer") t.Minutes = Math.Clamp(t.Minutes ?? 25, 1, 600);
                if (t.TimeZone is { Length: > 64 }) throw new JsonException($"'{name}': 시간대 이름이 너무 깁니다");
                if (t.Type == "weather")
                {
                    if (t.Lat is not (>= -90 and <= 90) || t.Lon is not (>= -180 and <= 180))
                        throw new JsonException("날씨 위젯: 도시를 검색해서 골라 주세요");
                    if (t.City is { Length: > 40 }) t.City = t.City[..40];
                }
                if (t.Type == "photos")
                {
                    if (string.IsNullOrWhiteSpace(t.Folder)) throw new JsonException("사진 위젯: 사진이 든 폴더를 지정하세요");
                    if (t.Folder.Length > 400) throw new JsonException("사진 위젯: 폴더 경로가 너무 깁니다");
                    t.Seconds = Math.Clamp(t.Seconds ?? 15, 5, 3600);
                }
                if (t.Type == "screen") t.Seconds = Math.Clamp(t.Seconds ?? 2, 1, 60);
                if (t.Type != "action") continue;

                if (!ActionDispatcher.IsKnown(t.Action))
                    throw new JsonException($"'{name}': 알 수 없는 동작 '{t.Action}'");
                if (t.Action == "page")
                {
                    if (string.IsNullOrWhiteSpace(t.Target)) throw new JsonException($"'{name}': 이동할 페이지를 고르세요");
                }
                else if (t.Action == "macro")
                {
                    if (t.Steps == null || t.Steps.Count == 0) throw new JsonException($"'{name}': 매크로에 단계를 하나 이상 넣으세요");
                    if (t.Steps.Count > 12) throw new JsonException($"'{name}': 매크로 단계는 12개까지입니다");
                    for (var i = 0; i < t.Steps.Count; i++)
                    {
                        var step = t.Steps[i];
                        if (!ActionDispatcher.IsStepAction(step.Action))
                            throw new JsonException($"'{name}' {i + 1}번째 단계: 쓸 수 없는 동작 '{step.Action}'");
                        step.DelayMs = Math.Clamp(step.DelayMs ?? 150, 0, 10_000);
                        CheckAction($"'{name}' {i + 1}번째 단계", step.Action!, step.Target, step.Keys, step.Text);
                    }
                }
                else
                {
                    CheckAction($"'{name}'", t.Action!, t.Target, t.Keys, t.Text);
                }
                if (t.Action != "macro") t.Steps = null;
            }
        }
        return cfg;
    }

    private static void CheckAction(string name, string action, string? target, string? keys, string? text)
    {
        switch (action)
        {
            case "launch":
                if (string.IsNullOrWhiteSpace(target)) throw new JsonException($"{name}: 실행할 프로그램을 지정하세요");
                break;
            case "open":
                if (!IsWebUrl(target)) throw new JsonException($"{name}: http:// 또는 https:// 로 시작하는 주소를 넣으세요");
                break;
            case "hotkey":
                try { KeyCombo.Parse(keys); }
                catch (FormatException ex) { throw new JsonException($"{name}: {ex.Message}"); }
                break;
            case "text":
                if (string.IsNullOrEmpty(text)) throw new JsonException($"{name}: 입력할 글자를 넣으세요");
                if (text.Length > 500) throw new JsonException($"{name}: 입력할 글자는 500자까지입니다");
                break;
        }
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
                    new() { Label = "화면 캡처", Icon = "camera", Action = "hotkey", Keys = "win+shift+s", Color = "amber" },
                },
            },
            new PageConfig
            {
                Name = "작업",
                Tiles =
                {
                    new() { Type = "nowPlaying", Span = 2 },
                    new() { Type = "stats", Span = 2 },
                    new() { Label = "복사", Icon = "copy", Action = "hotkey", Keys = "ctrl+c" },
                    new() { Label = "붙여넣기", Icon = "paste", Action = "hotkey", Keys = "ctrl+v" },
                    new() { Label = "바탕화면", Icon = "monitor", Action = "hotkey", Keys = "win+d" },
                    new() { Type = "timer", Label = "집중", Minutes = 25 },
                    new() { Label = "탐색기", Icon = "folder", Action = "launch", Target = "explorer.exe", Color = "amber" },
                    new() { Label = "메모장", Icon = "app", Action = "launch", Target = "notepad.exe", Color = "green" },
                    new() { Label = "웹 검색", Icon = "link", Action = "open", Target = "https://www.google.com", Color = "blue" },
                    new() { Label = "모니터 끄기", Icon = "moon", Action = "system.displayOff", Color = "purple" },
                },
            },
        },
    };
}
