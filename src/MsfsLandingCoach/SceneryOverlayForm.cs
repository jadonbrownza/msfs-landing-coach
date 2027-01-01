using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace MsfsLandingCoach;

internal sealed class SceneryOverlayForm : Form
{
    private const int WsExLayered = 0x00080000;
    private const int UlwAlpha = 0x00000002;
    private const byte AcSrcOver = 0x00;
    private const byte AcSrcAlpha = 0x01;
    private static readonly IntPtr HwndTopMost = new(-1);
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;

    private readonly System.Windows.Forms.Timer _anim = new() { Interval = 16 };
    private readonly Image? _icon;
    private readonly Image? _logo;
    private string _text = "Loading scenery";
    private string? _keys;
    private bool _canFly;
    private bool _loading = true;
    private bool _hoverFly;
    private bool _hoverCredit;
    private float _spin;
    private Rectangle _cardRect;
    private Rectangle _flyRect;
    private Rectangle _creditRect;

    public event Action? StartFlying;
    public event Action? OpenSite;

    public SceneryOverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black;
        DoubleBuffered = true;
        _icon = LoadImage("app-icon.png");
        _logo = LoadImage("brownkapitaal-logo.png");
        _anim.Tick += (_, _) =>
        {
            _spin = (_spin + 8f) % 360f;
            RenderLayer();
        };
        MouseMove += OnOverlayMouseMove;
        MouseLeave += (_, _) => SetHover(false, false);
        MouseClick += OnOverlayMouseClick;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000;
            cp.ExStyle |= 0x00000008;
            cp.ExStyle |= WsExLayered;
            return cp;
        }
    }

    public void ShowOverSim(string text, bool canFly, bool loading = true, string? keys = null)
    {
        ApplyState(text, canFly, loading, keys);
        if (SimWindow.TryGetBounds(out var bounds)) Bounds = bounds;
        else if (!Visible) return;
        if (!IsHandleCreated) CreateHandle();
        var firstShow = !Visible;
        if (firstShow) Show();
        RenderLayer();
        SyncAnimation();
        KeepAboveSim();
        if (firstShow) SimWindow.Focus();
        KeepAboveSim();
    }

    private void KeepAboveSim()
    {
        if (!IsHandleCreated) return;
        TopMost = true;
        SetWindowPos(Handle, HwndTopMost, Left, Top, Width, Height, SwpNoActivate | SwpShowWindow);
    }

    public void HideOverlay()
    {
        _anim.Stop();
        if (Visible) Hide();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Visible) RenderLayer();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _anim.Dispose();
            _icon?.Dispose();
            _logo?.Dispose();
        }
        base.Dispose(disposing);
    }

    private void ApplyState(string text, bool canFly, bool loading, string? keys)
    {
        _text = string.IsNullOrWhiteSpace(text)
            ? (loading ? "Loading scenery" : "Press your unpause button to start flying")
            : text;
        _canFly = canFly;
        _loading = loading;
        _keys = keys;
        if (!_canFly) _hoverFly = false;
        Cursor = _hoverCredit || _hoverFly ? Cursors.Hand : Cursors.Default;
    }

    private void SyncAnimation()
    {
        if (_loading && Visible) _anim.Start();
        else _anim.Stop();
    }

    private void OnOverlayMouseMove(object? sender, MouseEventArgs e)
    {
        SetHover(_canFly && _flyRect.Contains(e.Location), _creditRect.Contains(e.Location));
    }

    private void OnOverlayMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (_creditRect.Contains(e.Location))
        {
            OpenSite?.Invoke();
            return;
        }
        if (_canFly && _flyRect.Contains(e.Location))
            StartFlying?.Invoke();
    }

    private void SetHover(bool fly, bool credit)
    {
        if (_hoverFly == fly && _hoverCredit == credit) return;
        _hoverFly = fly;
        _hoverCredit = credit;
        Cursor = fly || credit ? Cursors.Hand : Cursors.Default;
        RenderLayer();
    }

    private void RenderLayer()
    {
        if (!IsHandleCreated || Width <= 0 || Height <= 0) return;

        using var bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);
            using (var scrim = new SolidBrush(Color.FromArgb(176, 8, 12, 16)))
                g.FillRectangle(scrim, ClientRectangle);
            DrawCard(g);
        }

        var screenDc = GetDC(IntPtr.Zero);
        var memDc = CreateCompatibleDC(screenDc);
        var hBitmap = IntPtr.Zero;
        var oldBitmap = IntPtr.Zero;
        try
        {
            hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
            oldBitmap = SelectObject(memDc, hBitmap);
            var size = new Size(Width, Height);
            var pointSource = new Point(0, 0);
            var pointDest = new Point(Left, Top);
            var blend = new BlendFunction
            {
                BlendOp = AcSrcOver,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = AcSrcAlpha
            };
            UpdateLayeredWindow(Handle, screenDc, ref pointDest, ref size, memDc, ref pointSource, 0, ref blend, UlwAlpha);
        }
        finally
        {
            if (hBitmap != IntPtr.Zero)
            {
                SelectObject(memDc, oldBitmap);
                DeleteObject(hBitmap);
            }
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private void DrawCard(Graphics g)
    {
        var cardWidth = Math.Min(440, Math.Max(320, Width - 48));
        var cardHeight = (_loading ? (_canFly ? 292 : 236) : (_canFly ? 318 : 248)) + 40;
        _cardRect = new Rectangle(
            Math.Max(16, (Width - cardWidth) / 2),
            Math.Max(16, (Height - cardHeight) / 2),
            cardWidth,
            cardHeight);

        DrawShadow(g, _cardRect, 22);
        using (var path = RoundRect(_cardRect, 22))
        using (var fill = new SolidBrush(Color.FromArgb(23, 29, 37)))
        using (var border = new Pen(Color.FromArgb(42, 52, 64), 1.4f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        var accent = new Rectangle(_cardRect.X + 28, _cardRect.Y, _cardRect.Width - 56, 3);
        using (var accentBrush = new SolidBrush(Color.FromArgb(215, 164, 65)))
            g.FillRectangle(accentBrush, accent);

        var y = _cardRect.Y + 26;
        DrawBrand(g, ref y);

        if (_loading) DrawLoading(g, ref y);
        else DrawReady(g, ref y);

        if (_canFly) DrawFlyButton(g);
        else _flyRect = Rectangle.Empty;
        DrawCredit(g);
    }

    private void DrawBrand(Graphics g, ref int y)
    {
        const int iconSize = 36;
        using var kickerFont = new Font("Segoe UI", 9f, FontStyle.Bold);
        using var kickerBrush = new SolidBrush(Color.FromArgb(147, 160, 173));
        var label = "LANDING COACH";
        var labelSize = g.MeasureString(label, kickerFont);
        var brandWidth = (_icon == null ? 0 : iconSize + 12) + labelSize.Width;
        var brandX = _cardRect.X + (_cardRect.Width - brandWidth) / 2;
        if (_icon != null)
        {
            var iconRect = new Rectangle((int)Math.Round(brandX), y, iconSize, iconSize);
            using var clip = RoundRect(iconRect, 10);
            g.SetClip(clip);
            g.DrawImage(_icon, iconRect);
            g.ResetClip();
            brandX = iconRect.Right + 12;
        }
        g.DrawString(label, kickerFont, kickerBrush, brandX, y + 9);
        y += iconSize + 22;
    }

    private void DrawLoading(Graphics g, ref int y)
    {
        var spinner = new Rectangle(_cardRect.X + (_cardRect.Width - 42) / 2, y, 42, 42);
        using (var track = new Pen(Color.FromArgb(42, 52, 64), 3.4f))
        using (var head = new Pen(Color.FromArgb(215, 164, 65), 3.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawEllipse(track, spinner);
            g.DrawArc(head, spinner, _spin, 86);
        }
        y += 58;

        DrawCentered(g, LoadingTitle(), 18f, FontStyle.Bold, Color.FromArgb(231, 237, 242), y);
        y += 32;
        var detail = LoadingDetail();
        if (!string.IsNullOrWhiteSpace(detail))
            DrawCentered(g, detail, 11f, FontStyle.Regular, Color.FromArgb(147, 160, 173), y);
    }

    private void DrawReady(Graphics g, ref int y)
    {
        DrawCentered(g, "Ready to fly", 22f, FontStyle.Bold, Color.FromArgb(231, 237, 242), y);
        y += 40;

        var chips = KeyChips();
        if (chips.Count > 0)
        {
            DrawKeyRow(g, chips, y);
            y += 58;
        }

        DrawCentered(g, ReadyHint(), 11.5f, FontStyle.Regular, Color.FromArgb(147, 160, 173), y);
    }

    private void DrawFlyButton(Graphics g)
    {
        _flyRect = new Rectangle(_cardRect.X + 28, _cardRect.Bottom - 110, _cardRect.Width - 56, 44);
        var fill = _hoverFly ? Color.FromArgb(232, 184, 86) : Color.FromArgb(215, 164, 65);
        using var path = RoundRect(_flyRect, 12);
        using var brush = new SolidBrush(fill);
        using var textBrush = new SolidBrush(Color.FromArgb(26, 20, 8));
        using var font = new Font("Segoe UI", 12f, FontStyle.Bold);
        g.FillPath(brush, path);
        var size = g.MeasureString("Start flying", font);
        g.DrawString("Start flying", font, textBrush, _flyRect.X + (_flyRect.Width - size.Width) / 2, _flyRect.Y + (_flyRect.Height - size.Height) / 2);
    }

    private void DrawKeyRow(Graphics g, List<string> chips, int y)
    {
        using var font = new Font("Segoe UI", 13f, FontStyle.Bold);
        var widths = chips.Select(chip => Math.Max(52, (int)Math.Ceiling(g.MeasureString(chip, font).Width) + 28)).ToList();
        var gap = 10;
        var total = widths.Sum() + gap * (chips.Count - 1);
        var x = _cardRect.X + (_cardRect.Width - total) / 2;
        for (var i = 0; i < chips.Count; i++)
        {
            var rect = new Rectangle(x, y, widths[i], 46);
            using var path = RoundRect(rect, 10);
            using var fill = new SolidBrush(Color.FromArgb(15, 20, 27));
            using var border = new Pen(Color.FromArgb(215, 164, 65), 1.6f);
            using var textBrush = new SolidBrush(Color.FromArgb(231, 237, 242));
            g.FillPath(fill, path);
            g.DrawPath(border, path);
            var size = g.MeasureString(chips[i], font);
            g.DrawString(chips[i], font, textBrush, rect.X + (rect.Width - size.Width) / 2, rect.Y + (rect.Height - size.Height) / 2);
            x += widths[i] + gap;
        }
    }

    private void DrawCredit(Graphics g)
    {
        const string label = "Written by BROWNKAPITAAL.COM developers";
        const int logoSize = 18;
        using var font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
        var textSize = g.MeasureString(label, font);
        var width = (_logo == null ? 0 : logoSize + 6) + textSize.Width;
        var x = _cardRect.X + (_cardRect.Width - width) / 2;
        var y = _cardRect.Bottom - 32;
        _creditRect = new Rectangle((int)Math.Floor(x) - 4, y - 2, (int)Math.Ceiling(width) + 8, 24);
        if (_logo != null)
        {
            g.DrawImage(_logo, new Rectangle((int)Math.Round(x), y, logoSize, logoSize));
            x += logoSize + 6;
        }
        using var brush = new SolidBrush(_hoverCredit ? Color.FromArgb(231, 237, 242) : Color.FromArgb(147, 160, 173));
        g.DrawString(label, font, brush, x, y + 1);
    }

    private void DrawCentered(Graphics g, string text, float size, FontStyle style, Color color, int y)
    {
        using var font = new Font("Segoe UI", size, style);
        using var brush = new SolidBrush(color);
        var measured = g.MeasureString(text, font);
        g.DrawString(text, font, brush, _cardRect.X + (_cardRect.Width - measured.Width) / 2, y);
    }

    private string LoadingTitle()
    {
        if (_text.StartsWith("Loading scenery", StringComparison.OrdinalIgnoreCase)) return "Loading scenery";
        return string.IsNullOrWhiteSpace(_text) ? "Loading scenery" : _text;
    }

    private string LoadingDetail()
    {
        const string prefix = "Loading scenery at ";
        if (_text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return _text[prefix.Length..];
        return _canFly ? "You can start flying when the aircraft is in view." : "Hold on while the airport loads.";
    }

    private string ReadyHint()
    {
        if (string.IsNullOrWhiteSpace(_keys)) return "Press your unpause button, or use Start flying.";
        return "Press " + _keys + " to unpause, or use Start flying.";
    }

    private List<string> KeyChips()
    {
        if (string.IsNullOrWhiteSpace(_keys)) return ["Unpause"];
        return _keys.Split(" or ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    private static void DrawShadow(Graphics g, Rectangle card, int radius)
    {
        for (var i = 10; i >= 1; i--)
        {
            var shadow = Rectangle.Inflate(card, i, i);
            shadow.Offset(0, 4);
            using var path = RoundRect(shadow, radius + i);
            using var brush = new SolidBrush(Color.FromArgb(10, 0, 0, 0));
            g.FillPath(brush, path);
        }
    }

    private static GraphicsPath RoundRect(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static Image? LoadImage(string fileName)
    {
        var roots = new[]
        {
            AppContext.BaseDirectory,
            Path.GetDirectoryName(typeof(SceneryOverlayForm).Assembly.Location) ?? ""
        };
        foreach (var root in roots.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var path in new[]
            {
                Path.Combine(root, "www", fileName),
                Path.Combine(root, fileName)
            })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    using var stream = File.OpenRead(path);
                    using var image = Image.FromStream(stream);
                    return new Bitmap(image);
                }
                catch { }
            }
        }
        return null;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref Point pptDst, ref Size psize, IntPtr hdcSrc, ref Point pptSrc, int crKey, ref BlendFunction pblend, int dwFlags);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }
}
