namespace PadDeck.Core;

public enum MediaKey { PlayPause, Next, Previous }

public sealed record NowPlaying(string Title, string Artist, bool Playing);
public sealed record SystemStats(int Cpu, int Memory, int? Battery = null, bool? Charging = null);
public sealed record AppEntry(string Name, string Target);

/// <summary>Everything the pad can do to the PC. Null return = not available on this machine.</summary>
public interface ISystemActions
{
    void SendMediaKey(MediaKey key);
    int? GetVolume();
    void SetVolume(int percent);
    bool? GetMuted();
    void SetMuted(bool muted);
    bool? GetMicMuted();
    void SetMicMuted(bool muted);
    void Launch(string target, string? args);
    void LockScreen();
    /// <summary>Presses the keys in order and releases them in reverse.</summary>
    void SendKeys(IReadOnlyList<ushort> virtualKeys);
    void TypeText(string text);
    void DisplayOff();
    void Sleep();
    void ToggleDarkMode();
    NowPlaying? GetNowPlaying();
    SystemStats? GetStats();
    /// <summary>Installed programs, for the editor's app picker.</summary>
    IReadOnlyList<AppEntry> ListApps();
    void Shutdown(bool restart);
    void Hibernate();
    bool GetKeepAwake();
    void SetKeepAwake(bool on);
    /// <summary>Name of the speaker/headphone device in use.</summary>
    string? GetOutputDevice();
    void NextOutputDevice();
    /// <summary>A smaller JPEG of a picture for the slideshow, or null to send the file as it is.</summary>
    byte[]? ShrinkImage(string path, int maxSide);
    /// <summary>A JPEG of the main monitor no larger than maxSide, or null when it cannot be read (lock screen).</summary>
    byte[]? CaptureScreen(int maxSide);
}

public static class ActionDispatcher
{
    public const int VolumeStep = 5;

    private static readonly HashSet<string> Known = new()
    {
        "media.playPause", "media.next", "media.prev",
        "volume.up", "volume.down", "volume.mute",
        "mic.toggle", "launch", "open", "hotkey", "text",
        "system.lock", "system.displayOff", "system.sleep", "system.darkMode",
        "system.hibernate", "system.shutdown", "system.restart", "system.keepAwake",
        "audio.nextOutput", "page", "macro",
    };

    /// <summary>Actions a macro step may use (no nesting, nothing that only makes sense on the tablet).</summary>
    public static bool IsStepAction(string? action) => IsKnown(action) && action is not ("macro" or "page");

    public static bool IsKnown(string? action) => action != null && Known.Contains(action);

    /// <summary>
    /// Runs what the PC-side config says a tile does. The tablet only ever names a
    /// tile, so it cannot make the PC run anything that is not configured here.
    /// </summary>
    public static void Execute(TileConfig tile, ISystemActions sys, Action<string>? log = null)
    {
        if (tile.Type == "nowPlaying")
        {
            sys.SendMediaKey(MediaKey.PlayPause);
            return;
        }
        switch (tile.Action)
        {
            case "media.playPause": sys.SendMediaKey(MediaKey.PlayPause); break;
            case "media.next": sys.SendMediaKey(MediaKey.Next); break;
            case "media.prev": sys.SendMediaKey(MediaKey.Previous); break;
            case "volume.up": sys.SetVolume(Math.Min(100, (sys.GetVolume() ?? 0) + VolumeStep)); break;
            case "volume.down": sys.SetVolume(Math.Max(0, (sys.GetVolume() ?? 0) - VolumeStep)); break;
            case "volume.mute": sys.SetMuted(!(sys.GetMuted() ?? false)); break;
            case "mic.toggle": sys.SetMicMuted(!(sys.GetMicMuted() ?? false)); break;
            case "launch":
            case "open": sys.Launch(tile.Target!, tile.Args); break;
            case "hotkey": sys.SendKeys(KeyCombo.Parse(tile.Keys)); break;
            case "text": sys.TypeText(tile.Text!); break;
            case "system.lock": sys.LockScreen(); break;
            case "system.displayOff": sys.DisplayOff(); break;
            case "system.sleep": sys.Sleep(); break;
            case "system.darkMode": sys.ToggleDarkMode(); break;
            case "system.hibernate": sys.Hibernate(); break;
            case "system.shutdown": sys.Shutdown(restart: false); break;
            case "system.restart": sys.Shutdown(restart: true); break;
            case "system.keepAwake": sys.SetKeepAwake(!sys.GetKeepAwake()); break;
            case "audio.nextOutput": sys.NextOutputDevice(); break;
            case "page": break; // handled on the tablet
            case "macro": RunMacro(tile, sys, log); break;
            default: throw new InvalidOperationException($"unknown action '{tile.Action}'");
        }
    }

    /// <summary>Runs the steps one after another in the background, so the tablet is answered at once.</summary>
    private static void RunMacro(TileConfig tile, ISystemActions sys, Action<string>? log)
    {
        var steps = tile.Steps!.ToArray();
        _ = Task.Run(async () =>
        {
            foreach (var step in steps)
            {
                try
                {
                    Execute(new TileConfig
                    {
                        Action = step.Action, Target = step.Target, Args = step.Args, Keys = step.Keys, Text = step.Text,
                    }, sys);
                }
                catch (Exception ex)
                {
                    log?.Invoke($"'{tile.Label}' 매크로의 '{step.Action}' 단계 실패: {ex.Message}");
                    return;
                }
                await Task.Delay(Math.Clamp(step.DelayMs ?? 150, 0, 10_000));
            }
        });
    }
}
