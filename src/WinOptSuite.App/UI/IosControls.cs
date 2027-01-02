using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.Versioning;
using System.Windows.Forms;

namespace WinOptSuite.App.UI;

[SupportedOSPlatform("windows")]
public static class IosPalette
{
    public static Color Canvas(bool dark) => dark ? Color.FromArgb(0, 0, 0) : Color.FromArgb(242, 242, 247);
    public static Color Sidebar(bool dark) => dark ? Color.FromArgb(24, 24, 26) : Color.FromArgb(246, 246, 250);
    public static Color Card(bool dark) => dark ? Color.FromArgb(28, 28, 30) : Color.White;
    public static Color CardSelected(bool dark) => dark ? Color.FromArgb(20, 42, 72) : Color.FromArgb(234, 244, 255);
    public static Color Hairline(bool dark) => dark ? Color.FromArgb(56, 56, 58) : Color.FromArgb(226, 226, 232);
    public static Color TextPrimary(bool dark) => dark ? Color.FromArgb(245, 245, 247) : Color.FromArgb(28, 28, 30);
    public static Color TextSecondary(bool dark) => dark ? Color.FromArgb(152, 152, 157) : Color.FromArgb(110, 110, 115);
    public static Color SecondaryFill(bool dark) => dark ? Color.FromArgb(44, 44, 46) : Color.FromArgb(229, 229, 234);
    public static Color SegmentTrack(bool dark) => dark ? Color.FromArgb(36, 36, 38) : Color.FromArgb(229, 229, 234);
    public static Color InputBg(bool dark) => dark ? Color.FromArgb(36, 36, 38) : Color.White;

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
}

[SupportedOSPlatform("windows")]
public sealed class IosCardPanel : Panel
{
    public int CornerRadius { get; set; } = 12;
    public Color FillColor { get; set; } = Color.White;
    public Color BorderColor { get; set; } = Color.FromArgb(226, 226, 232);

    public IosCardPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Padding = new Padding(12, 10, 12, 10);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (rect.Width <= 0 || rect.Height <= 0) return;

        using var path = IosPalette.CreateRoundedRect(rect, CornerRadius);
        using var fill = new SolidBrush(FillColor);
        using var pen = new Pen(BorderColor, 1f);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(pen, path);
    }
}

[SupportedOSPlatform("windows")]
public sealed class IosNavButton : Button
{
    private bool _isActive;
    private bool _isDark;
    private bool _isHovered;

    public string Glyph { get; set; } = "";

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
        Margin = new Padding(0, 2, 0, 2);
    }

    protected override void OnMouseEnter(EventArgs e) { _isHovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _isHovered = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? IosPalette.Sidebar(_isDark));

        var rect = new Rectangle(1, 1, Width - 3, Height - 3);
        Color bg = _isActive
            ? IosPalette.Blue(_isDark)
            : _isHovered ? IosPalette.SecondaryFill(_isDark) : Color.Transparent;

        if (bg != Color.Transparent)
        {
            using var path = IosPalette.CreateRoundedRect(rect, 9);
            using var brush = new SolidBrush(bg);
            g.FillPath(brush, path);
        }

        Color fg = _isActive ? Color.White : IosPalette.TextPrimary(_isDark);
        string display = string.IsNullOrEmpty(Glyph) ? Text : $"{Glyph}  {Text}";
        using var font = new Font(Font.FontFamily, 9.4f, _isActive ? FontStyle.Bold : FontStyle.Regular);
        var textRect = new Rectangle(12, 0, Width - 20, Height);
        TextRenderer.DrawText(g, display, font, textRect, fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }
}

[SupportedOSPlatform("windows")]
public sealed class IosButton : Button
{
    public int CornerRadius { get; set; } = 9;
    public Color PillBackColor { get; set; } = Color.FromArgb(0, 122, 255);
    public Color PillForeColor { get; set; } = Color.White;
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
        g.Clear(Parent?.BackColor ?? SystemColors.Control);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        Color baseColor = Enabled ? PillBackColor : Color.FromArgb(142, 142, 147);
        if (Enabled && _isHovered)
        {
            baseColor = ControlPaint.Light(baseColor, 0.12f);
        }

        using var path = IosPalette.CreateRoundedRect(rect, CornerRadius);
        using var brush = new SolidBrush(baseColor);
        g.FillPath(brush, path);

        var textRect = new Rectangle(4, 0, Math.Max(1, Width - 8), Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            Enabled ? PillForeColor : Color.FromArgb(229, 229, 234),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}
