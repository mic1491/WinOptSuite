using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace WinOptSuite.App.UI;

/// <summary>
/// Generates crisp dynamic CPU% and RAM% tray icons (single badge, dual badges, or stacked CPU/RAM)
/// and frees native HICON handles using DestroyIcon so long-running residency leaks zero GDI handles.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class TrayIconGenerator : IDisposable
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private Icon? _ramIcon;
    private int _lastRamPercent = -1;
    private bool _lastRamLabeled;

    private Icon? _cpuIcon;
    private int _lastCpuPercent = -1;

    private Icon? _stackedIcon;
    private int _lastStackedCpu = -1;
    private int _lastStackedRam = -1;

    public Icon GetRamIcon(int ramPercent, bool showLabel)
    {
        int clamped = WinOptSuite.Core.CompatMath.Clamp(ramPercent, 0, 99);
        if (_ramIcon is not null && clamped == _lastRamPercent && showLabel == _lastRamLabeled)
        {
            return _ramIcon;
        }

        Color bg = GetRamColor(clamped);
        var next = RenderSingleBadge(clamped, bg, showLabel ? "RAM" : null);
        var old = _ramIcon;
        _ramIcon = next;
        _lastRamPercent = clamped;
        _lastRamLabeled = showLabel;
        old?.Dispose();
        return _ramIcon;
    }

    public Icon GetCpuIcon(int cpuPercent)
    {
        int clamped = WinOptSuite.Core.CompatMath.Clamp(cpuPercent, 0, 99);
        if (_cpuIcon is not null && clamped == _lastCpuPercent)
        {
            return _cpuIcon;
        }

        Color bg = GetCpuColor(clamped);
        var next = RenderSingleBadge(clamped, bg, "CPU");
        var old = _cpuIcon;
        _cpuIcon = next;
        _lastCpuPercent = clamped;
        old?.Dispose();
        return _cpuIcon;
    }

    public Icon GetStackedCpuRamIcon(int cpuPercent, int ramPercent)
    {
        int c = WinOptSuite.Core.CompatMath.Clamp(cpuPercent, 0, 99);
        int r = WinOptSuite.Core.CompatMath.Clamp(ramPercent, 0, 99);
        if (_stackedIcon is not null && c == _lastStackedCpu && r == _lastStackedRam)
        {
            return _stackedIcon;
        }

        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            using var topBrush = new SolidBrush(GetCpuColor(c));
            using var botBrush = new SolidBrush(GetRamColor(r));
            using var topPath = CreateTopRoundedRect(new Rectangle(1, 1, 30, 14), 5);
            using var botPath = CreateBottomRoundedRect(new Rectangle(1, 16, 30, 15), 5);
            g.FillPath(topBrush, topPath);
            g.FillPath(botBrush, botPath);

            using var font = new Font("Segoe UI", 11.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var textBrush = new SolidBrush(Color.White);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

            g.DrawString(c.ToString(), font, textBrush, new RectangleF(0, 1, 32, 14), sf);
            g.DrawString(r.ToString(), font, textBrush, new RectangleF(0, 16, 32, 15), sf);
        }

        var next = CreateManagedIconFromBitmap(bitmap);
        var old = _stackedIcon;
        _stackedIcon = next;
        _lastStackedCpu = c;
        _lastStackedRam = r;
        old?.Dispose();
        return _stackedIcon;
    }

    public void Dispose()
    {
        _ramIcon?.Dispose();
        _ramIcon = null;
        _cpuIcon?.Dispose();
        _cpuIcon = null;
        _stackedIcon?.Dispose();
        _stackedIcon = null;
    }

    private static Icon RenderSingleBadge(int value, Color bgColor, string? microLabel)
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            using var bgBrush = new SolidBrush(bgColor);
            using var path = CreateRoundedRect(new Rectangle(1, 1, 30, 30), 6);
            g.FillPath(bgBrush, path);

            using var textBrush = new SolidBrush(Color.White);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

            if (!string.IsNullOrEmpty(microLabel))
            {
                using var lblFont = new Font("Segoe UI", 7.8f, FontStyle.Bold, GraphicsUnit.Pixel);
                using var numFont = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel);
                g.DrawString(microLabel, lblFont, textBrush, new RectangleF(0, 2, 32, 10), sf);
                g.DrawString(value.ToString(), numFont, textBrush, new RectangleF(0, 11, 32, 19), sf);
            }
            else
            {
                string text = value.ToString();
                float fontSize = text.Length >= 2 ? 14.5f : 16f;
                using var numFont = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
                g.DrawString(text, numFont, textBrush, new RectangleF(0, 1, 32, 30), sf);
            }
        }

        return CreateManagedIconFromBitmap(bitmap);
    }

    private static Icon CreateManagedIconFromBitmap(Bitmap bitmap)
    {
        IntPtr hIcon = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static Color GetRamColor(int pct) => pct switch
    {
        >= 85 => Color.FromArgb(209, 52, 56),   // Alert red
        >= 70 => Color.FromArgb(216, 134, 0),   // Amber warning
        _ => Color.FromArgb(16, 137, 62)        // Healthy green
    };

    private static Color GetCpuColor(int pct) => pct switch
    {
        >= 85 => Color.FromArgb(209, 52, 56),   // Alert red
        >= 70 => Color.FromArgb(216, 134, 0),   // Amber warning
        _ => Color.FromArgb(2, 132, 199)        // Calm blue (distinct from RAM green)
    };

    private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        int diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static GraphicsPath CreateTopRoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddLine(bounds.Right, bounds.Bottom, bounds.X, bounds.Bottom);
        path.CloseFigure();
        return path;
    }

    private static GraphicsPath CreateBottomRoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddLine(bounds.X, bounds.Y, bounds.Right, bounds.Y);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
