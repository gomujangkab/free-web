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

    private readonly TableLayoutPanel _layout;

    /// <param name="languageChanged">Called after the language was changed here, so the caller can rebuild this window and its menu.</param>
    public StatusForm(ConfigStore config, DeviceStore devices, PairingManager pairing, int port, Action openEditor, Action? languageChanged = null)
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
        // The window grows to fit its contents: the number of addresses and the length of the text vary.
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Segoe UI", 10f);
        BackColor = Color.White;

        var layout = _layout = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(460, 0),
            ColumnCount = 1,
            Padding = new Padding(24, 18, 24, 18),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        layout.Controls.Add(Caption(Lang.L("1. 태블릿을 PC와 같은 Wi-Fi에 연결하고, 브라우저에서 이 주소를 여세요", "1. Connect the tablet to the same Wi-Fi as this PC and open this address in its browser")));
        _address.AutoSize = true;
        _address.Font = new Font("Consolas", 16f, FontStyle.Bold);
        _address.Margin = new Padding(0, 6, 0, 18);
        layout.Controls.Add(_address);

        layout.Controls.Add(Caption(Lang.L("2. 태블릿에 이 코드를 입력하세요", "2. Enter this code on the tablet")));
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
            Text = Lang.L("버튼 편집 열기", "Edit buttons"),
            AutoSize = true,
            Padding = new Padding(10, 4, 10, 4),
            Margin = new Padding(0, 0, 0, 16),
        };
        edit.Click += (_, _) => openEditor();
        layout.Controls.Add(edit);

        _note.AutoSize = true;
        _note.MaximumSize = new Size(410, 0);
        _note.ForeColor = Color.DimGray;
        _note.Margin = new Padding(0, 0, 0, 14);
        layout.Controls.Add(_note);

        // Both names are shown in both languages so the switch can be found from either.
        var languages = new[] { "en", "ko", "auto" };
        var language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, Margin = new Padding(8, 0, 0, 0) };
        language.Items.AddRange(new object[] { "English", "한국어", Lang.L("자동 (Windows 언어)", "Automatic (Windows language)") });
        language.SelectedIndex = Math.Max(0, Array.IndexOf(languages, _config.Current.Language));
        language.SelectedIndexChanged += (_, _) =>
        {
            var chosen = languages[language.SelectedIndex];
            var current = _config.Current;
            if (current.Language == chosen) return;
            try
            {
                current.Language = chosen;
                _config.Save(current);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "PadDeck", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (languageChanged != null) BeginInvoke(languageChanged);
        };
        var languageRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };
        languageRow.Controls.Add(new Label { Text = "Language / 언어", AutoSize = true, Margin = new Padding(0, 6, 0, 0) });
        languageRow.Controls.Add(language);
        layout.Controls.Add(languageRow);

        Controls.Add(layout);
        _timer.Tick += (_, _) => Refresh2();
        _timer.Start();
        Refresh2();
    }

    /// <summary>For the build self-test: is every part of the window inside it?</summary>
    internal string LayoutReport(out bool fits)
    {
        _ = Handle;
        PerformLayout();
        fits = _layout.Right <= ClientSize.Width && _layout.Bottom <= ClientSize.Height;
        foreach (Control c in _layout.Controls)
            fits &= c.Left >= 0 && c.Top >= 0 && c.Right <= _layout.ClientSize.Width && c.Bottom <= _layout.ClientSize.Height;
        return $"{ClientSize.Width}x{ClientSize.Height} " + (fits ? "fits" : "CLIPPED");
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
            ? Lang.L("네트워크에 연결되어 있지 않습니다", "Not connected to a network")
            : string.Join(Environment.NewLine, ips.Take(3).Select(ip => $"http://{ip}:{_port}")
                .Concat(NetInfo.LocalName() is { } name ? new[] { $"http://{name}:{_port}" } : Array.Empty<string>()));

        var (code, expires) = _pairing.Current;
        _code.Text = code[..3] + " " + code[3..];
        var locked = _pairing.LockRemaining;
        var left = expires - DateTimeOffset.UtcNow;
        _expiry.Text = locked > TimeSpan.Zero
            ? Lang.L($"잘못된 입력이 많아 {Math.Ceiling(locked.TotalSeconds)}초 동안 페어링이 잠겼습니다", $"Too many wrong codes. Pairing is locked for {Math.Ceiling(locked.TotalSeconds)} seconds")
            : Lang.L($"{Math.Max(0, (int)left.TotalMinutes)}분 {Math.Max(0, left.Seconds)}초 뒤 새 코드로 바뀝니다 · 한 번 쓰면 바로 바뀝니다", $"New code in {Math.Max(0, (int)left.TotalMinutes)} min {Math.Max(0, left.Seconds)} s · a code works once");

        _ = _config.Current; // refreshes LastError after an edit
        _note.Text = _config.LastError != null
            ? Lang.L("설정 파일 오류 (이전 설정으로 동작 중): ", "Settings file error (still using the last good settings): ") + _config.LastError
            : Lang.L($"페어링된 기기 {_devices.Count}대 · 이 창을 닫아도 PadDeck은 작업 표시줄 아이콘으로 계속 실행됩니다. 처음 실행 때 Windows 방화벽 창이 뜨면 '개인 네트워크'를 허용해 주세요.",
                $"Paired devices: {_devices.Count} · PadDeck keeps running in the system tray after you close this window. If Windows Firewall asks on first run, allow access on private networks.");
        _note.ForeColor = _config.LastError != null ? Color.Firebrick : Color.DimGray;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
