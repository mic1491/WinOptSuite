using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Services;

/// <summary>
/// Locale-independent parsers for Windows CLI tools (powercfg, netsh, wevtutil XML)
/// so Traditional Chinese, Japanese, English, and other Windows editions work reliably.
/// </summary>
public static class WindowsCliOutputParser
{
    private static readonly Regex AcLineRegex = new(
        @"(?:\bAC\b|交流)[^\r\n:：]*[:：]\s*0x([0-9a-fA-F]+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex DcLineRegex = new(
        @"(?:\bDC\b|直流)[^\r\n:：]*[:：]\s*0x([0-9a-fA-F]+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex Hex8LineRegex = new(
        @"[:：]\s*0x([0-9a-fA-F]{8})\s*$",
        RegexOptions.Multiline | RegexOptions.Compiled);

    private static readonly Regex TcpAutoTuningRegex = new(
        @"(?:Receive Window Auto-Tuning Level|接收視窗自動微調層級|接收窗口自动调节级别|受信ウィンドウ自動チューニング\s*レベル)[^\r\n:：]*[:：]\s*(\S+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly HashSet<string> KnownAutoTuningLevels = new(StringComparer.OrdinalIgnoreCase)
    {
        "normal", "disabled", "highlyrestricted", "restricted", "experimental"
    };

    public static (int? Ac, int? Dc) ParsePowerCfgAcDcIndices(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return (null, null);
        }

        int? ac = null;
        int? dc = null;

        // Match the last AC / DC lines in case a header or subgroup mentions AC/DC earlier.
        var acMatches = AcLineRegex.Matches(output);
        if (acMatches.Count > 0 &&
            int.TryParse(acMatches[acMatches.Count - 1].Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int acVal))
        {
            ac = acVal;
        }

        var dcMatches = DcLineRegex.Matches(output);
        if (dcMatches.Count > 0 &&
            int.TryParse(dcMatches[dcMatches.Count - 1].Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int dcVal))
        {
            dc = dcVal;
        }

        // Locale-agnostic fallback: powercfg /query always ends with Current AC Index then Current DC Index (8-digit hex).
        if (!ac.HasValue || !dc.HasValue)
        {
            var hexMatches = Hex8LineRegex.Matches(output);
            if (hexMatches.Count >= 2)
            {
                if (!ac.HasValue &&
                    int.TryParse(hexMatches[hexMatches.Count - 2].Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int fallbackAc))
                {
                    ac = fallbackAc;
                }
                if (!dc.HasValue &&
                    int.TryParse(hexMatches[hexMatches.Count - 1].Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int fallbackDc))
                {
                    dc = fallbackDc;
                }
            }
        }

        return (ac, dc);
    }

    public static string ParseNetshTcpAutoTuningLevel(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return "normal";
        }

        var m = TcpAutoTuningRegex.Match(output);
        if (m.Success)
        {
            string val = m.Groups[1].Value.Trim();
            if (KnownAutoTuningLevels.Contains(val))
            {
                return val.ToLowerInvariant();
            }
        }

        // Fallback: scan lines with ':' / '：' for one of the known tuning values
        foreach (var raw in output!.Split('\n'))
        {
            int idx = raw.IndexOf(':');
            if (idx < 0) idx = raw.IndexOf('：');
            if (idx < 0) continue;
            string val = raw.Substring(idx + 1).Trim();
            if (KnownAutoTuningLevels.Contains(val))
            {
                return val.ToLowerInvariant();
            }
        }

        return "normal";
    }

    public static List<SystemEventSummary> ParseWevtutilXmlEvents(string? xmlOutput)
    {
        var list = new List<SystemEventSummary>();
        if (string.IsNullOrWhiteSpace(xmlOutput))
        {
            return list;
        }

        try
        {
            // wevtutil /f:xml emits concatenated <Event> fragments without a root wrapper.
            string wrapped = $"<Events>{xmlOutput}</Events>";
            var doc = XDocument.Parse(wrapped);
            foreach (var ev in doc.Root?.Elements().Where(e => e.Name.LocalName == "Event") ?? Enumerable.Empty<XElement>())
            {
                var sys = ev.Elements().FirstOrDefault(e => e.Name.LocalName == "System");
                if (sys is null) continue;

                string source = sys.Elements().FirstOrDefault(e => e.Name.LocalName == "Provider")?.Attribute("Name")?.Value ?? "";
                int eventId = int.TryParse(sys.Elements().FirstOrDefault(e => e.Name.LocalName == "EventID")?.Value, out int eid) ? eid : 0;
                int levelNum = int.TryParse(sys.Elements().FirstOrDefault(e => e.Name.LocalName == "Level")?.Value, out int lv) ? lv : 2;
                string level = levelNum == 1 ? "Critical" : "Error";

                DateTime timeLocal = DateTime.Now;
                string? sysTime = sys.Elements().FirstOrDefault(e => e.Name.LocalName == "TimeCreated")?.Attribute("SystemTime")?.Value;
                if (!string.IsNullOrWhiteSpace(sysTime) &&
                    DateTimeOffset.TryParse(sysTime, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
                {
                    timeLocal = dto.ToLocalTime().DateTime;
                }

                var dataParts = ev.Elements()
                    .FirstOrDefault(e => e.Name.LocalName == "EventData")?
                    .Elements()
                    .Select(d =>
                    {
                        string? n = d.Attribute("Name")?.Value;
                        string v = (d.Value ?? "").Trim();
                        if (string.IsNullOrWhiteSpace(v)) return null;
                        return string.IsNullOrWhiteSpace(n) ? v : $"{n}={v}";
                    })
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Take(5)
                    .ToList();

                string summary = dataParts is { Count: > 0 }
                    ? string.Join(", ", dataParts!)
                    : $"EventID {eventId} ({source})";
                if (summary.Length > 140) summary = summary.Substring(0, 140) + "...";

                if (!string.IsNullOrWhiteSpace(source) || eventId > 0)
                {
                    list.Add(new SystemEventSummary(timeLocal, source, eventId, level, summary));
                }
            }
        }
        catch
        {
            // Return whatever parsed cleanly.
        }

        return list;
    }
}
