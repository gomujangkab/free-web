using System.Runtime.InteropServices;

namespace PadDeck.Windows;

/// <summary>Minimal Windows Core Audio interop: master volume and mute of the default devices.</summary>
internal static class CoreAudio
{
    internal enum EDataFlow { Render = 0, Capture = 1 }
    internal enum ERole { Console = 0, Multimedia = 1, Communications = 2 }

    private const int ClsCtxAll = 23;
    private static Guid _noContext = Guid.Empty;

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator { }

    // Method order must match the COM vtable exactly; unused slots are kept as placeholders.
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(EDataFlow dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice? endpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object? instance);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    /// <summary>Runs <paramref name="use"/> on the default endpoint; returns default if there is none.</summary>
    private static T? With<T>(EDataFlow flow, ERole role, Func<IAudioEndpointVolume, T?> use)
    {
        object? enumerator = null, endpoint = null;
        IMMDevice? device = null;
        try
        {
            enumerator = new MMDeviceEnumerator();
            if (((IMMDeviceEnumerator)enumerator).GetDefaultAudioEndpoint(flow, role, out device) != 0 || device == null)
                return default;
            var iid = typeof(IAudioEndpointVolume).GUID;
            if (device.Activate(ref iid, ClsCtxAll, IntPtr.Zero, out endpoint) != 0 || endpoint == null)
                return default;
            return use((IAudioEndpointVolume)endpoint);
        }
        catch (COMException)
        {
            return default;
        }
        finally
        {
            if (endpoint != null) Marshal.ReleaseComObject(endpoint);
            if (device != null) Marshal.ReleaseComObject(device);
            if (enumerator != null) Marshal.ReleaseComObject(enumerator);
        }
    }

    public static int? GetVolume(EDataFlow flow, ERole role) =>
        With<int?>(flow, role, v => v.GetMasterVolumeLevelScalar(out var level) == 0 ? (int)Math.Round(level * 100) : null);

    public static void SetVolume(EDataFlow flow, ERole role, int percent) =>
        With<object>(flow, role, v => { v.SetMasterVolumeLevelScalar(Math.Clamp(percent, 0, 100) / 100f, ref _noContext); return null; });

    public static bool? GetMute(EDataFlow flow, ERole role) =>
        With<bool?>(flow, role, v => v.GetMute(out var mute) == 0 ? mute : null);

    public static void SetMute(EDataFlow flow, ERole role, bool mute) =>
        With<object>(flow, role, v => { v.SetMute(mute, ref _noContext); return null; });
}
