using PadDeck.Core;

namespace PadDeck.WinApp;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "--selftest") return SelfTest(args[1]);
        Run();
        return 0;
    }

    /// <summary>
    /// Used by the build pipeline: touches the real Windows APIs once and writes what
    /// happened to a file (a windowed app has no console). Changes nothing on the PC.
    /// </summary>
    private static int SelfTest(string reportPath)
    {
        var lines = new List<string>();
        var ok = true;
        try
        {
            var sys = new WindowsActions();
            lines.Add("volume=" + (sys.GetVolume()?.ToString() ?? "none"));
            lines.Add("muted=" + (sys.GetMuted()?.ToString() ?? "none"));
            lines.Add("micMuted=" + (sys.GetMicMuted()?.ToString() ?? "none"));
            var inputSize = System.Runtime.InteropServices.Marshal.SizeOf<WindowsActions.INPUT>();
            lines.Add("inputSize=" + inputSize + (Environment.Is64BitProcess ? " (want 40)" : " (want 28)"));
            ok &= inputSize == (Environment.Is64BitProcess ? 40 : 28);
            sys.GetStats();
            Thread.Sleep(600);
            var stats = sys.GetStats();
            lines.Add("stats=" + (stats == null ? "none" : $"cpu {stats.Cpu}% mem {stats.Memory}%"));
            ok &= stats is { Memory: > 0 and <= 100 };
            var playing = sys.GetNowPlaying();
            lines.Add("nowPlaying=" + (playing == null ? "none" : "something"));
            lines.Add("apps=" + sys.ListApps().Count);
            lines.Add("battery=" + (stats?.Battery?.ToString() ?? "none"));
            lines.Add("outputDevices=" + CoreAudio.OutputDevices().Count + " current=" + (sys.GetOutputDevice() ?? "none"));
            sys.SetKeepAwake(true);
            var awake = sys.GetKeepAwake();
            sys.SetKeepAwake(false);
            lines.Add("keepAwake=" + awake + "->" + sys.GetKeepAwake());
            ok &= awake && !sys.GetKeepAwake();
            var picture = Path.Combine(Path.GetTempPath(), "paddeck-selftest-" + Guid.NewGuid().ToString("N") + ".png");
            using (var big = new Bitmap(3000, 2000)) big.Save(picture, System.Drawing.Imaging.ImageFormat.Png);
            var small = sys.ShrinkImage(picture, 1600);
            if (small != null)
            {
                using var check = Image.FromStream(new MemoryStream(small));
                lines.Add($"shrink=3000x2000 -> {check.Width}x{check.Height}, {small.Length} bytes");
                ok &= check.Width == 1600 && check.Height == 1067;
            }
            else
            {
                lines.Add("shrink=failed");
                ok = false;
            }
            File.Delete(picture);

            // A build machine may have no desktop to photograph, so this is reported, not required.
            var shot = sys.CaptureScreen(800);
            if (shot != null)
            {
                using var seen = Image.FromStream(new MemoryStream(shot));
                lines.Add($"screen={seen.Width}x{seen.Height}, {shot.Length} bytes");
                ok &= Math.Max(seen.Width, seen.Height) <= 800;
            }
            else lines.Add("screen=none");

            var dir = Path.Combine(Path.GetTempPath(), "paddeck-selftest-" + Guid.NewGuid().ToString("N"));
            var config = new ConfigStore(Path.Combine(dir, "config.json"));
            var server = Task.Run(() => PadServer.StartAsync(config, new DeviceStore(Path.Combine(dir, "devices.json")),
                new PairingManager(), sys, port: 0)).GetAwaiter().GetResult();
            using (var http = new HttpClient())
            {
                var page = http.GetStringAsync($"http://127.0.0.1:{server.Port}/").GetAwaiter().GetResult();
                var state = http.GetAsync($"http://127.0.0.1:{server.Port}/api/state").GetAwaiter().GetResult();
                lines.Add("page=" + (page.Contains("app.js") ? "ok" : "bad"));
                lines.Add("unpaired-state=" + (int)state.StatusCode);
                ok &= page.Contains("app.js") && (int)state.StatusCode == 401;
                var noKey = http.GetAsync($"http://127.0.0.1:{server.Port}/api/admin/config").GetAwaiter().GetResult();
                var withKey = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{server.Port}/api/admin/config");
                withKey.Headers.Add(PadServer.AdminHeader, server.AdminKey);
                var keyed = http.Send(withKey);
                lines.Add($"editor-without-key={(int)noKey.StatusCode} editor-with-key={(int)keyed.StatusCode}");
                ok &= (int)noKey.StatusCode == 403 && (int)keyed.StatusCode == 200;
            }
            foreach (var lang in new[] { "en", "ko" })
            {
                Lang.Forced = lang;
                using var window = new StatusForm(config, new DeviceStore(Path.Combine(dir, "devices.json")), new PairingManager(), 8765, () => { });
                lines.Add($"statusWindow[{lang}]=" + window.LayoutReport(out var fits, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(reportPath))!, $"statuswindow-{lang}.png")));
                ok &= fits;
            }
            Lang.Forced = null;
            Task.Run(async () => await server.DisposeAsync()).Wait(TimeSpan.FromSeconds(3));
            lines.Add("addresses=" + NetInfo.LocalAddresses().Count);
        }
        catch (Exception ex)
        {
            ok = false;
            lines.Add("exception=" + ex);
        }
        lines.Add(ok ? "RESULT ok" : "RESULT failed");
        File.WriteAllLines(reportPath, lines);
        return ok ? 0 : 1;
    }

    private static void Run()
    {
        using var single = new Mutex(true, @"Local\PadDeck.SingleInstance", out var first);
        if (!first)
        {
            MessageBox.Show(Lang.L("PadDeck이 이미 실행 중입니다. 작업 표시줄 오른쪽 아이콘을 확인하세요.", "PadDeck is already running. Look for its icon in the system tray."), "PadDeck",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();

        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PadDeck");
        var config = new ConfigStore(Path.Combine(dir, "config.json"));
        var devices = new DeviceStore(Path.Combine(dir, "devices.json"));
        var license = new LicenseStore(Path.Combine(dir, "license.txt"));
        var pairing = new PairingManager();

        PadServer server;
        try
        {
            // Started on a worker thread so the UI thread's message loop is never blocked on it.
            server = Task.Run(() => PadServer.StartAsync(config, devices, pairing, new WindowsActions(), config.Current.Port, license: license))
                .GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            MessageBox.Show(Lang.L("서버를 시작하지 못했습니다.", "PadDeck could not start.") + "\n\n" + ex.Message, "PadDeck", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        using var tray = new TrayContext(config, devices, pairing, server, dir);
        Application.Run(tray);
        Task.Run(async () => await server.DisposeAsync()).Wait(TimeSpan.FromSeconds(3));
    }
}
