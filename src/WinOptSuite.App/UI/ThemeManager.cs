using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows.Forms;

namespace WinOptSuite.App.UI;

[SupportedOSPlatform("windows")]
public static class ThemeManager
{
    private const int DwmwaUseImmersiveDarkMode = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void ApplyTheme(Form form, bool dark)
    {
        try
        {
            int useDark = dark ? 1 : 0;
            _ = DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int));
        }
        catch
        {
            // Older Windows 10 builds may ignore attribute 20 safely.
        }

        Color pageBg = dark ? Color.FromArgb(15, 23, 42) : Color.FromArgb(245, 247, 250);
        Color cardBg = dark ? Color.FromArgb(30, 41, 59) : Color.White;
        Color textPrimary = dark ? Color.FromArgb(241, 245, 249) : Color.FromArgb(15, 23, 42);
        Color textMuted = dark ? Color.FromArgb(148, 163, 184) : Color.FromArgb(71, 85, 105);
        Color inputBg = dark ? Color.FromArgb(15, 23, 42) : Color.White;

        form.BackColor = pageBg;
        form.ForeColor = textPrimary;

        ApplyRecursive(form.Controls, dark, pageBg, cardBg, textPrimary, textMuted, inputBg);
    }

    private static void ApplyRecursive(
        Control.ControlCollection controls,
        bool dark,
        Color pageBg,
        Color cardBg,
        Color textPrimary,
        Color textMuted,
        Color inputBg)
    {
        foreach (Control c in controls)
        {
            // Preserve the dark top header bar as-is.
            if (c is Panel p && p.Tag is string tag && tag == "header")
            {
                continue;
            }

            switch (c)
            {
                case TabPage tp:
                    tp.BackColor = pageBg;
                    tp.ForeColor = textPrimary;
                    break;
                case GroupBox gb:
                    gb.BackColor = pageBg;
                    gb.ForeColor = textPrimary;
                    break;
                case ListView lv:
                    lv.BackColor = cardBg;
                    lv.ForeColor = textPrimary;
                    break;
                case TextBox tb:
                    if (tb.BackColor != Color.FromArgb(15, 23, 42))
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
                    panel.BackColor = cardBg;
                    break;
                case Label lbl:
                    // Don't overwrite colored banners or dark-header labels.
                    if (lbl.BackColor == Color.Transparent || lbl.BackColor == pageBg || lbl.BackColor == cardBg ||
                        lbl.BackColor == Color.FromArgb(245, 247, 250) || lbl.BackColor == Color.White)
                    {
                        lbl.ForeColor = lbl.Font.Bold ? textPrimary : textMuted;
                    }
                    break;
            }

            if (c.HasChildren)
            {
                ApplyRecursive(c.Controls, dark, pageBg, cardBg, textPrimary, textMuted, inputBg);
            }
        }
    }
}
