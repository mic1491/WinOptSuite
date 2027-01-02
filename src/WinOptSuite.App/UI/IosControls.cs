using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.Versioning;
using System.Windows.Forms;

namespace WinOptSuite.App.UI;

[SupportedOSPlatform("windows")]
public static class IosPalette
{
    private static readonly Lazy<string?> CachedIconFont = new(DetectIconFontName);

    public static string? IconFontName => CachedIconFont.Value;

    private static string? DetectIconFontName()
    {
        try
        {
            using var ifc = new InstalledFontCollection();
            var names = new HashSet<string>(ifc.Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
            if (names.Contains("Segoe Fluent Icons")) return "Segoe Fluent Icons";
            if (names.Contains("Segoe MDL2 Assets")) return "Segoe MDL2 Assets";
        }
        catch { }
        return null;
    }

    public static Color Canvas(bool dark) => dark ? Color.FromArgb(14, 21, 37) : Color.FromArgb(234, 241, 251);
    public static Color Sidebar(bool dark) => dark ? Color.FromArgb(19, 28, 48) : Color.FromArgb(224, 235, 250);
    public static Color Card(bool dark) => dark ? Color.FromArgb(27, 39, 64) : Color.FromArgb(247, 250, 255);
    public static Color CardSelected(bool dark) => dark ? Color.FromArgb(24, 54, 96) : Color.FromArgb(228, 242, 255);
    public static Color Hairline(bool dark) => dark ? Color.FromArgb(49, 66, 98) : Color.FromArgb(199, 216, 242);
    public static Color TextPrimary(bool dark) => dark ? Color.FromArgb(245, 248, 255) : Color.FromArgb(15, 23, 42);
    public static Color TextSecondary(bool dark) => dark ? Color.FromArgb(160, 176, 204) : Color.FromArgb(90, 106, 130);
    public static Color SecondaryFill(bool dark) => dark ? Color.FromArgb(37, 52, 82) : Color.FromArgb(219, 231, 248);
    public static Color SegmentTrack(bool dark) => dark ? Color.FromArgb(22, 33, 56) : Color.FromArgb(216, 229, 247);
    public static Color InputBg(bool dark) => dark ? Color.FromArgb(24, 35, 58) : Color.FromArgb(250, 252, 255);

    public static Color Blue(bool dark) => dark ? Color.FromArgb(10, 132, 255) : Color.FromArgb(0, 122, 255);
    public static Color Green(bool dark) => dark ? Color.FromArgb(48, 209, 88) : Color.FromArgb(52, 199, 89);
    public static Color Orange(bool dark) => dark ? Color.FromArgb(255, 159, 10) : Color.FromArgb(255, 149, 0);
    public static Color Red(bool dark) => dark ? Color.FromArgb(255, 69, 58) : Color.FromArgb(255, 59, 48);
    public static Color Purple(bool dark) => dark ? Color.FromArgb(191, 90, 242) : Color.FromArgb(175, 82, 222);

    public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        int d = Math.Max(1, radius * 2);
        if (bounds.Width < d) d = Math.Max(1, bounds.Width);
        if (bounds.Height < d) d = Math.Max(1, bounds.Height);

        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static IosButton CreatePrimaryButton(bool dark) => new()
    {
        Tag = "btn_primary",
        CornerRadius = 9,
        Height = 32,
        PillBackColor = Blue(dark),
        PillForeColor = Color.White,
        Padding = new Padding(14, 5, 14, 5),
        Margin = new Padding(0, 0, 8, 4)
    };

    public static IosButton CreateGlassButton(bool dark) => new()
    {
        Tag = "glass_neutral",
        CornerRadius = 9,
        Height = 32,
        IsGlass = true,
        IsDark = dark,
        PillBackColor = Color.White,
        PillForeColor = TextPrimary(dark),
        Padding = new Padding(12, 5, 12, 5),
        Margin = new Padding(0, 0, 8, 4)
    };

    public static IosButton CreateDangerButton(bool dark) => new()
    {
        Tag = "btn_danger",
        CornerRadius = 9,
        Height = 32,
        IsGlass = true,
        IsDark = dark,
        PillBackColor = Red(dark),
        PillForeColor = dark ? Color.FromArgb(255, 138, 128) : Color.FromArgb(185, 28, 28),
        Padding = new Padding(12, 5, 12, 5),
        Margin = new Padding(0, 0, 8, 4)
    };
}

[SupportedOSPlatform("windows")]
public sealed class GlassSidebarPanel : Panel
{
    private bool _isDark;
    public bool IsDark
    {
        get => _isDark;
        set { _isDark = value; Invalidate(); }
    }

    public GlassSidebarPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var rect = ClientRectangle;
        if (rect.Width <= 0 || rect.Height <= 0) return;
        PaintSidebarGradient(e.Graphics, rect, _isDark);
    }

    public static void PaintSidebarGradient(Graphics g, Rectangle fullSidebarRect, bool isDark)
    {
        if (fullSidebarRect.Width <= 0 || fullSidebarRect.Height <= 0) return;
        Color top = isDark ? Color.FromArgb(22, 34, 60) : Color.FromArgb(218, 234, 254);
        Color mid = isDark ? Color.FromArgb(17, 25, 45) : Color.FromArgb(232, 236, 252);
        Color bot = isDark ? Color.FromArgb(13, 22, 38) : Color.FromArgb(222, 242, 248);

        using var brush = new LinearGradientBrush(fullSidebarRect, top, bot, 65f);
        var blend = new ColorBlend
        {
            Colors = new[] { top, mid, bot },
            Positions = new[] { 0f, 0.52f, 1f }
        };
        brush.InterpolationColors = blend;
        g.FillRectangle(brush, fullSidebarRect);
    }

    /// <summary>
    /// Paints the true opaque ancestor surface behind a rounded/translucent child control,
    /// avoiding WinForms GDI+ black artifacts caused by g.Clear(Color.Transparent).
    /// </summary>
    public static void PaintParentBackdrop(Control child, Graphics g, bool isDark)
    {
        int offsetX = child.Left;
        int offsetY = child.Top;
        Control? cur = child.Parent;
        while (cur is not null)
        {
            if (cur is GlassSidebarPanel gsp)
            {
                var sidebarRect = new Rectangle(-offsetX, -offsetY, Math.Max(1, gsp.Width), Math.Max(1, gsp.Height));
                PaintSidebarGradient(g, sidebarRect, gsp.IsDark);
                return;
            }
            if (cur is IosCardPanel icp)
            {
                g.Clear(icp.FillColor);
                return;
            }
            if (cur.BackColor.A == 255)
            {
                g.Clear(cur.BackColor);
                return;
            }
            offsetX += cur.Left;
            offsetY += cur.Top;
            cur = cur.Parent;
        }
        g.Clear(IosPalette.Canvas(isDark));
    }
}

[SupportedOSPlatform("windows")]
public class IosCardPanel : Panel
{
    public int CornerRadius { get; set; } = 14;
    public Color FillColor { get; set; } = Color.FromArgb(247, 250, 255);
    public Color BorderColor { get; set; } = Color.FromArgb(199, 216, 242);
    public bool IsDark { get; set; }

    public IosCardPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Padding = new Padding(12, 10, 12, 10);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (rect.Width <= 1 || rect.Height <= 1) return;

        using var path = IosPalette.CreateRoundedRect(rect, CornerRadius);

        // Subtle vertical glass sheen gradient
        Color topColor = IsDark
            ? ControlPaint.Light(FillColor, 0.08f)
            : Color.FromArgb(255, Math.Min(255, FillColor.R + 6), Math.Min(255, FillColor.G + 4), 255);
        Color bottomColor = FillColor;

        using (var fill = new LinearGradientBrush(rect, topColor, bottomColor, LinearGradientMode.Vertical))
        {
            g.FillPath(fill, path);
        }

        // Specular top-edge highlight (Liquid Glass rim)
        var innerRect = new Rectangle(1, 1, Math.Max(1, rect.Width - 2), Math.Max(1, rect.Height - 2));
        using (var innerPath = IosPalette.CreateRoundedRect(innerRect, Math.Max(1, CornerRadius - 1)))
        using (var hiPen = new Pen(IsDark ? Color.FromArgb(36, 255, 255, 255) : Color.FromArgb(215, 255, 255, 255), 1f))
        {
            g.DrawPath(hiPen, innerPath);
        }

        using var pen = new Pen(BorderColor, 1f);
        g.DrawPath(pen, path);
    }
}

/// <summary>
/// Modern Liquid Glass section container that replaces legacy WinForms GroupBox.
/// Setting .Text updates the clean bold header bar automatically.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class IosSectionCard : IosCardPanel
{
    private readonly Label _headerLabel;
    private readonly Panel _divider;
    public Panel Content { get; }

    public override string Text
    {
        get => _headerLabel?.Text ?? "";
        set
        {
            if (_headerLabel is not null)
            {
                _headerLabel.Text = value;
                _headerLabel.Visible = !string.IsNullOrWhiteSpace(value);
                _divider.Visible = _headerLabel.Visible;
            }
        }
    }

    public IosSectionCard(bool autoSizeContent = false)
    {
        CornerRadius = 14;
        Padding = new Padding(14, 10, 14, 12);
        Margin = new Padding(0, 0, 0, 8);

        _headerLabel = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Font = new Font("Microsoft JhengHei UI", 9.6f, FontStyle.Bold),
            ForeColor = IosPalette.TextPrimary(false),
            BackColor = Color.Transparent,
            Padding = new Padding(0, 0, 0, 5),
            Visible = false
        };

        _divider = new Panel
        {
            Tag = "hairline",
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = IosPalette.Hairline(false),
            Margin = new Padding(0, 0, 0, 6),
            Visible = false
        };

        Content = new Panel
        {
            Dock = autoSizeContent ? DockStyle.Top : DockStyle.Fill,
            AutoSize = autoSizeContent,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 6, 0, 0)
        };

        if (autoSizeContent)
        {
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
        }

        // Add in reverse Dock.Top / Dock.Fill z-order so header is topmost, divider second, Content below
        Controls.Add(Content);
        Controls.Add(_divider);
        Controls.Add(_headerLabel);
    }

    public void ApplySectionTheme(bool dark)
    {
        IsDark = dark;
        FillColor = IosPalette.Card(dark);
        BorderColor = IosPalette.Hairline(dark);
        _headerLabel.ForeColor = IosPalette.TextPrimary(dark);
        _divider.BackColor = IosPalette.Hairline(dark);
        Invalidate();
    }
}

[SupportedOSPlatform("windows")]
public sealed class IosProgressBar : Control
{
    private int _value;
    private int _maximum = 100;
    private bool _isDark;
    private bool _isIndeterminate;
    private float _marqueePhase;
    private System.Windows.Forms.Timer? _marqueeTimer;

    public int Minimum { get; set; }
    public int Maximum
    {
        get => _maximum;
        set { _maximum = Math.Max(1, value); Invalidate(); }
    }

    public int Value
    {
        get => _value;
        set { _value = Math.Max(Minimum, Math.Min(_maximum, value)); Invalidate(); }
    }

    public bool AutoHeatColor { get; set; } = true;
    public Color? AccentColor { get; set; }

    public bool IsDark
    {
        get => _isDark;
        set { _isDark = value; Invalidate(); }
    }

    public bool IsIndeterminate
    {
        get => _isIndeterminate;
        set
        {
            if (_isIndeterminate == value) return;
            _isIndeterminate = value;
            if (value)
            {
                _marqueeTimer ??= CreateMarqueeTimer();
                _marqueeTimer.Start();
            }
            else
            {
                _marqueeTimer?.Stop();
            }
            Invalidate();
        }
    }

    public IosProgressBar()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 10;
    }

    private System.Windows.Forms.Timer CreateMarqueeTimer()
    {
        var t = new System.Windows.Forms.Timer { Interval = 28 };
        t.Tick += (_, _) =>
        {
            _marqueePhase = (_marqueePhase + 0.032f) % 1.4f;
            if (!IsDisposed) Invalidate();
        };
        return t;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        GlassSidebarPanel.PaintParentBackdrop(this, g, _isDark);

        var rect = new Rectangle(0, 0, Math.Max(4, Width - 1), Math.Max(4, Height - 1));
        int radius = Math.Max(2, rect.Height / 2);
        using var trackPath = IosPalette.CreateRoundedRect(rect, radius);
        using (var trackBrush = new SolidBrush(_isDark ? Color.FromArgb(42, 58, 90) : Color.FromArgb(214, 226, 244)))
        {
            g.FillPath(trackBrush, trackPath);
        }

        Color fillColor = AccentColor ?? ResolveHeatColor();

        if (_isIndeterminate)
        {
            int segW = Math.Max(36, rect.Width / 3);
            int x = (int)((_marqueePhase - 0.35f) * rect.Width);
            var barRect = new Rectangle(x, 0, segW, rect.Height);
            g.SetClip(trackPath);
            using var segPath = IosPalette.CreateRoundedRect(barRect, radius);
            using var brush = new LinearGradientBrush(barRect, ControlPaint.Light(fillColor, 0.25f), fillColor, LinearGradientMode.Horizontal);
            g.FillPath(brush, segPath);
            g.ResetClip();
            return;
        }

        float pct = (_maximum <= Minimum) ? 0f : (float)(_value - Minimum) / (_maximum - Minimum);
        int fillW = (int)Math.Round(rect.Width * Math.Max(0f, Math.Min(1f, pct)));
        if (fillW < 4) return;

        var valRect = new Rectangle(0, 0, fillW, rect.Height);
        using var valPath = IosPalette.CreateRoundedRect(valRect, radius);
        using var valBrush = new LinearGradientBrush(valRect, ControlPaint.Light(fillColor, 0.16f), fillColor, LinearGradientMode.Horizontal);
        g.FillPath(valBrush, valPath);
    }

    private Color ResolveHeatColor()
    {
        if (!AutoHeatColor) return IosPalette.Blue(_isDark);
        int pct = _maximum > Minimum ? (_value - Minimum) * 100 / (_maximum - Minimum) : 0;
        if (pct >= 88) return IosPalette.Red(_isDark);
        if (pct >= 72) return IosPalette.Orange(_isDark);
        return IosPalette.Blue(_isDark);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _marqueeTimer?.Stop();
            _marqueeTimer?.Dispose();
            _marqueeTimer = null;
        }
        base.Dispose(disposing);
    }
}

/// <summary>
/// Crisp GDI+ anti-aliased glowing status dot (zero font/emoji dependency, never renders tofu boxes).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class IosStatusDot : Control
{
    private Color _dotColor = Color.FromArgb(52, 199, 89);
    private bool _isDark;

    public Color DotColor
    {
        get => _dotColor;
        set { _dotColor = value; Invalidate(); }
    }

    public bool IsDark
    {
        get => _isDark;
        set { _isDark = value; Invalidate(); }
    }

    public IosStatusDot()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(18, 18);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        GlassSidebarPanel.PaintParentBackdrop(this, g, _isDark);

        int cx = Width / 2;
        int cy = Height / 2;
        int haloR = 7;
        int dotR = 4;

        using (var halo = new SolidBrush(Color.FromArgb(_isDark ? 68 : 48, _dotColor.R, _dotColor.G, _dotColor.B)))
        {
            g.FillEllipse(halo, cx - haloR, cy - haloR, haloR * 2, haloR * 2);
        }
        using (var core = new SolidBrush(_dotColor))
        {
            g.FillEllipse(core, cx - dotR, cy - dotR, dotR * 2, dotR * 2);
        }
    }
}

/// <summary>
/// True iOS pill toggle switch with label text (drop-in replacement for legacy CheckBox).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class IosToggleSwitch : Control
{
    private bool _checked;
    private bool _isDark;
    private bool _hovered;

    public event EventHandler? CheckedChanged;

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool IsDark
    {
        get => _isDark;
        set { _isDark = value; Invalidate(); }
    }

    public IosToggleSwitch()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
        AutoSize = true;
        Height = 26;
        Margin = new Padding(0, 4, 12, 4);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var textSz = TextRenderer.MeasureText(
            string.IsNullOrEmpty(Text) ? " " : Text,
            Font,
            new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        return new Size(46 + textSz.Width + 6, Math.Max(26, textSz.Height + 6));
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        if (AutoSize) Size = GetPreferredSize(Size.Empty);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e)
    {
        Checked = !Checked;
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            Checked = !Checked;
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        GlassSidebarPanel.PaintParentBackdrop(this, g, _isDark);

        int trackW = 38;
        int trackH = 20;
        int trackY = (Height - trackH) / 2;
        var trackRect = new Rectangle(1, trackY, trackW, trackH);
        using var trackPath = IosPalette.CreateRoundedRect(trackRect, trackH / 2);

        Color onColor = IosPalette.Green(_isDark);
        Color offColor = _isDark ? Color.FromArgb(56, 72, 102) : Color.FromArgb(196, 208, 226);
        Color trackFill = _checked ? onColor : (_hovered ? ControlPaint.Light(offColor, 0.08f) : offColor);
        using (var tb = new SolidBrush(trackFill))
        {
            g.FillPath(tb, trackPath);
        }

        int thumbD = trackH - 4;
        int thumbX = _checked ? (trackRect.Right - thumbD - 2) : (trackRect.Left + 2);
        var thumbRect = new Rectangle(thumbX, trackY + 2, thumbD, thumbD);
        using (var shadowBrush = new SolidBrush(Color.FromArgb(35, 0, 0, 0)))
        {
            g.FillEllipse(shadowBrush, thumbRect.X, thumbRect.Y + 1, thumbRect.Width, thumbRect.Height);
        }
        using (var thumbBrush = new SolidBrush(Color.White))
        {
            g.FillEllipse(thumbBrush, thumbRect);
        }

        var textRect = new Rectangle(trackW + 9, 0, Math.Max(1, Width - trackW - 10), Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            IosPalette.TextPrimary(_isDark),
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
    }
}

[SupportedOSPlatform("windows")]
public sealed class IosNavButton : Button
{
    private bool _isActive;
    private bool _isDark;
    private bool _isHovered;

    public string Glyph { get; set; } = "";
    public string FluentGlyph { get; set; } = "";

    public bool IsActive
    {
        get => _isActive;
        set { _isActive = value; Invalidate(); }
    }

    public bool IsDark
    {
        get => _isDark;
        set { _isDark = value; Invalidate(); }
    }

    public IosNavButton()
    {
        DoubleBuffered = true;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Height = 38;
        TextAlign = ContentAlignment.MiddleLeft;
        Padding = new Padding(12, 0, 10, 0);
        Margin = new Padding(0, 2, 0, 3);
    }

    protected override void OnMouseEnter(EventArgs e) { _isHovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _isHovered = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        GlassSidebarPanel.PaintParentBackdrop(this, g, _isDark);

        var rect = new Rectangle(1, 1, Math.Max(2, Width - 3), Math.Max(2, Height - 3));
        using var path = IosPalette.CreateRoundedRect(rect, 11);

        if (_isActive)
        {
            Color c1 = _isDark ? Color.FromArgb(110, 10, 132, 255) : Color.FromArgb(62, 0, 122, 255);
            Color c2 = _isDark ? Color.FromArgb(65, 56, 189, 248) : Color.FromArgb(42, 56, 189, 248);
            using var grad = new LinearGradientBrush(rect, c1, c2, 35f);
            g.FillPath(grad, path);

            using var rim = new Pen(_isDark ? Color.FromArgb(135, 147, 197, 253) : Color.FromArgb(125, 0, 122, 255), 1.2f);
            g.DrawPath(rim, path);
        }
        else
        {
            Color glassFill = _isHovered
                ? (_isDark ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(168, 255, 255, 255))
                : (_isDark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(92, 255, 255, 255));
            using var fill = new SolidBrush(glassFill);
            g.FillPath(fill, path);

            Color glassRim = _isDark ? Color.FromArgb(30, 255, 255, 255) : Color.FromArgb(160, 255, 255, 255);
            using var rim = new Pen(glassRim, 1f);
            g.DrawPath(rim, path);
        }

        Color fg = _isActive
            ? (_isDark ? Color.FromArgb(239, 246, 255) : Color.FromArgb(0, 85, 204))
            : IosPalette.TextPrimary(_isDark);

        string? iconFontName = IosPalette.IconFontName;
        using var font = new Font(Font.FontFamily, 9.3f, _isActive ? FontStyle.Bold : FontStyle.Regular);

        if (!string.IsNullOrEmpty(iconFontName) && !string.IsNullOrEmpty(FluentGlyph))
        {
            Color iconColor = _isActive ? fg : IosPalette.TextSecondary(_isDark);
            using var iconFont = new Font(iconFontName!, 11.2f, FontStyle.Regular);
            var iconRect = new Rectangle(12, 0, 22, Height);
            TextRenderer.DrawText(g, FluentGlyph, iconFont, iconRect, iconColor, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);

            var textRect = new Rectangle(39, 0, Math.Max(1, Width - 46), Height);
            TextRenderer.DrawText(g, Text, font, textRect, fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        else
        {
            string display = string.IsNullOrEmpty(Glyph) ? Text : $"{Glyph}  {Text}";
            var textRect = new Rectangle(12, 0, Math.Max(1, Width - 20), Height);
            TextRenderer.DrawText(g, display, font, textRect, fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}

[SupportedOSPlatform("windows")]
public sealed class IosButton : Button
{
    public int CornerRadius { get; set; } = 10;
    public Color PillBackColor { get; set; } = Color.FromArgb(0, 122, 255);
    public Color PillForeColor { get; set; } = Color.White;
    public bool IsGlass { get; set; }
    public bool IsDark { get; set; }
    private bool _isHovered;

    public IosButton()
    {
        DoubleBuffered = true;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12, 5, 12, 5);
        Margin = new Padding(0, 0, 8, 4);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        if (!AutoSize)
        {
            return Size;
        }

        var textSize = TextRenderer.MeasureText(
            string.IsNullOrEmpty(Text) ? " " : Text,
            Font,
            new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

        int w = textSize.Width + Padding.Horizontal + 10;
        int h = Math.Max(30, textSize.Height + Padding.Vertical + 4);
        return new Size(Math.Max(MinimumSize.Width, w), Math.Max(MinimumSize.Height, h));
    }

    protected override void OnMouseEnter(EventArgs e) { _isHovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _isHovered = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        GlassSidebarPanel.PaintParentBackdrop(this, g, IsDark);

        var rect = new Rectangle(0, 0, Math.Max(2, Width - 1), Math.Max(2, Height - 1));
        using var path = IosPalette.CreateRoundedRect(rect, CornerRadius);

        Color textColor;
        if (IsGlass)
        {
            Color tint = PillBackColor;
            int alpha = _isHovered ? (IsDark ? 72 : 120) : (IsDark ? 42 : 76);
            using var fill = new SolidBrush(Color.FromArgb(alpha, tint.R, tint.G, tint.B));
            g.FillPath(fill, path);

            Color rimColor = IsDark ? Color.FromArgb(85, 255, 255, 255) : Color.FromArgb(165, Math.Min(255, tint.R + 40), Math.Min(255, tint.G + 40), Math.Min(255, tint.B + 40));
            using var rim = new Pen(rimColor, 1f);
            g.DrawPath(rim, path);

            textColor = Enabled ? PillForeColor : IosPalette.TextSecondary(IsDark);
        }
        else
        {
            Color baseColor = Enabled ? PillBackColor : Color.FromArgb(142, 142, 147);
            if (Enabled && _isHovered)
            {
                baseColor = ControlPaint.Light(baseColor, 0.12f);
            }
            using var brush = new SolidBrush(baseColor);
            g.FillPath(brush, path);
            textColor = Enabled ? PillForeColor : Color.FromArgb(229, 229, 234);
        }

        var textRect = new Rectangle(4, 0, Math.Max(1, Width - 8), Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

[SupportedOSPlatform("windows")]
public static class GlassDetailDialog
{
    public static void Show(
        IWin32Window owner,
        string badge,
        string title,
        IEnumerable<string> bulletLines,
        bool dark,
        string okText,
        string? copyButtonText = null)
    {
        const int dialogClientW = 510;
        const int textMaxW = 434;
        var cleanLines = bulletLines.Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim()).ToList();

        using var dlg = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            AutoScaleMode = AutoScaleMode.Dpi,
            Padding = new Padding(14),
            BackColor = IosPalette.Canvas(dark),
            ForeColor = IosPalette.TextPrimary(dark),
            Font = new Font("Microsoft JhengHei UI", 9.5f)
        };

        var card = new IosCardPanel
        {
            Dock = DockStyle.Fill,
            IsDark = dark,
            FillColor = IosPalette.Card(dark),
            BorderColor = IosPalette.Hairline(dark),
            Padding = new Padding(16, 14, 16, 14)
        };

        var contentScroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = IosPalette.Card(dark)
        };

        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Location = new Point(0, 0),
            BackColor = IosPalette.Card(dark)
        };

        var lblBadge = new Label
        {
            AutoSize = true,
            Text = badge,
            ForeColor = IosPalette.Blue(dark),
            Font = new Font(dlg.Font.FontFamily, 8.5f, FontStyle.Bold),
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 4)
        };

        var lblTitle = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(textMaxW, 0),
            Text = title,
            ForeColor = IosPalette.TextPrimary(dark),
            Font = new Font(dlg.Font.FontFamily, 11.8f, FontStyle.Bold),
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 10)
        };

        stack.Controls.Add(lblBadge);
        stack.Controls.Add(lblTitle);

        foreach (var line in cleanLines)
        {
            string formatted = line.StartsWith("•", StringComparison.Ordinal) || line.StartsWith("✓", StringComparison.Ordinal) || line.StartsWith("⚠", StringComparison.Ordinal)
                ? line
                : $"• {line}";
            var lblLine = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(textMaxW, 0),
                Text = formatted,
                ForeColor = IosPalette.TextSecondary(dark),
                Font = new Font(dlg.Font.FontFamily, 9.2f),
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 6)
            };
            stack.Controls.Add(lblLine);
        }

        contentScroll.Controls.Add(stack);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = IosPalette.Card(dark),
            Padding = new Padding(0, 10, 0, 0)
        };
        var btnOk = new IosButton
        {
            Text = okText,
            PillBackColor = IosPalette.Blue(dark),
            PillForeColor = Color.White,
            Margin = new Padding(0)
        };
        btnOk.Click += (_, _) => dlg.Close();
        footer.Controls.Add(btnOk);

        if (!string.IsNullOrWhiteSpace(copyButtonText))
        {
            var btnCopy = IosPalette.CreateGlassButton(dark);
            btnCopy.Text = copyButtonText!;
            btnCopy.Margin = new Padding(0, 0, 8, 0);
            btnCopy.Click += (_, _) =>
            {
                try
                {
                    Clipboard.SetText($"{title}\r\n" + string.Join("\r\n", cleanLines));
                    btnCopy.Text = "✓";
                }
                catch { }
            };
            footer.Controls.Add(btnCopy);
        }

        card.Controls.Add(contentScroll);
        card.Controls.Add(footer);
        dlg.Controls.Add(card);
        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnOk;

        var pref = stack.GetPreferredSize(new Size(textMaxW, 0));
        int desiredClientH = Math.Max(210, pref.Height + 114);
        var wa = owner is Control ownerCtrl ? Screen.FromControl(ownerCtrl).WorkingArea : Screen.PrimaryScreen.WorkingArea;
        int maxClientH = Math.Max(260, wa.Height - 120);
        dlg.ClientSize = new Size(dialogClientW, Math.Min(desiredClientH, maxClientH));

        ThemeManager.ApplyWindowBackdrop(dlg, dark);
        dlg.ShowDialog(owner);
    }
}
