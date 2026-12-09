using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using PadDeck.Core;
using static PadDeck.WinApp.CoreAudio;

namespace PadDeck.WinApp;

internal sealed class WindowsActions : ISystemActions
{
    // ----- keyboard -----

    private const byte VkMediaNext = 0xB0, VkMediaPrev = 0xB1, VkMediaPlayPause = 0xB3;
    private const ushort VkReturn = 0x0D;
    private const uint InputKeyboard = 1;
    private const uint KeyExtended = 0x0001, KeyUp = 0x0002, KeyUnicode = 0x0004;

    // The union must include the mouse variant, or the struct is too small and SendInput rejects it.
    [StructLayout(LayoutKind.Sequential)]
    internal struct INPUT { public uint type; public InputUnion u; }

    [StructLayout(LayoutKind.Explicit)]
    internal struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, INPUT[] inputs, int size);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    private static INPUT Key(ushort vk, ushort scan, uint flags) => new()
    {
        type = InputKeyboard,
        u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags } },
    };

    // Navigation keys and the Windows key are "extended" keys; without the flag
    // Windows can mistake them for their number-pad twins.
    private static uint Ext(ushort vk) => vk is (>= 0x21 and <= 0x28) or 0x2D or 0x2E or 0x5B or 0x5D ? KeyExtended : 0;

    private static void Send(List<INPUT> inputs)
    {
        if (inputs.Count == 0) return;
        var sent = SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
        if (sent != inputs.Count)
            throw new InvalidOperationException(Lang.L("키 입력을 보낼 수 없습니다 (관리자 권한으로 실행된 창에는 입력이 막힙니다).", "Keys could not be sent (windows running as administrator do not accept them)."));
    }

    public void SendMediaKey(MediaKey key)
    {
        var vk = key switch
        {
            MediaKey.Next => VkMediaNext,
            MediaKey.Previous => VkMediaPrev,
            _ => VkMediaPlayPause,
        };
        keybd_event(vk, 0, 0, UIntPtr.Zero);
        keybd_event(vk, 0, KeyUp, UIntPtr.Zero);
    }

    public void SendKeys(IReadOnlyList<ushort> virtualKeys)
    {
        var inputs = new List<INPUT>();
        foreach (var vk in virtualKeys) inputs.Add(Key(vk, 0, Ext(vk)));
        foreach (var vk in virtualKeys.Reverse()) inputs.Add(Key(vk, 0, Ext(vk) | KeyUp));
        Send(inputs);
    }

    public void TypeText(string text)
    {
        var inputs = new List<INPUT>();
        foreach (var c in text)
        {
            if (c == '\r') continue;
            if (c == '\n')
            {
                inputs.Add(Key(VkReturn, 0, 0));
                inputs.Add(Key(VkReturn, 0, KeyUp));
            }
            else
            {
                inputs.Add(Key(0, c, KeyUnicode));
                inputs.Add(Key(0, c, KeyUnicode | KeyUp));
            }
        }
        Send(inputs);
    }

    // ----- audio -----

    public int? GetVolume() => CoreAudio.GetVolume(EDataFlow.Render, ERole.Multimedia);
    public void SetVolume(int percent) => CoreAudio.SetVolume(EDataFlow.Render, ERole.Multimedia, percent);
    public bool? GetMuted() => GetMute(EDataFlow.Render, ERole.Multimedia);
    public void SetMuted(bool muted) => SetMute(EDataFlow.Render, ERole.Multimedia, muted);

    // Meeting apps use the "communications" microphone, everything else the "console" one.
    // They are usually the same device; mute both so the tile never lies.
    public bool? GetMicMuted()
    {
        var comm = GetMute(EDataFlow.Capture, ERole.Communications);
        var console = GetMute(EDataFlow.Capture, ERole.Console);
        if (comm == null && console == null) return null;
        return (comm ?? true) && (console ?? true);
    }

    public void SetMicMuted(bool muted)
    {
        SetMute(EDataFlow.Capture, ERole.Communications, muted);
        SetMute(EDataFlow.Capture, ERole.Console, muted);
    }

    public string? GetOutputDevice() => DefaultOutput()?.Name;

    public void NextOutputDevice()
    {
        var devices = OutputDevices();
        if (devices.Count < 2) throw new InvalidOperationException(Lang.L("바꿀 수 있는 다른 출력 장치가 없습니다.", "There is no other output device to switch to."));
        var current = DefaultOutput()?.Id;
        var index = devices.FindIndex(d => d.Id == current);
        SetDefaultOutput(devices[(index + 1) % devices.Count].Id);
    }

    private readonly NowPlayingReader _nowPlaying = new();
    public NowPlaying? GetNowPlaying() => _nowPlaying.Read();

    // ----- programs -----

    public void Launch(string target, string? args)
    {
        using var _ = Process.Start(new ProcessStartInfo
        {
            FileName = Environment.ExpandEnvironmentVariables(target),
            Arguments = args ?? "",
            UseShellExecute = true,
        });
    }

    public IReadOnlyList<AppEntry> ListApps()
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var found = new Dictionary<string, string>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var folder in new[] { Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu })
        {
            var root = Environment.GetFolderPath(folder);
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
            try
            {
                foreach (var file in Directory.EnumerateFiles(root, "*.lnk", options))
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (name.Contains("uninstall", StringComparison.OrdinalIgnoreCase) || name.Contains("제거")) continue;
                    found.TryAdd(name, file);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return found.OrderBy(p => p.Key, StringComparer.CurrentCulture).Take(500)
            .Select(p => new AppEntry(p.Key, p.Value)).ToList();
    }

    // ----- system -----

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockWorkStation();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr wParam, string lParam,
        uint flags, uint timeoutMs, out IntPtr result);

    [DllImport("powrprof.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool SetSuspendState([MarshalAs(UnmanagedType.U1)] bool hibernate,
        [MarshalAs(UnmanagedType.U1)] bool force, [MarshalAs(UnmanagedType.U1)] bool disableWakeEvents);

    private static readonly IntPtr Broadcast = new(0xFFFF);

    public void LockScreen()
    {
        if (!LockWorkStation()) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public void DisplayOff() =>
        PostMessage(Broadcast, 0x0112 /* WM_SYSCOMMAND */, new IntPtr(0xF170) /* SC_MONITORPOWER */, new IntPtr(2));

    // Returns only after the PC wakes up again, so it must not hold up the reply to the tablet.
    public void Sleep() => Task.Run(() => SetSuspendState(false, false, false));
    public void Hibernate() => Task.Run(() => SetSuspendState(true, false, false));

    // Windows' own shutdown tool, with a few seconds' notice so open programs can ask about unsaved work.
    public void Shutdown(bool restart)
    {
        using var _ = Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "shutdown.exe"),
            Arguments = (restart ? "/r" : "/s") + " /t 5",
            UseShellExecute = false,
            CreateNoWindow = true,
        });
    }

    // ----- keep awake -----

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    private System.Threading.Timer? _awakeTimer;
    private readonly object _awakeLock = new();

    public bool GetKeepAwake() { lock (_awakeLock) return _awakeTimer != null; }

    public void SetKeepAwake(bool on)
    {
        lock (_awakeLock)
        {
            _awakeTimer?.Dispose();
            // Each call restarts Windows' idle countdown for both the system and the display.
            _awakeTimer = on
                ? new System.Threading.Timer(_ => SetThreadExecutionState(0x1 /* system */ | 0x2 /* display */), null, 0, 30_000)
                : null;
        }
    }

    // ----- pictures -----

    private readonly object _imageLock = new();
    private readonly List<(string Key, byte[] Jpeg)> _imageCache = new();

    public byte[]? CaptureScreen(int maxSide)
    {
        try
        {
            var screen = System.Windows.Forms.Screen.PrimaryScreen;
            if (screen == null) return null;
            var area = screen.Bounds;
            using var full = new Bitmap(area.Width, area.Height);
            using (var g = Graphics.FromImage(full)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);

            var scale = Math.Min(1.0, (double)maxSide / Math.Max(area.Width, area.Height));
            var width = Math.Max(1, (int)Math.Round(area.Width * scale));
            var height = Math.Max(1, (int)Math.Round(area.Height * scale));
            using var small = new Bitmap(width, height);
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.DrawImage(full, 0, 0, width, height);
            }
            var codec = System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders()
                .First(c => c.FormatID == System.Drawing.Imaging.ImageFormat.Jpeg.Guid);
            using var quality = new System.Drawing.Imaging.EncoderParameters(1);
            quality.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 70L);
            using var buffer = new MemoryStream();
            small.Save(buffer, codec, quality);
            return buffer.ToArray();
        }
        catch (Exception)
        {
            return null; // lock screen, a permission prompt, or no desktop at all
        }
    }

    /// <summary>Old tablets choke on camera-sized photos, so they get a smaller JPEG.</summary>
    public byte[]? ShrinkImage(string path, int maxSide)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > PhotoStore.MaxBytes) return null;
            if (info.Extension.Equals(".gif", StringComparison.OrdinalIgnoreCase)) return null; // keep animations
            var key = path + "|" + info.LastWriteTimeUtc.Ticks + "|" + maxSide;
            lock (_imageLock)
            {
                var hit = _imageCache.FindIndex(c => c.Key == key);
                if (hit >= 0) return _imageCache[hit].Jpeg;
            }

            byte[] jpeg;
            using (var source = Image.FromFile(path))
            {
                // Phones store the picture sideways and note the rotation separately.
                const int orientationTag = 0x0112;
                if (source.PropertyIdList.Contains(orientationTag))
                {
                    var flip = (source.GetPropertyItem(orientationTag)?.Value?[0] ?? 1) switch
                    {
                        2 => RotateFlipType.RotateNoneFlipX, 3 => RotateFlipType.Rotate180FlipNone,
                        4 => RotateFlipType.Rotate180FlipX, 5 => RotateFlipType.Rotate90FlipX,
                        6 => RotateFlipType.Rotate90FlipNone, 7 => RotateFlipType.Rotate270FlipX,
                        8 => RotateFlipType.Rotate270FlipNone, _ => RotateFlipType.RotateNoneFlipNone,
                    };
                    if (flip != RotateFlipType.RotateNoneFlipNone) source.RotateFlip(flip);
                }
                var scale = Math.Min(1.0, (double)maxSide / Math.Max(source.Width, source.Height));
                var width = Math.Max(1, (int)Math.Round(source.Width * scale));
                var height = Math.Max(1, (int)Math.Round(source.Height * scale));
                using var small = new Bitmap(width, height);
                using (var g = Graphics.FromImage(small))
                {
                    g.Clear(Color.Black);
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(source, 0, 0, width, height);
                }
                using var buffer = new MemoryStream();
                small.Save(buffer, System.Drawing.Imaging.ImageFormat.Jpeg);
                jpeg = buffer.ToArray();
            }
            lock (_imageLock)
            {
                _imageCache.Add((key, jpeg));
                if (_imageCache.Count > 6) _imageCache.RemoveAt(0);
            }
            return jpeg;
        }
        catch (Exception)
        {
            return null; // not a picture Windows can decode: send the file as it is
        }
    }

    public void ToggleDarkMode()
    {
        const string path = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        using var key = Registry.CurrentUser.CreateSubKey(path);
        var light = key.GetValue("AppsUseLightTheme") is int v ? v != 0 : true;
        var next = light ? 0 : 1;
        key.SetValue("AppsUseLightTheme", next, RegistryValueKind.DWord);
        key.SetValue("SystemUsesLightTheme", next, RegistryValueKind.DWord);
        // Tell running programs to repaint in the new mode.
        SendMessageTimeout(Broadcast, 0x001A /* WM_SETTINGCHANGE */, IntPtr.Zero, "ImmersiveColorSet",
            0x0002 /* SMTO_ABORTIFHUNG */, 200, out _);
    }

    // ----- CPU and memory -----

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);

    // Each FILETIME is one 64-bit count of 100 ns ticks.
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public uint BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    private readonly object _statsLock = new();
    private long _lastIdle, _lastTotal, _lastSampleAt;
    private int _cpu;

    public SystemStats? GetStats()
    {
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref mem)) return null;
        lock (_statsLock)
        {
            // CPU load is the busy share of the time since the previous sample.
            var now = Environment.TickCount64;
            if (now - _lastSampleAt >= 500 && GetSystemTimes(out var idle, out var kernel, out var user))
            {
                var total = kernel + user; // kernel time already includes idle time
                if (_lastTotal != 0 && total > _lastTotal)
                    _cpu = (int)Math.Clamp(Math.Round(100.0 * (1 - (double)(idle - _lastIdle) / (total - _lastTotal))), 0, 100);
                _lastIdle = idle;
                _lastTotal = total;
                _lastSampleAt = now;
            }
            int? battery = null;
            bool? charging = null;
            // Flag 128 = no battery (desktop PC); 255 = unknown.
            if (GetSystemPowerStatus(out var power) && (power.BatteryFlag & 128) == 0 && power.BatteryLifePercent <= 100)
            {
                battery = power.BatteryLifePercent;
                charging = power.ACLineStatus == 1;
            }
            return new SystemStats(_cpu, (int)mem.dwMemoryLoad, battery, charging);
        }
    }
}
