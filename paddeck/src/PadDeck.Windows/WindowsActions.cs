using System.Diagnostics;
using System.Runtime.InteropServices;
using PadDeck.Core;
using static PadDeck.Windows.CoreAudio;

namespace PadDeck.Windows;

internal sealed class WindowsActions : ISystemActions
{
    private const byte VkMediaNext = 0xB0, VkMediaPrev = 0xB1, VkMediaPlayPause = 0xB3;
    private const uint KeyUp = 0x0002;

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockWorkStation();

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

    public void Launch(string target, string? args)
    {
        using var _ = Process.Start(new ProcessStartInfo
        {
            FileName = Environment.ExpandEnvironmentVariables(target),
            Arguments = args ?? "",
            UseShellExecute = true,
        });
    }

    public void LockScreen()
    {
        if (!LockWorkStation()) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }
}
