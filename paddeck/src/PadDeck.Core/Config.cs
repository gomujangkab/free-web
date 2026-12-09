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
    /// <summary>"en", "ko" or "auto" (follow Windows). English unless chosen otherwise.</summary>
    public string Language { get; set; } = "en";
    /// <summary>
    /// The language ("ko" or "en") the names that came with the starting layout are written in.
    /// When it differs from the language in use, those names are translated once (see ConfigStore.Relabel).
    /// </summary>
    public string? NamesIn { get; set; }
    /// <summary>Ask the tablet browser to hide its bars on the first touch, where it can.</summary>
    public bool Fullscreen { get; set; } = true;
    /// <summary>Ask the tablet browser not to dim or turn off its screen while the pad is showing, where it can.</summary>
    public bool KeepScreenOn { get; set; } = true;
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

/// <summary>A change that needs PadDeck Pro. Nothing was saved.</summary>
public sealed class ProRequiredException(string message) : JsonException(message);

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

    /// <summary>
    /// Says whether this PC has PadDeck Pro. When it is set and answers no, a change may not go further
    /// past the free plan than the config already is (see <see cref="FreeLimit"/>). Not set: no limits.
    /// </summary>
    public Func<bool>? IsPro { get; set; }

    public const int FreePages = 2;
    public static readonly string[] FreeThemes = { "slate", "dark", "light", "black", "sand" };
    private static readonly string[] ProTileTypes = { "weather", "stats", "network", "photos", "screen" };

    private static bool IsProTile(TileConfig t) => ProTileTypes.Contains(t.Type) || (t.Type == "action" && t.Action == "macro");

    private static bool HasOwnColor(TileConfig t) => t.Color != null && !Colors.Contains(t.Color);

    /// <summary>
    /// Why going from <paramref name="current"/> to <paramref name="next"/> needs Pro, or null when it does not.
    /// What a config already has beyond the free plan stays and keeps working (a licence that was removed,
    /// a layout from before there were plans): only adding more of it is refused.
    /// </summary>
    public static string? FreeLimit(PadConfig current, PadConfig next)
    {
        if (next.Pages.Count > Math.Max(FreePages, current.Pages.Count))
            return Lang.L($"무료 버전은 페이지 {FreePages}장까지입니다. 더 만들려면 PadDeck Pro가 필요합니다.",
                $"The free version has up to {FreePages} pages. More pages need PadDeck Pro.");
        if (!FreeThemes.Contains(next.Theme) && next.Theme != current.Theme)
            return Lang.L("이 테마는 PadDeck Pro에서 쓸 수 있습니다.", "This theme comes with PadDeck Pro.");
        static int Count(PadConfig cfg, Func<TileConfig, bool> which) => cfg.Pages.Sum(p => p.Tiles.Count(which));
        if (Count(next, IsProTile) > Count(current, IsProTile))
            return Lang.L("날씨, CPU · 메모리, 네트워크 속도, 사진 슬라이드쇼, PC 화면 보기 위젯과 매크로는 PadDeck Pro에서 쓸 수 있습니다.",
                "The weather, CPU · memory, network speed, photo slideshow and PC screen widgets, and macros, come with PadDeck Pro.");
        if (Count(next, HasOwnColor) > Count(current, HasOwnColor))
            return Lang.L("직접 고른 색은 PadDeck Pro에서 쓸 수 있습니다.", "Colours you pick yourself come with PadDeck Pro.");
        return null;
    }

    private void CheckPlan(PadConfig next)
    {
        if (IsPro is not { } isPro || isPro()) return;
        if (FreeLimit(_current, next) is { } why) throw new ProRequiredException(why);
    }

    public ConfigStore(string path)
    {
        Path = path;
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
        // The starting layout is written in the language a new config uses, not in whatever language
        // was in effect before any config was read (on a Korean Windows that used to give Korean names
        // under an English interface).
        if (!File.Exists(path))
            File.WriteAllText(path, JsonSerializer.Serialize(Defaults(Lang.For(new PadConfig().Language)), Json));
        try
        {
            _current = Parse(File.ReadAllText(path));
            if (Relabel(_current))
            {
                try { File.WriteAllText(path, JsonSerializer.Serialize(_current, Json)); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        catch (Exception ex)
        {
            _current = Defaults();
            LastError = ex.Message;
        }
        _stamp = File.GetLastWriteTimeUtc(path);
        Lang.Use(_current.Language);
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
                    var parsed = Parse(File.ReadAllText(Path));
                    Relabel(parsed);
                    CheckPlan(parsed); // a hand-edited file is held to the same plan as the editor
                    _current = parsed;
                    Lang.Use(_current.Language);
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
    /// <exception cref="ProRequiredException">The change needs PadDeck Pro; nothing was saved.</exception>
    public void Save(PadConfig config)
    {
        var text = JsonSerializer.Serialize(config, Json);
        var parsed = Parse(text);
        Relabel(parsed);
        lock (_lock)
        {
            CheckPlan(parsed);
            // The port is only read at start-up and is not the editor's to change.
            parsed.Port = _current.Port;
            text = JsonSerializer.Serialize(parsed, Json);
            File.WriteAllText(Path, text);
            _stamp = File.GetLastWriteTimeUtc(Path);
            _current = parsed;
            Lang.Use(parsed.Language);
            LastError = null;
            Version++;
        }
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();

    public static PadConfig Parse(string text)
    {
        var cfg = JsonSerializer.Deserialize<PadConfig>(text, Json)
                  ?? throw new JsonException(Lang.L("설정이 비어 있습니다", "The settings are empty"));
        if (cfg.Port is < 1024 or > 65535) throw new JsonException(Lang.L("port 는 1024~65535 사이여야 합니다", "port must be between 1024 and 65535"));
        if (cfg.Language is not ("ko" or "en" or "auto")) cfg.Language = "en";
        if (cfg.Columns is < 2 or > 8) throw new JsonException(Lang.L("columns 는 2~8 사이여야 합니다", "columns must be between 2 and 8"));
        if (string.IsNullOrWhiteSpace(cfg.Theme) || cfg.Theme.Length > 24) cfg.Theme = "slate";
        cfg.Pages ??= new();
        if (cfg.Pages.Count == 0) throw new JsonException(Lang.L("페이지가 하나 이상 있어야 합니다", "There must be at least one page"));
        if (cfg.Pages.Count > 12) throw new JsonException(Lang.L("페이지는 12개까지 만들 수 있습니다", "There can be at most 12 pages"));
        foreach (var page in cfg.Pages)
        {
            page.Name ??= "";
            if (page.Name.Length > 20) throw new JsonException(Lang.L("페이지 이름은 20자까지입니다", "A page name can have up to 20 characters"));
            page.Tiles ??= new();
            if (page.Tiles.Count > 48) throw new JsonException(Lang.L($"'{page.Name}' 페이지: 버튼은 48개까지입니다", $"Page '{page.Name}': a page holds up to 48 buttons"));
            foreach (var t in page.Tiles)
            {
                t.Span = Math.Clamp(t.Span, 1, cfg.Columns);
                var name = string.IsNullOrWhiteSpace(t.Label) ? (t.Action ?? t.Type) : t.Label;
                if (t.Label is { Length: > 40 }) throw new JsonException(Lang.L($"'{name[..12]}…': 이름은 40자까지입니다", $"'{name[..12]}…': a name can have up to 40 characters"));
                if (t.Icon is { Length: > 16 }) throw new JsonException(Lang.L($"'{name}': 아이콘 글자가 너무 깁니다", $"'{name}': the icon text is too long"));
                if (string.IsNullOrEmpty(t.Color)) t.Color = null;
                else if (!Colors.Contains(t.Color) && !HexColor().IsMatch(t.Color))
                    throw new JsonException(Lang.L($"'{name}': 색 '{t.Color}' 을(를) 알 수 없습니다", $"'{name}': unknown colour '{t.Color}'"));

                if (!TileTypes.Contains(t.Type)) throw new JsonException(Lang.L($"'{name}': 알 수 없는 종류 '{t.Type}'", $"'{name}': unknown type '{t.Type}'"));
                if (t.Type == "timer") t.Minutes = Math.Clamp(t.Minutes ?? 25, 1, 600);
                if (t.TimeZone is { Length: > 64 }) throw new JsonException(Lang.L($"'{name}': 시간대 이름이 너무 깁니다", $"'{name}': the time zone name is too long"));
                if (t.Type == "weather")
                {
                    if (t.Lat is not (>= -90 and <= 90) || t.Lon is not (>= -180 and <= 180))
                        throw new JsonException(Lang.L("날씨 위젯: 도시를 검색해서 골라 주세요", "Weather: search for a city and pick one"));
                    if (t.City is { Length: > 40 }) t.City = t.City[..40];
                }
                if (t.Type == "photos")
                {
                    if (string.IsNullOrWhiteSpace(t.Folder)) throw new JsonException(Lang.L("사진 위젯: 사진이 든 폴더를 지정하세요", "Photos: choose the folder that holds the pictures"));
                    if (t.Folder.Length > 400) throw new JsonException(Lang.L("사진 위젯: 폴더 경로가 너무 깁니다", "Photos: the folder path is too long"));
                    t.Seconds = Math.Clamp(t.Seconds ?? 15, 5, 3600);
                }
                if (t.Type == "screen") t.Seconds = Math.Clamp(t.Seconds ?? 2, 1, 60);
                if (t.Type != "action") continue;

                if (!ActionDispatcher.IsKnown(t.Action))
                    throw new JsonException(Lang.L($"'{name}': 알 수 없는 동작 '{t.Action}'", $"'{name}': unknown action '{t.Action}'"));
                if (t.Action == "page")
                {
                    if (string.IsNullOrWhiteSpace(t.Target)) throw new JsonException(Lang.L($"'{name}': 이동할 페이지를 고르세요", $"'{name}': choose the page to go to"));
                }
                else if (t.Action == "macro")
                {
                    if (t.Steps == null || t.Steps.Count == 0) throw new JsonException(Lang.L($"'{name}': 매크로에 단계를 하나 이상 넣으세요", $"'{name}': a macro needs at least one step"));
                    if (t.Steps.Count > 12) throw new JsonException(Lang.L($"'{name}': 매크로 단계는 12개까지입니다", $"'{name}': a macro can have up to 12 steps"));
                    for (var i = 0; i < t.Steps.Count; i++)
                    {
                        var step = t.Steps[i];
                        if (!ActionDispatcher.IsStepAction(step.Action))
                            throw new JsonException(Lang.L($"'{name}' {i + 1}번째 단계: 쓸 수 없는 동작 '{step.Action}'", $"'{name}' step {i + 1}: action '{step.Action}' cannot be used here"));
                        step.DelayMs = Math.Clamp(step.DelayMs ?? 150, 0, 10_000);
                        CheckAction(Lang.L($"'{name}' {i + 1}번째 단계", $"'{name}' step {i + 1}"), step.Action!, step.Target, step.Keys, step.Text);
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
                if (string.IsNullOrWhiteSpace(target)) throw new JsonException(Lang.L($"{name}: 실행할 프로그램을 지정하세요", $"{name}: choose what to open"));
                break;
            case "open":
                if (!IsWebUrl(target)) throw new JsonException(Lang.L($"{name}: http:// 또는 https:// 로 시작하는 주소를 넣으세요", $"{name}: enter an address that starts with http:// or https://"));
                break;
            case "hotkey":
                try { KeyCombo.Parse(keys); }
                catch (FormatException ex) { throw new JsonException($"{name}: {ex.Message}"); }
                break;
            case "text":
                if (string.IsNullOrEmpty(text)) throw new JsonException(Lang.L($"{name}: 입력할 글자를 넣으세요", $"{name}: enter the text to type"));
                if (text.Length > 500) throw new JsonException(Lang.L($"{name}: 입력할 글자는 500자까지입니다", $"{name}: the text can have up to 500 characters"));
                break;
        }
    }

    private static bool IsWebUrl(string? s) =>
        Uri.TryCreate(s, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);

    /// <summary>Bumped when <see cref="Relabel"/> learns more names, so configs it already went through get the rest.</summary>
    private const string NamesRevision = ":2";

    private static string NamesMark(string language) => language + NamesRevision;

    /// <summary>Names PadDeck itself gave to pages and buttons, Korean to English and back.</summary>
    private static readonly Lazy<(Dictionary<string, string> ToEnglish, Dictionary<string, string> ToKorean)> GivenNames = new(() =>
    {
        var toEnglish = new Dictionary<string, string>();
        var toKorean = new Dictionary<string, string>();

        // What the editor's "add a button" list names a new button, with the English from the editor's own table.
        var unclear = new HashSet<string>();
        var english = new Dictionary<string, string>();
        foreach (Match m in EnglishPair().Matches(WebText("i18n.js")))
            english[m.Groups[1].Value.Replace("\\'", "'")] = m.Groups[2].Value.Replace("\\'", "'");
        var added = AddedLabel().Matches(WebText("edit.js")).Select(m => m.Groups[1].Value).Append("새 페이지");
        foreach (var ko in added.Distinct())
        {
            if (!english.TryGetValue(ko, out var en) || en == ko) continue;
            toEnglish[ko] = en;
            // Two Korean names with one English text: going back, leave that one as it is.
            if (!toKorean.TryAdd(en, ko)) unclear.Add(en);
        }
        foreach (var en in unclear) toKorean.Remove(en);

        // Names from starting layouts of earlier builds, then today's, which have the last word.
        foreach (var (ko, en) in new[] { ("앱", "Apps"), ("계산기", "Calculator"), ("설정", "Settings") })
        {
            toEnglish[ko] = en;
            toKorean[en] = ko;
        }
        PadConfig korean = Defaults("ko"), englishLayout = Defaults("en");
        for (var p = 0; p < korean.Pages.Count; p++)
        {
            toEnglish[korean.Pages[p].Name] = englishLayout.Pages[p].Name;
            toKorean[englishLayout.Pages[p].Name] = korean.Pages[p].Name;
            for (var t = 0; t < korean.Pages[p].Tiles.Count; t++)
            {
                if (korean.Pages[p].Tiles[t].Label is not { } ko) continue;
                var en = englishLayout.Pages[p].Tiles[t].Label!;
                toEnglish[ko] = en;
                toKorean[en] = ko;
            }
        }
        return (toEnglish, toKorean);
    });

    [GeneratedRegex(@"'((?:[^'\\]|\\.)*)'\s*:\s*'((?:[^'\\]|\\.)*)'")]
    private static partial Regex EnglishPair();

    [GeneratedRegex(@"label: T\('([^']*)'\)")]
    private static partial Regex AddedLabel();

    private static string WebText(string name)
    {
        using var stream = typeof(ConfigStore).Assembly.GetManifestResourceStream("web/" + name);
        if (stream == null) return "";
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Puts the names PadDeck itself gave into the language now in use, when they are still in the other
    /// one: the pages and buttons of the starting layout, buttons added from the editor's list, and the
    /// page a "go to page" button points at. Names the user typed are left alone, and so is everything
    /// once it has been done for this language (<see cref="PadConfig.NamesIn"/>).
    /// </summary>
    /// <returns>True when the config was changed.</returns>
    public static bool Relabel(PadConfig cfg)
    {
        var lang = Lang.For(cfg.Language);
        if (cfg.NamesIn == NamesMark(lang)) return false;
        var names = lang == "en" ? GivenNames.Value.ToEnglish : GivenNames.Value.ToKorean;

        foreach (var page in cfg.Pages)
        {
            if (!names.TryGetValue(page.Name, out var renamed) || cfg.Pages.Any(other => other.Name == renamed)) continue;
            foreach (var tile in cfg.Pages.SelectMany(other => other.Tiles))
                if (tile.Action == "page" && tile.Target == page.Name) tile.Target = renamed;
            page.Name = renamed;
        }
        foreach (var tile in cfg.Pages.SelectMany(page => page.Tiles))
            if (tile.Label != null && names.TryGetValue(tile.Label, out var label)) tile.Label = label;
        cfg.NamesIn = NamesMark(lang);
        return true;
    }

    public static PadConfig Defaults() => Defaults(Lang.Current);

    /// <summary>The starting layout, named in the given language ("ko" or "en").</summary>
    public static PadConfig Defaults(string language) => Build(language, (ko, en) => language == "en" ? en : ko);

    private static PadConfig Build(string language, Func<string, string, string> L) => new()
    {
        NamesIn = NamesMark(language),
        Pages =
        {
            new PageConfig
            {
                Name = L("홈", "Home"),
                Tiles =
                {
                    new() { Type = "clock", Span = 2 },
                    new() { Type = "volume", Span = 2, Label = L("볼륨", "Volume") },
                    new() { Label = L("이전 곡", "Previous"), Icon = "prev", Action = "media.prev" },
                    new() { Label = L("재생 / 정지", "Play / Pause"), Icon = "play", Action = "media.playPause", Color = "blue" },
                    new() { Label = L("다음 곡", "Next"), Icon = "next", Action = "media.next" },
                    new() { Label = L("음소거", "Mute"), Icon = "mute", Action = "volume.mute" },
                    new() { Label = L("마이크", "Microphone"), Icon = "mic", Action = "mic.toggle", Span = 2 },
                    new() { Label = L("화면 잠금", "Lock"), Icon = "lock", Action = "system.lock" },
                    new() { Label = L("화면 캡처", "Screenshot"), Icon = "camera", Action = "hotkey", Keys = "win+shift+s", Color = "amber" },
                },
            },
            new PageConfig
            {
                Name = L("작업", "Work"),
                Tiles =
                {
                    new() { Type = "nowPlaying", Span = 2 },
                    new() { Type = "stats", Span = 2 },
                    new() { Label = L("복사", "Copy"), Icon = "copy", Action = "hotkey", Keys = "ctrl+c" },
                    new() { Label = L("붙여넣기", "Paste"), Icon = "paste", Action = "hotkey", Keys = "ctrl+v" },
                    new() { Label = L("바탕화면", "Desktop"), Icon = "monitor", Action = "hotkey", Keys = "win+d" },
                    new() { Type = "timer", Label = L("집중", "Focus"), Minutes = 25 },
                    new() { Label = L("탐색기", "Files"), Icon = "folder", Action = "launch", Target = "explorer.exe", Color = "amber" },
                    new() { Label = L("메모장", "Notepad"), Icon = "app", Action = "launch", Target = "notepad.exe", Color = "green" },
                    new() { Label = L("웹 검색", "Search"), Icon = "link", Action = "open", Target = "https://www.google.com", Color = "blue" },
                    new() { Label = L("모니터 끄기", "Display off"), Icon = "moon", Action = "system.displayOff", Color = "purple" },
                },
            },
        },
    };
}
