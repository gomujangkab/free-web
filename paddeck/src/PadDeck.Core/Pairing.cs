using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PadDeck.Core;

public enum PairResult { Ok, Wrong, Locked }

/// <summary>
/// Six-digit pairing code shown on the PC. It expires after five minutes, is
/// used up by one successful pairing, and wrong guesses lock pairing for a while.
/// </summary>
public sealed class PairingManager
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan LockDuration = TimeSpan.FromSeconds(30);
    public const int MaxFailures = 5;

    private readonly object _lock = new();
    private readonly TimeProvider _time;
    private string _code = "";
    private DateTimeOffset _expires;
    private DateTimeOffset _lockedUntil;
    private int _failures;

    public PairingManager(TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        Rotate();
    }

    public (string Code, DateTimeOffset ExpiresAt) Current
    {
        get
        {
            lock (_lock)
            {
                if (_time.GetUtcNow() >= _expires) Rotate();
                return (_code, _expires);
            }
        }
    }

    public TimeSpan LockRemaining
    {
        get
        {
            lock (_lock)
            {
                var left = _lockedUntil - _time.GetUtcNow();
                return left > TimeSpan.Zero ? left : TimeSpan.Zero;
            }
        }
    }

    public PairResult TryConsume(string? code)
    {
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            if (now < _lockedUntil) return PairResult.Locked;
            if (now >= _expires) Rotate();

            var ok = code != null && code.Length == _code.Length &&
                     CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(code), Encoding.ASCII.GetBytes(_code));
            if (ok)
            {
                Rotate();
                return PairResult.Ok;
            }
            if (++_failures >= MaxFailures)
            {
                _lockedUntil = now + LockDuration;
                Rotate();
            }
            return PairResult.Wrong;
        }
    }

    private void Rotate()
    {
        _code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        _expires = _time.GetUtcNow() + CodeLifetime;
        _failures = 0;
    }
}

public sealed class PairedDevice
{
    public string TokenHash { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTimeOffset PairedAt { get; set; }
}

/// <summary>Paired tablets. Only a hash of each token is kept on disk.</summary>
public sealed class DeviceStore
{
    private readonly object _lock = new();
    private readonly string _path;
    private List<PairedDevice> _devices = new();

    public DeviceStore(string path)
    {
        _path = path;
        try
        {
            if (File.Exists(path))
                _devices = JsonSerializer.Deserialize<List<PairedDevice>>(File.ReadAllText(path), ConfigStore.Json) ?? new();
        }
        catch
        {
            _devices = new();
        }
    }

    public int Count { get { lock (_lock) return _devices.Count; } }

    public string Add(string name)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        lock (_lock)
        {
            _devices.Add(new PairedDevice { TokenHash = Hash(token), Name = name, PairedAt = DateTimeOffset.UtcNow });
            Save();
        }
        return token;
    }

    public bool IsValid(string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 128) return false;
        var hash = Hash(token);
        lock (_lock) return _devices.Exists(d => d.TokenHash == hash);
    }

    public void Clear()
    {
        lock (_lock)
        {
            _devices.Clear();
            Save();
        }
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        File.WriteAllText(_path, JsonSerializer.Serialize(_devices, ConfigStore.Json));
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
