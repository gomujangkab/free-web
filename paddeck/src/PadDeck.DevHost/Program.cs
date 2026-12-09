// Runs the pad server with pretend system actions, so the tablet screen can be
// developed and tested on any OS. Usage: dotnet run -- [dataDir] [port]
using PadDeck.Core;

var dir = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "paddeck-dev");
var port = args.Length > 1 ? int.Parse(args[1]) : 7420;

var config = new ConfigStore(Path.Combine(dir, "config.json"));
var devices = new DeviceStore(Path.Combine(dir, "devices.json"));
var pairing = new PairingManager();
await using var server = await PadServer.StartAsync(config, devices, pairing, new FakeActions(), port, log: Console.WriteLine);

Console.WriteLine($"LISTENING http://localhost:{server.Port}");
Console.WriteLine($"CODE {pairing.Current.Code}");
Console.WriteLine($"EDIT {server.EditorUrl}");
await Task.Delay(Timeout.Infinite);

sealed class FakeActions : ISystemActions
{
    private int _volume = 40;
    private bool _muted, _micMuted;
    public void SendMediaKey(MediaKey key) => Console.WriteLine($"ACTION media {key}");
    public int? GetVolume() => _volume;
    public void SetVolume(int percent) { _volume = percent; Console.WriteLine($"ACTION volume {percent}"); }
    public bool? GetMuted() => _muted;
    public void SetMuted(bool muted) { _muted = muted; Console.WriteLine($"ACTION muted {muted}"); }
    public bool? GetMicMuted() => _micMuted;
    public void SetMicMuted(bool muted) { _micMuted = muted; Console.WriteLine($"ACTION mic-muted {muted}"); }
    public void Launch(string target, string? args) => Console.WriteLine($"ACTION launch {target} {args}");
    public void LockScreen() => Console.WriteLine("ACTION lock");
    public void SendKeys(IReadOnlyList<ushort> keys) => Console.WriteLine("ACTION keys " + string.Join(",", keys.Select(k => k.ToString("X2"))));
    public void TypeText(string text) => Console.WriteLine("ACTION text " + text);
    public void DisplayOff() => Console.WriteLine("ACTION display-off");
    public void Sleep() => Console.WriteLine("ACTION sleep");
    public void ToggleDarkMode() => Console.WriteLine("ACTION dark-mode");
    public NowPlaying? GetNowPlaying() => new("밤편지", "아이유", true);
    public SystemStats? GetStats() => new(23 + DateTime.Now.Second % 7, 61);
    public IReadOnlyList<AppEntry> ListApps() => new AppEntry[]
    {
        new("계산기", @"C:\Windows\System32\calc.exe"),
        new("그림판", @"C:\Windows\System32\mspaint.exe"),
        new("크롬", @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Chrome.lnk"),
    };
}
