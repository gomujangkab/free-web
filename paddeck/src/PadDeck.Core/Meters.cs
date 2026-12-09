using System.Net.NetworkInformation;

namespace PadDeck.Core;

public sealed record NetSpeed(long Down, long Up);

/// <summary>Bytes per second over all real network adapters.</summary>
public sealed class NetMeter
{
    private readonly object _lock = new();
    private long _rx, _tx, _at;
    private NetSpeed _last = new(0, 0);
    private bool _primed;

    public NetSpeed Read()
    {
        lock (_lock)
        {
            var now = Environment.TickCount64;
            if (_primed && now - _at < 900) return _last;
            long rx = 0, tx = 0;
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                    var s = nic.GetIPStatistics();
                    rx += s.BytesReceived;
                    tx += s.BytesSent;
                }
            }
            catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException)
            {
                return _last;
            }
            if (_primed && now > _at && rx >= _rx && tx >= _tx)
                _last = new NetSpeed((rx - _rx) * 1000 / (now - _at), (tx - _tx) * 1000 / (now - _at));
            _rx = rx; _tx = tx; _at = now; _primed = true;
            return _last;
        }
    }
}

/// <summary>Lists the pictures in a folder for the slideshow tile.</summary>
public sealed class PhotoStore
{
    public const long MaxBytes = 25 * 1024 * 1024;

    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png",
        [".gif"] = "image/gif", [".webp"] = "image/webp", [".bmp"] = "image/bmp",
    };

    private readonly object _lock = new();
    private readonly Dictionary<string, (long At, string[] Files)> _cache = new(StringComparer.OrdinalIgnoreCase);

    public static string? ContentType(string path) => Types.GetValueOrDefault(Path.GetExtension(path));

    public string[] Files(string folder)
    {
        folder = Environment.ExpandEnvironmentVariables(folder);
        lock (_lock)
        {
            var now = Environment.TickCount64;
            if (_cache.TryGetValue(folder, out var hit) && now - hit.At < 60_000) return hit.Files;
            string[] files;
            try
            {
                files = Directory.Exists(folder)
                    ? Directory.EnumerateFiles(folder)
                        .Where(f => Types.ContainsKey(Path.GetExtension(f)))
                        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                        .Take(1000).ToArray()
                    : Array.Empty<string>();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                files = Array.Empty<string>();
            }
            _cache[folder] = (now, files);
            return files;
        }
    }
}
