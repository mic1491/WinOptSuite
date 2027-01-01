using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace WinOptSuite.App.UI;

/// <summary>
/// Generates crisp dynamic RAM% tray icons and properly frees native HICON handles
/// using DestroyIcon so long-running residency leaks zero GDI handles.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class TrayIconGenerator : IDisposable
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private IntPtr _currentHandle = IntPtr.Zero;
    private Icon? _currentIcon;
    private int _lastPercent = -1;

    public Icon GetIconForPercent(int usedPercent)
    {
        int clamped = Math.Clamp(usedPercent, 0, 99);
        if (_currentIcon is not null && clamped == _lastPercent)
        {
            return _currentIcon;
        }

        Color bgColor = clamped switch
        {
            >= 85 => Color.FromArgb(209, 52, 56),   // Alert red
            >= 70 => Color.FromArgb(216, 134, 0),   // Amber warning
            _ => Color.FromArgb(16, 137, 62)        // Healthy green
        };

        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            using var bgBrush = new SolidBrush(bgColor);
            using var path = CreateRoundedRect(new Rectangle(1, 1, 30, 30), 7);
            g.FillPath(bgBrush, path);

            string text = clamped.ToString();
            float fontSize = text.Length >= 2 ? 13.5f : 15f;
            using var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
            using var textBrush = new SolidBrush(Color.White);
            var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString(text, font, textBrush, new RectangleF(0, 1, 32, 30), sf);
        }

        IntPtr newHandle = bitmap.GetHicon();
        var newIcon = (Icon)Icon.FromHandle(newHandle).Clone();
        DestroyIcon(newHandle);

        var oldIcon = _currentIcon;
        var oldHandle = _currentHandle;

        _currentIcon = newIcon;
        _currentHandle = IntPtr.Zero; // Owned by cloned Icon
        _lastPercent = clamped;

        oldIcon?.Dispose();
        if (oldHandle != IntPtr.Zero)
        {
            DestroyIcon(oldHandle);
        }

        return _currentIcon;
    }

    public void Dispose()
    {
        _currentIcon?.Dispose();
        _currentIcon = null;
        if (_currentHandle != IntPtr.Zero)
        {
            DestroyIcon(_currentHandle);
            _currentHandle = IntPtr.Zero;
        }
    }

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
}
