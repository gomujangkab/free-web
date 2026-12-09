namespace PadDeck.Core;

public enum MediaKey { PlayPause, Next, Previous }

public sealed record NowPlaying(string Title, string Artist, bool Playing);
public sealed record SystemStats(int Cpu, int Memory);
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
    };

    public static bool IsKnown(string? action) => action != null && Known.Contains(action);

    /// <summary>
    /// Runs what the PC-side config says a tile does. The tablet only ever names a
    /// tile, so it cannot make the PC run anything that is not configured here.
    /// </summary>
    public static void Execute(TileConfig tile, ISystemActions sys)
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
            default: throw new InvalidOperationException($"unknown action '{tile.Action}'");
        }
    }
}
