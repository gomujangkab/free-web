namespace PadDeck.Core;

public enum MediaKey { PlayPause, Next, Previous }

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
}

public static class ActionDispatcher
{
    public const int VolumeStep = 5;

    private static readonly HashSet<string> Known = new()
    {
        "media.playPause", "media.next", "media.prev",
        "volume.up", "volume.down", "volume.mute",
        "mic.toggle", "launch", "open", "system.lock",
    };

    public static bool IsKnown(string? action) => action != null && Known.Contains(action);

    /// <summary>
    /// Runs the action stored in the PC-side config for a tile. The tablet only
    /// ever names a tile, so it cannot make the PC run anything not configured here.
    /// </summary>
    public static void Execute(TileConfig tile, ISystemActions sys)
    {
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
            case "system.lock": sys.LockScreen(); break;
            default: throw new InvalidOperationException($"unknown action '{tile.Action}'");
        }
    }
}
