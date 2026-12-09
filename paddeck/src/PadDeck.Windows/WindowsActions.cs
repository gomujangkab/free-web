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
            throw new InvalidOperationException("키 입력을 보낼 수 없습니다 (관리자 권한으로 실행된 창에는 입력이 막힙니다).");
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
            return new SystemStats(_cpu, (int)mem.dwMemoryLoad);
        }
    }
}
