using System.Runtime.InteropServices;

namespace PadDeck.WinApp;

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
        [PreserveSig] int EnumAudioEndpoints(EDataFlow dataFlow, int stateMask, out IMMDeviceCollection? devices);
        [PreserveSig] int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice? endpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object? instance);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore? store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string? id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice? device);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey { public Guid FormatId; public int PropertyId; }

    // Enough of PROPVARIANT to read a string: 8 header bytes, then a pointer, then padding.
    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant { public ushort Type, R1, R2, R3; public IntPtr Pointer; public IntPtr Extra; }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);

    // Windows has no documented way to change the default device; this is the interface
    // its own sound settings use, unchanged since Windows 7. Only SetDefaultEndpoint is
    // called, the ten slots before it are placeholders that keep the order right.
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    private class PolicyConfigClient { }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat();
        [PreserveSig] int GetDeviceFormat();
        [PreserveSig] int ResetDeviceFormat();
        [PreserveSig] int SetDeviceFormat();
        [PreserveSig] int GetProcessingPeriod();
        [PreserveSig] int SetProcessingPeriod();
        [PreserveSig] int GetShareMode();
        [PreserveSig] int SetShareMode();
        [PreserveSig] int GetPropertyValue();
        [PreserveSig] int SetPropertyValue();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, ERole role);
    }

    private static PropertyKey _friendlyName = new() { FormatId = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), PropertyId = 14 };

    private static string? NameOf(IMMDevice device)
    {
        if (device.OpenPropertyStore(0 /* read */, out var store) != 0 || store == null) return null;
        try
        {
            if (store.GetValue(ref _friendlyName, out var value) != 0) return null;
            try
            {
                return value.Type == 31 /* VT_LPWSTR */ ? Marshal.PtrToStringUni(value.Pointer) : null;
            }
            finally
            {
                PropVariantClear(ref value);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }

    /// <summary>Active output devices as (id, name), in the order Windows lists them.</summary>
    public static List<(string Id, string Name)> OutputDevices()
    {
        var list = new List<(string, string)>();
        object? enumerator = null;
        IMMDeviceCollection? devices = null;
        try
        {
            enumerator = new MMDeviceEnumerator();
            if (((IMMDeviceEnumerator)enumerator).EnumAudioEndpoints(EDataFlow.Render, 1 /* active */, out devices) != 0 || devices == null)
                return list;
            devices.GetCount(out var count);
            for (uint i = 0; i < count; i++)
            {
                if (devices.Item(i, out var device) != 0 || device == null) continue;
                try
                {
                    if (device.GetId(out var id) == 0 && id != null) list.Add((id, NameOf(device) ?? PadDeck.Core.Lang.L("출력 장치", "Output")));
                }
                finally
                {
                    Marshal.ReleaseComObject(device);
                }
            }
        }
        catch (COMException) { }
        finally
        {
            if (devices != null) Marshal.ReleaseComObject(devices);
            if (enumerator != null) Marshal.ReleaseComObject(enumerator);
        }
        return list;
    }

    public static (string Id, string Name)? DefaultOutput()
    {
        object? enumerator = null;
        IMMDevice? device = null;
        try
        {
            enumerator = new MMDeviceEnumerator();
            if (((IMMDeviceEnumerator)enumerator).GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out device) != 0 || device == null)
                return null;
            return device.GetId(out var id) == 0 && id != null ? (id, NameOf(device) ?? PadDeck.Core.Lang.L("출력 장치", "Output")) : null;
        }
        catch (COMException)
        {
            return null;
        }
        finally
        {
            if (device != null) Marshal.ReleaseComObject(device);
            if (enumerator != null) Marshal.ReleaseComObject(enumerator);
        }
    }

    public static void SetDefaultOutput(string deviceId)
    {
        var policy = new PolicyConfigClient();
        try
        {
            var config = (IPolicyConfig)policy;
            foreach (var role in new[] { ERole.Console, ERole.Multimedia, ERole.Communications })
            {
                var hr = config.SetDefaultEndpoint(deviceId, role);
                if (hr != 0) Marshal.ThrowExceptionForHR(hr);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(policy);
        }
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
