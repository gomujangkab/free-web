using System.Drawing.Drawing2D;
using PadDeck.Core;

namespace PadDeck.WinApp;

/// <summary>
/// Shows the address to open on the tablet and the current pairing code.
/// The window draws its own contents and works out its own height, so its shape does not depend
/// on how many addresses the PC has or how long the text is in the chosen language.
/// </summary>
internal sealed class StatusForm : Form
{
    // Sizes are in 96-dpi pixels and scaled by Px().
    private const int FullWidth = 540, Side = 30, Indent = 70, RowHeight = 38;

    private static readonly Color Ink = Color.FromArgb(17, 24, 39);
    private static readonly Color Dim = Color.FromArgb(107, 114, 128);
    private static readonly Color Blue = Color.FromArgb(37, 99, 235);
    private static readonly Color Header = Color.FromArgb(15, 23, 42);

    private readonly ConfigStore _config;
    private readonly DeviceStore _devices;
    private readonly PairingManager _pairing;
    private readonly int _port;
    private readonly Button _edit;
    private readonly ComboBox _language;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };

    private readonly Font _title = new("Segoe UI", 15f, FontStyle.Bold);
    private readonly Font _step = new("Segoe UI", 10.5f, FontStyle.Bold);
    private readonly Font _small = new("Segoe UI", 9f);
    private readonly Font _mono = new("Consolas", 17f, FontStyle.Bold);
    private readonly Font _codeFont = new("Consolas", 30f, FontStyle.Bold);

    private List<string> _addresses = new();
    private string _code = "", _expiry = "", _note = "";
    private bool _locked, _noteIsError;
    private int _contentHeight;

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
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Segoe UI", 10f);
        BackColor = Color.White;
        DoubleBuffered = true;

        _edit = new Button
        {
            Text = Lang.L("버튼 편집 열기", "Edit buttons"),
            FlatStyle = FlatStyle.Flat,
            BackColor = Blue,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        _edit.FlatAppearance.BorderSize = 0;
        _edit.Click += (_, _) => openEditor();
        Controls.Add(_edit);

        var languages = new[] { "en", "ko", "auto" };
        _language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        _language.Items.AddRange(new object[] { "English", "한국어", Lang.L("자동 (Windows 언어)", "Automatic (Windows)") });
        _language.SelectedIndex = Math.Max(0, Array.IndexOf(languages, _config.Current.Language));
        _language.SelectedIndexChanged += (_, _) =>
        {
            var chosen = languages[_language.SelectedIndex];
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
        Controls.Add(_language);

        _timer.Tick += (_, _) => Refresh2();
        _timer.Start();
        Refresh2();
    }

    private int Px(float value) => (int)Math.Round(value * DeviceDpi / 96f);

    private void Refresh2()
    {
        var ips = NetInfo.LocalAddresses();
        _addresses = ips.Take(3).Select(ip => $"http://{ip}:{_port}")
            .Concat(NetInfo.LocalName() is { } name ? new[] { $"http://{name}:{_port}" } : Array.Empty<string>()).ToList();

        var (code, expires) = _pairing.Current;
        _code = code[..3] + " " + code[3..];
        var locked = _pairing.LockRemaining;
        var left = expires - DateTimeOffset.UtcNow;
        _locked = locked > TimeSpan.Zero;
        _expiry = _locked
            ? Lang.L($"잘못된 입력이 많아 {Math.Ceiling(locked.TotalSeconds)}초 동안 페어링이 잠겼습니다", $"Too many wrong codes. Pairing is locked for {Math.Ceiling(locked.TotalSeconds)} seconds")
            : Lang.L($"{Math.Max(0, (int)left.TotalMinutes)}분 {Math.Max(0, left.Seconds)}초 뒤 새 코드로 바뀝니다 · 한 번 쓰면 바로 바뀝니다", $"New code in {Math.Max(0, (int)left.TotalMinutes)} min {Math.Max(0, left.Seconds)} s · each code works once");

        _ = _config.Current; // refreshes LastError after an edit
        _noteIsError = _config.LastError != null;
        _note = _noteIsError
            ? Lang.L("설정 파일 오류 (이전 설정으로 동작 중): ", "Settings file error (still using the last good settings): ") + _config.LastError
            : Lang.L($"페어링된 기기 {_devices.Count}대 · 이 창을 닫아도 PadDeck은 작업 표시줄 아이콘으로 계속 실행됩니다. 처음 실행 때 Windows 방화벽 창이 뜨면 '개인 네트워크'를 허용해 주세요.",
                $"Paired devices: {_devices.Count} · PadDeck keeps running in the system tray after you close this window. If Windows Firewall asks on first run, allow access on private networks.");
        Relayout();
    }

    /// <summary>Measures the contents, sizes the window to them and puts the two real controls in their row.</summary>
    private void Relayout()
    {
        int rowTop;
        using (var g = CreateGraphics()) _contentHeight = Render(g, draw: false, out rowTop);
        var size = new Size(Px(FullWidth), _contentHeight);
        if (ClientSize != size) ClientSize = size;

        var row = Px(RowHeight);
        // Measured from the text, not GetPreferredSize: a Button's preferred size is never smaller than
        // its current size, so adding the padding to it made the button wider on every refresh.
        var editText = TextRenderer.MeasureText(_edit.Text, _edit.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        var editWidth = Math.Max(Px(170), editText.Width + Px(36));
        _edit.SetBounds(Px(Side), rowTop, editWidth, row);
        var comboWidth = Px(180);
        _language.SetBounds(size.Width - Px(Side) - comboWidth, rowTop + (row - _language.Height) / 2, comboWidth, _language.Height);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Render(e.Graphics, draw: true, out _);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        Relayout();
    }

    /// <summary>One pass that either measures or paints, so the two can never disagree. Returns the height used.</summary>
    private int Render(Graphics g, bool draw, out int rowTop)
    {
        int width = Px(FullWidth), side = Px(Side), textLeft = Px(Indent), textWidth = width - textLeft - side;

        // Header band with the mark and the name.
        var headerHeight = Px(84);
        if (draw)
        {
            using var band = new SolidBrush(Header);
            g.FillRectangle(band, 0, 0, width, headerHeight);
            using var grey = new SolidBrush(Color.FromArgb(51, 65, 85));
            using var blue = new SolidBrush(Color.FromArgb(59, 130, 246));
            int cell = Px(15), gap = Px(4), mx = side, my = (headerHeight - cell * 2 - gap) / 2;
            for (var i = 0; i < 4; i++)
                Round(g, i == 1 ? blue : grey, new Rectangle(mx + (i % 2) * (cell + gap), my + (i / 2) * (cell + gap), cell, cell), Px(4));
        }
        Write(g, draw, "PadDeck", _title, Color.White, textLeft, Px(17), textWidth);
        Write(g, draw, Lang.L("태블릿을 PC 버튼판으로", "Your tablet as a button pad for this PC"), _small, Color.FromArgb(148, 163, 184), textLeft, Px(49), textWidth);

        var y = headerHeight + Px(26);

        // Step 1: the address.
        Badge(g, draw, "1", side, y);
        y += Math.Max(Px(26), Write(g, draw, Lang.L("태블릿을 PC와 같은 Wi-Fi에 연결하고, 브라우저에서 이 주소를 여세요",
            "Connect the tablet to the same Wi-Fi as this PC, then open this address in its browser"), _step, Ink, textLeft, y + Px(3), textWidth) + Px(3)) + Px(10);
        if (_addresses.Count == 0)
            y += Write(g, draw, Lang.L("네트워크에 연결되어 있지 않습니다", "Not connected to a network"), _step, Color.Firebrick, textLeft, y, textWidth);
        else
        {
            y += Write(g, draw, _addresses[0], _mono, Blue, textLeft, y, textWidth) + Px(6);
            if (_addresses.Count > 1)
                y += Write(g, draw, Lang.L("안 열리면 이 주소로: ", "If that does not open, try: ") + Environment.NewLine + string.Join(Environment.NewLine, _addresses.Skip(1)),
                    _small, Dim, textLeft, y, textWidth);
        }
        y += Px(26);

        // Step 2: the code, in its own box.
        Badge(g, draw, "2", side, y);
        y += Math.Max(Px(26), Write(g, draw, Lang.L("태블릿에 이 코드를 입력하세요", "Enter this code on the tablet"), _step, Ink, textLeft, y + Px(3), textWidth) + Px(3)) + Px(12);
        var box = new Rectangle(textLeft, y, textWidth, Px(88));
        if (draw)
        {
            using var fill = new SolidBrush(Color.FromArgb(239, 246, 255));
            Round(g, fill, box, Px(12));
            TextRenderer.DrawText(g, _code, _codeFont, box, Blue,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
        y += box.Height + Px(8);
        y += Write(g, draw, _expiry, _small, _locked ? Color.Firebrick : Dim, textLeft, y, textWidth) + Px(24);

        // The row with the editor button and the language choice.
        if (draw)
        {
            using var line = new Pen(Color.FromArgb(229, 231, 235));
            g.DrawLine(line, side, y, width - side, y);
        }
        y += Px(20);
        rowTop = y;
        var row = Px(RowHeight);
        var label = "Language / 언어";
        var labelSize = TextRenderer.MeasureText(g, label, _small, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        if (draw)
            TextRenderer.DrawText(g, label, _small, new Point(width - side - Px(180) - Px(10) - labelSize.Width, y + (row - labelSize.Height) / 2), Dim,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        y += row + Px(18);

        y += Write(g, draw, _note, _small, _noteIsError ? Color.Firebrick : Dim, side, y, width - side * 2) + Px(24);
        return y;
    }

    /// <summary>Wrapped text; returns its height whether or not it is drawn.</summary>
    private static int Write(Graphics g, bool draw, string text, Font font, Color color, int x, int y, int width)
    {
        const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        var size = TextRenderer.MeasureText(g, text, font, new Size(width, int.MaxValue), flags);
        if (draw) TextRenderer.DrawText(g, text, font, new Rectangle(x, y, width, size.Height), color, flags);
        return size.Height;
    }

    private void Badge(Graphics g, bool draw, string number, int x, int y)
    {
        if (!draw) return;
        var circle = new Rectangle(x, y, Px(26), Px(26));
        using var fill = new SolidBrush(Blue);
        g.FillEllipse(fill, circle);
        TextRenderer.DrawText(g, number, _step, circle, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }

    private static void Round(Graphics g, Brush brush, Rectangle r, int radius)
    {
        var d = radius * 2;
        using var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        g.FillPath(brush, path);
    }

    /// <summary>For the build self-test: the size the window gave itself, whether everything is inside it, and a picture of it.</summary>
    internal string LayoutReport(out bool fits, string? picturePath = null)
    {
        _ = Handle;
        Relayout();
        // The window lays itself out again every second, so a second and third pass must change nothing.
        var first = (_edit.Bounds, _language.Bounds, ClientSize);
        for (var i = 0; i < 3; i++) Refresh2();
        var stable = first == (_edit.Bounds, _language.Bounds, ClientSize);
        fits = stable && ClientSize.Width == Px(FullWidth) && ClientSize.Height == _contentHeight
            && ClientRectangle.Contains(_edit.Bounds) && ClientRectangle.Contains(_language.Bounds)
            && !_edit.Bounds.IntersectsWith(_language.Bounds);
        if (picturePath != null)
        {
            try
            {
                using var picture = new Bitmap(ClientSize.Width, ClientSize.Height);
                using (var g = Graphics.FromImage(picture))
                {
                    g.Clear(BackColor);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Render(g, draw: true, out _);
                }
                _edit.DrawToBitmap(picture, _edit.Bounds);
                _language.DrawToBitmap(picture, _language.Bounds);
                picture.Save(picturePath, System.Drawing.Imaging.ImageFormat.Png);
            }
            catch (Exception ex)
            {
                return $"{ClientSize.Width}x{ClientSize.Height} picture failed: {ex.Message}";
            }
        }
        return $"{ClientSize.Width}x{ClientSize.Height} " + (fits ? "fits" : stable ? "CLIPPED" : "CHANGES ON REFRESH");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _title.Dispose();
            _step.Dispose();
            _small.Dispose();
            _mono.Dispose();
            _codeFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
