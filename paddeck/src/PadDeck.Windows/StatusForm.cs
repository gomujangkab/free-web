using PadDeck.Core;

namespace PadDeck.WinApp;

/// <summary>Shows the address to open on the tablet and the current pairing code.</summary>
internal sealed class StatusForm : Form
{
    private readonly ConfigStore _config;
    private readonly DeviceStore _devices;
    private readonly PairingManager _pairing;
    private readonly int _port;
    private readonly Label _address = new();
    private readonly Label _code = new();
    private readonly Label _expiry = new();
    private readonly Label _note = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };

    public StatusForm(ConfigStore config, DeviceStore devices, PairingManager pairing, int port, Action openEditor)
    {
        _config = config;
        _devices = devices;
        _pairing = pairing;
        _port = port;

        Text = "PadDeck";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(460, 460);
        Font = new Font("Segoe UI", 10f);
        BackColor = Color.White;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(24, 18, 24, 18) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        layout.Controls.Add(Caption("1. Connect the tablet to the same Wi-Fi as this PC and open this address in its browser"));
        _address.AutoSize = true;
        _address.Font = new Font("Consolas", 16f, FontStyle.Bold);
        _address.Margin = new Padding(0, 6, 0, 18);
        layout.Controls.Add(_address);

        layout.Controls.Add(Caption("2. Enter this code on the tablet"));
        _code.AutoSize = true;
        _code.Font = new Font("Consolas", 34f, FontStyle.Bold);
        _code.ForeColor = Color.FromArgb(37, 99, 201);
        _code.Margin = new Padding(0, 2, 0, 0);
        layout.Controls.Add(_code);
        _expiry.AutoSize = true;
        _expiry.ForeColor = Color.DimGray;
        _expiry.Margin = new Padding(0, 0, 0, 16);
        layout.Controls.Add(_expiry);

        var edit = new Button
        {
            Text = "Edit buttons",
            AutoSize = true,
            Padding = new Padding(10, 4, 10, 4),
            Margin = new Padding(0, 0, 0, 16),
        };
        edit.Click += (_, _) => openEditor();
        layout.Controls.Add(edit);

        _note.AutoSize = true;
        _note.MaximumSize = new Size(410, 0);
        _note.ForeColor = Color.DimGray;
        layout.Controls.Add(_note);

        Controls.Add(layout);
        _timer.Tick += (_, _) => Refresh2();
        _timer.Start();
        Refresh2();
    }

    private static Label Caption(string text) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(410, 0),
        Font = new Font("Segoe UI", 10f, FontStyle.Bold),
    };

    private void Refresh2()
    {
        var ips = NetInfo.LocalAddresses();
        _address.Text = ips.Count == 0
            ? "Not connected to a network"
            : string.Join(Environment.NewLine, ips.Take(3).Select(ip => $"http://{ip}:{_port}")
                .Concat(NetInfo.LocalName() is { } name ? new[] { $"http://{name}:{_port}" } : Array.Empty<string>()));

        var (code, expires) = _pairing.Current;
        _code.Text = code[..3] + " " + code[3..];
        var locked = _pairing.LockRemaining;
        var left = expires - DateTimeOffset.UtcNow;
        _expiry.Text = locked > TimeSpan.Zero
            ? $"Too many wrong codes. Pairing is locked for {Math.Ceiling(locked.TotalSeconds)} seconds"
            : $"New code in {Math.Max(0, (int)left.TotalMinutes)} min {Math.Max(0, left.Seconds)} s · a code works once";

        _ = _config.Current; // refreshes LastError after an edit
        _note.Text = _config.LastError != null
            ? "Settings file error (still using the last good settings): " + _config.LastError
            : $"Paired devices: {_devices.Count} · PadDeck keeps running in the system tray after you close this window. " +
              "If Windows Firewall asks on first run, allow access on private networks.";
        _note.ForeColor = _config.LastError != null ? Color.Firebrick : Color.DimGray;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
