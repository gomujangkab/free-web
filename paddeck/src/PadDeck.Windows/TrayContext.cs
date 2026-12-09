using System.Diagnostics;
using System.Drawing.Drawing2D;
using Microsoft.Win32;
using PadDeck.Core;

namespace PadDeck.WinApp;

/// <summary>The notification-area icon and its menu. The app has no main window.</summary>
internal sealed class TrayContext : ApplicationContext
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "PadDeck";

    private readonly ConfigStore _config;
    private readonly DeviceStore _devices;
    private readonly PairingManager _pairing;
    private readonly PadServer _server;
    private readonly string _dataDir;
    private readonly NotifyIcon _icon;
    private readonly Icon _image;
    private ToolStripMenuItem _unpairItem = null!;
    private ToolStripMenuItem _autostartItem = null!;
    private StatusForm? _status;

    public TrayContext(ConfigStore config, DeviceStore devices, PairingManager pairing, PadServer server, string dataDir)
    {
        _config = config;
        _devices = devices;
        _pairing = pairing;
        _server = server;
        _dataDir = dataDir;
        _image = DrawIcon();

        _icon = new NotifyIcon
        {
            Icon = _image,
            Text = "PadDeck",
            ContextMenuStrip = BuildMenu(),
            Visible = true,
        };
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowStatus(); };

        // Nothing paired yet: show the address and code straight away.
        if (_devices.Count == 0) ShowStatus();
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add(Lang.L("연결 정보 / 페어링 코드", "Connection and pairing code"), null, (_, _) => ShowStatus());
        menu.Items.Add(Lang.L("버튼 편집", "Edit buttons"), null, (_, _) => Open(_server.EditorUrl, ""));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Lang.L("설정 파일 직접 열기", "Open the settings file"), null, (_, _) => Open("notepad.exe", "\"" + _config.Path + "\""));
        menu.Items.Add(Lang.L("설정 폴더 열기", "Open the settings folder"), null, (_, _) => Open(_dataDir, ""));
        _unpairItem = new ToolStripMenuItem(Lang.L("페어링된 기기 모두 해제", "Unpair all devices"), null, (_, _) => UnpairAll());
        menu.Items.Add(_unpairItem);
        _autostartItem = new ToolStripMenuItem(Lang.L("Windows 시작 시 자동 실행", "Start with Windows"), null, (_, _) => ToggleAutostart());
        menu.Items.Add(_autostartItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Lang.L("종료", "Quit"), null, (_, _) => ExitThread());
        menu.Opening += (_, _) =>
        {
            _unpairItem.Text = Lang.L($"페어링된 기기 모두 해제 ({_devices.Count}대)", $"Unpair all devices ({_devices.Count})");
            _unpairItem.Enabled = _devices.Count > 0;
            _autostartItem.Checked = IsAutostart();
        };
        return menu;
    }

    /// <summary>The language was changed in the status window: say everything again in the new one.</summary>
    private void LanguageChanged()
    {
        var old = _icon.ContextMenuStrip;
        _icon.ContextMenuStrip = BuildMenu();
        old?.Dispose();
        var at = _status is { IsDisposed: false } ? _status.Location : (Point?)null;
        _status?.Close();
        _status = null;
        ShowStatus();
        if (at != null && _status != null) _status.Location = at.Value;
    }

    private void ShowStatus()
    {
        if (_status == null || _status.IsDisposed)
        {
            _status = new StatusForm(_config, _devices, _pairing, _server.Port, () => Open(_server.EditorUrl, ""), LanguageChanged) { Icon = _image };
            _status.Show();
        }
        if (_status.WindowState == FormWindowState.Minimized) _status.WindowState = FormWindowState.Normal;
        _status.Activate();
    }

    private void UnpairAll()
    {
        var answer = MessageBox.Show(
            Lang.L($"페어링된 기기 {_devices.Count}대를 모두 해제할까요?\n다시 쓰려면 코드를 새로 입력해야 합니다.", $"Unpair all {_devices.Count} devices?\nEach one will need a new code to connect again."),
            "PadDeck", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
        if (answer == DialogResult.OK) _devices.Clear();
    }

    private static bool IsAutostart()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(RunValue) != null;
    }

    private static void ToggleAutostart()
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (key.GetValue(RunValue) != null) key.DeleteValue(RunValue, false);
        else if (Environment.ProcessPath is { } exe) key.SetValue(RunValue, "\"" + exe + "\"");
    }

    private static void Open(string file, string args)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo { FileName = file, Arguments = args, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "PadDeck", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static Icon DrawIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var back = new SolidBrush(Color.FromArgb(34, 42, 53));
            g.FillRectangle(back, 1, 1, 30, 30);
            using var blue = new SolidBrush(Color.FromArgb(59, 130, 246));
            using var light = new SolidBrush(Color.FromArgb(238, 242, 246));
            g.FillRectangle(blue, 5, 5, 10, 10);
            g.FillRectangle(light, 17, 5, 10, 10);
            g.FillRectangle(light, 5, 17, 10, 10);
            g.FillRectangle(light, 17, 17, 10, 10);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    protected override void ExitThreadCore()
    {
        _icon.Visible = false;
        _status?.Close();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _icon.Dispose();
            _image.Dispose();
        }
        base.Dispose(disposing);
    }
}
