using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows.Forms;

namespace WinOptSuite.App.UI;

[SupportedOSPlatform("windows")]
public static class ThemeManager
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaSystemBackdropType = 38;
    private const int DwmwcpRound = 2;
    private const int DwmsbtTransientWindow = 3; // Windows 11 Acrylic frosted glass

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void ApplyWindowBackdrop(Form form, bool dark)
    {
        try
        {
            int useDark = dark ? 1 : 0;
            _ = DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int));

            int corner = DwmwcpRound;
            _ = DwmSetWindowAttribute(form.Handle, DwmwaWindowCornerPreference, ref corner, sizeof(int));

            int backdrop = DwmsbtTransientWindow;
            _ = DwmSetWindowAttribute(form.Handle, DwmwaSystemBackdropType, ref backdrop, sizeof(int));
        }
        catch
        {
            // Older Windows 10 builds safely ignore Win11 DWM attributes.
        }
    }

    public static void ApplyTheme(Form form, bool dark)
    {
        ApplyWindowBackdrop(form, dark);

        Color canvas = IosPalette.Canvas(dark);
        Color sidebar = IosPalette.Sidebar(dark);
        Color card = IosPalette.Card(dark);
        Color hairline = IosPalette.Hairline(dark);
        Color textPrimary = IosPalette.TextPrimary(dark);
        Color textSecondary = IosPalette.TextSecondary(dark);
        Color inputBg = IosPalette.InputBg(dark);

        form.BackColor = canvas;
        form.ForeColor = textPrimary;

        ApplyRecursive(form.Controls, dark, canvas, sidebar, card, hairline, textPrimary, textSecondary, inputBg);
    }

    private static void ApplyRecursive(
        Control.ControlCollection controls,
        bool dark,
        Color canvas,
        Color sidebar,
        Color card,
        Color hairline,
        Color textPrimary,
        Color textSecondary,
        Color inputBg)
    {
        foreach (Control c in controls)
        {
            string? tag = c.Tag as string;

            switch (c)
            {
                case GlassSidebarPanel gsp:
                    gsp.IsDark = dark;
                    gsp.BackColor = sidebar;
                    break;
                case Panel p when tag == "sidebar":
                    p.BackColor = sidebar;
                    break;
                case Panel p when tag == "hairline":
                    p.BackColor = hairline;
                    break;
                case Panel p when tag == "page_host" || tag == "topbar":
                    p.BackColor = canvas;
                    break;
                case Panel p when tag == "segment_track":
                    p.BackColor = IosPalette.SegmentTrack(dark);
                    break;
                case IosSectionCard isc:
                    isc.ApplySectionTheme(dark);
                    break;
                case IosCardPanel icp:
                    icp.IsDark = dark;
                    if (tag != "mode_card")
                    {
                        icp.FillColor = card;
                        icp.BorderColor = hairline;
                        icp.Invalidate();
                    }
                    break;
                case IosProgressBar ipb:
                    ipb.IsDark = dark;
                    break;
                case IosStatusDot dot:
                    dot.IsDark = dark;
                    break;
                case IosToggleSwitch its:
                    its.IsDark = dark;
                    break;
                case IosNavButton nav:
                    nav.IsDark = dark;
                    break;
                case IosButton ib when ib.IsGlass:
                    ib.IsDark = dark;
                    if (tag == "glass_neutral")
                    {
                        ib.PillBackColor = Color.White;
                        ib.PillForeColor = textPrimary;
                    }
                    else if (tag == "glass_accent")
                    {
                        ib.PillBackColor = IosPalette.Blue(dark);
                        ib.PillForeColor = dark ? Color.FromArgb(147, 197, 253) : Color.FromArgb(0, 85, 204);
                    }
                    else if (tag == "glass_warning")
                    {
                        ib.PillBackColor = IosPalette.Orange(dark);
                        ib.PillForeColor = dark ? Color.FromArgb(253, 186, 116) : Color.FromArgb(180, 83, 9);
                    }
                    else if (tag == "btn_danger")
                    {
                        ib.PillBackColor = IosPalette.Red(dark);
                        ib.PillForeColor = dark ? Color.FromArgb(255, 138, 128) : Color.FromArgb(185, 28, 28);
                    }
                    ib.Invalidate();
                    break;
                case IosButton ib when tag == "btn_primary":
                    ib.IsDark = dark;
                    ib.PillBackColor = IosPalette.Blue(dark);
                    ib.PillForeColor = Color.White;
                    ib.Invalidate();
                    break;
                case TabPage tp:
                    tp.BackColor = canvas;
                    tp.ForeColor = textPrimary;
                    break;
                case GroupBox gb:
                    gb.BackColor = canvas;
                    gb.ForeColor = textPrimary;
                    break;
                case ListView lv:
                    lv.BackColor = card;
                    lv.ForeColor = textPrimary;
                    break;
                case TextBox tb:
                    if (tag != "console_log")
                    {
                        tb.BackColor = inputBg;
                        tb.ForeColor = textPrimary;
                    }
                    break;
                case NumericUpDown nud:
                    nud.BackColor = inputBg;
                    nud.ForeColor = textPrimary;
                    break;
                case ComboBox cb:
                    cb.BackColor = inputBg;
                    cb.ForeColor = textPrimary;
                    break;
                case CheckBox chk:
                    chk.ForeColor = textPrimary;
                    break;
                case Panel panel when panel.BorderStyle == BorderStyle.FixedSingle:
                    panel.BackColor = card;
                    break;
                case Label lbl:
                    if (tag == "banner" || tag == "badge")
                    {
                        break;
                    }
                    lbl.ForeColor = lbl.Font.Bold ? textPrimary : textSecondary;
                    break;
            }

            if (c.HasChildren)
            {
                ApplyRecursive(c.Controls, dark, canvas, sidebar, card, hairline, textPrimary, textSecondary, inputBg);
            }
        }
    }
}
