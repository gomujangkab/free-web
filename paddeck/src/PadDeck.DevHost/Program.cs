// Runs the pad server with pretend system actions, so the tablet screen can be
// developed and tested on any OS. Usage: dotnet run -- [dataDir] [port]
using PadDeck.Core;

var dir = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "paddeck-dev");
var port = args.Length > 1 ? int.Parse(args[1]) : 7420;

var config = new ConfigStore(Path.Combine(dir, "config.json"));
var devices = new DeviceStore(Path.Combine(dir, "devices.json"));
var pairing = new PairingManager();
await using var server = await PadServer.StartAsync(config, devices, pairing, new FakeActions(), port, log: Console.WriteLine, weatherHandler: new FakeWeather());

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
    public SystemStats? GetStats() => new(23 + DateTime.Now.Second % 7, 61, 82, true);
    private bool _awake;
    private int _device;
    private static readonly string[] Devices = { "스피커 (Realtek)", "헤드폰 (USB)" };
    public void Shutdown(bool restart) => Console.WriteLine("ACTION " + (restart ? "restart" : "shutdown"));
    public void Hibernate() => Console.WriteLine("ACTION hibernate");
    public bool GetKeepAwake() => _awake;
    public void SetKeepAwake(bool on) { _awake = on; Console.WriteLine($"ACTION keep-awake {on}"); }
    public string? GetOutputDevice() => Devices[_device];
    public void NextOutputDevice() { _device = (_device + 1) % Devices.Length; Console.WriteLine("ACTION output " + Devices[_device]); }
    public byte[]? ShrinkImage(string path, int maxSide) => null;
    public IReadOnlyList<AppEntry> ListApps() => new AppEntry[]
    {
        new("계산기", @"C:\Windows\System32\calc.exe"),
        new("그림판", @"C:\Windows\System32\mspaint.exe"),
        new("크롬", @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Chrome.lnk"),
    };
}

/// <summary>Canned answers in place of the real weather service.</summary>
sealed class FakeWeather : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var json = request.RequestUri!.Host.StartsWith("geocoding")
            ? """{"results":[{"name":"부산광역시","latitude":35.10,"longitude":129.03,"country":"대한민국","admin1":"부산광역시"},{"name":"부산","latitude":37.04,"longitude":128.07,"country":"대한민국","admin1":"충청북도"}]}"""
            : """{"current":{"temperature_2m":5.2,"weather_code":3},"daily":{"temperature_2m_max":[6.8],"temperature_2m_min":[-1.5]}}""";
        return Task.FromResult(new HttpResponseMessage { Content = new StringContent(json) });
    }
}
