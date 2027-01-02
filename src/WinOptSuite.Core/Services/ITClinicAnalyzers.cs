using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Services;

public enum WingetPreset
{
    OfficeEssentials,
    GamingPack,
    DevPack
}

public static class WingetCatalog
{
    public static readonly IReadOnlyList<WingetAppEntry> CommonApps = new List<WingetAppEntry>
    {
        new("7zip.7zip", "7-Zip", "Utilities", "Open-source file archiver (ZIP / 7Z / RAR)"),
        new("Google.Chrome", "Google Chrome", "Browser", "Google Chrome web browser"),
        new("Mozilla.Firefox", "Mozilla Firefox", "Browser", "Privacy-focused open-source browser"),
        new("LINE.LINE", "LINE", "Communication", "LINE desktop messenger"),
        new("Discord.Discord", "Discord", "Gaming", "Voice & community chat for gamers"),
        new("Valve.Steam", "Steam", "Gaming", "PC gaming platform & store"),
        new("VideoLAN.VLC", "VLC Media Player", "Media", "Cross-platform universal media player"),
        new("Daum.PotPlayer", "PotPlayer", "Media", "Lightweight hardware-accelerated media player"),
        new("Notepad++.Notepad++", "Notepad++", "Utilities", "Fast lightweight text & code editor"),
        new("voidtools.Everything", "Everything", "Utilities", "Instant local NTFS file search"),
        new("SumatraPDF.SumatraPDF", "SumatraPDF", "Office", "Ultra-fast lightweight PDF / eBook reader"),
        new("ShareX.ShareX", "ShareX", "Utilities", "Open-source screenshot & screen recorder"),
        new("TheDocumentFoundation.LibreOffice", "LibreOffice", "Office", "Free open-source Office suite"),
        new("Microsoft.VisualStudioCode", "Visual Studio Code", "Dev", "Lightweight code editor by Microsoft"),
        new("Git.Git", "Git for Windows", "Dev", "Distributed version control system"),
        new("CrystalDewWorld.CrystalDiskInfo", "CrystalDiskInfo", "Diagnostics", "Detailed SMART SSD/HDD health utility")
    };

    public static IReadOnlyList<string> GetPresetIds(WingetPreset preset) => preset switch
    {
        WingetPreset.OfficeEssentials => new[]
        {
            "Google.Chrome", "7zip.7zip", "LINE.LINE", "voidtools.Everything", "SumatraPDF.SumatraPDF", "VideoLAN.VLC"
        },
        WingetPreset.GamingPack => new[]
        {
            "Discord.Discord", "Valve.Steam", "7zip.7zip", "Daum.PotPlayer", "ShareX.ShareX", "CrystalDewWorld.CrystalDiskInfo"
        },
        WingetPreset.DevPack => new[]
        {
            "Microsoft.VisualStudioCode", "Git.Git", "Notepad++.Notepad++", "7zip.7zip", "voidtools.Everything", "Mozilla.Firefox"
        },
        _ => Array.Empty<string>()
    };
}

public static class ProfileSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(OptimizationProfile profile) =>
        JsonSerializer.Serialize(profile, Options);

    public static OptimizationProfile? Deserialize(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<OptimizationProfile>(json, Options);
        }
        catch
        {
            return null;
        }
    }
}

public static class CliArgumentParser
{
    public static CliLaunchOptions Parse(string[] args)
    {
        bool tray = false;
        bool dryRun = false;
        bool silent = false;
        OptimizationMode? applyMode = null;
        string? profilePath = null;

        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i].Trim();
            if (a.Equals("--tray", StringComparison.OrdinalIgnoreCase))
            {
                tray = true;
            }
            else if (a.Equals("--dry-run", StringComparison.OrdinalIgnoreCase))
            {
                dryRun = true;
            }
            else if (a.Equals("--silent", StringComparison.OrdinalIgnoreCase))
            {
                silent = true;
            }
            else if (a.Equals("--apply", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                string modeArg = args[++i].Trim().ToLowerInvariant();
                applyMode = modeArg switch
                {
                    "laptop8gb" or "laptop" => OptimizationMode.Laptop8Gb,
                    "desktop" or "desktopperformance" => OptimizationMode.DesktopPerformance,
                    "esports" or "gaming" or "esportsgaming" => OptimizationMode.EsportsGaming,
                    "safe" => OptimizationMode.Safe,
                    _ => null
                };
            }
            else if (a.Equals("--profile", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                profilePath = args[++i].Trim();
            }
        }

        return new CliLaunchOptions(tray, dryRun, silent, applyMode, profilePath);
    }
}

public static class DriverStoreParser
{
    // Strictly never flag inbox/critical daily hardware classes as cleanup candidates.
    private static readonly HashSet<string> ProtectedClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Printer", "PrintQueue", "SmartCardReader", "Bluetooth", "Biometric", "Net", "HDC", "SCSIAdapter", "DiskDrive"
    };

    public static IReadOnlyList<DriverPackageInfo> ParsePnpUtilOutput(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return Array.Empty<DriverPackageInfo>();
        }

        var rawPackages = new List<DriverPackageInfo>();
        string published = "";
        string original = "";
        string provider = "";
        string className = "";
        string version = "";
        DateTime? date = null;

        void Flush()
        {
            if (!string.IsNullOrWhiteSpace(published) && published.StartsWith("oem", StringComparison.OrdinalIgnoreCase))
            {
                rawPackages.Add(new DriverPackageInfo
                {
                    PublishedName = published.Trim(),
                    OriginalName = original.Trim(),
                    Provider = provider.Trim(),
                    ClassName = className.Trim(),
                    Version = version.Trim(),
                    DriverDate = date
                });
            }
            published = original = provider = className = version = "";
            date = null;
        }

        foreach (var rawLine in output.Split('\n'))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line))
            {
                Flush();
                continue;
            }

            int colon = line.IndexOf(':');
            if (colon <= 0) continue;

            string key = line[..colon].Trim().ToLowerInvariant();
            string val = line[(colon + 1)..].Trim();

            if (key.Contains("published name") || key.Contains("發行名稱") || key.Contains("公開名"))
            {
                if (!string.IsNullOrEmpty(published)) Flush();
                published = val;
            }
            else if (key.Contains("original name") || key.Contains("原始名稱") || key.Contains("元の名前"))
            {
                original = val;
            }
            else if (key.Contains("provider name") || key.Contains("提供者名稱") || key.Contains("プロバイダー名"))
            {
                provider = val;
            }
            else if (key.Contains("class name") || key.Contains("類別名稱") || key.Contains("クラス名"))
            {
                className = val;
            }
            else if (key.Contains("driver version") || key.Contains("驅動程式版本") || key.Contains("ドライバー バージョン"))
            {
                // Format: "05/12/2026 32.0.15.6614"
                string[] parts = val.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2)
                {
                    if (DateTime.TryParse(parts[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                    {
                        date = dt;
                    }
                    version = parts[^1];
                }
                else
                {
                    version = val;
                }
            }
        }
        Flush();

        // Group by OriginalName + Provider; only mark strictly older duplicates as superseded.
        var result = new List<DriverPackageInfo>();
        foreach (var group in rawPackages.GroupBy(p => $"{p.OriginalName}|{p.Provider}", StringComparer.OrdinalIgnoreCase))
        {
            var ordered = group
                .OrderByDescending(p => p.DriverDate ?? DateTime.MinValue)
                .ThenByDescending(p => ParseSortableVersion(p.Version))
                .ToList();

            bool isProtected = ordered.Any(p => ProtectedClasses.Contains(p.ClassName));
            for (int i = 0; i < ordered.Count; i++)
            {
                bool isOlderDuplicate = i > 0 && !isProtected && !string.IsNullOrWhiteSpace(ordered[i].OriginalName);
                result.Add(ordered[i] with { IsSupersededOlder = isOlderDuplicate });
            }
        }

        return result
            .OrderByDescending(p => p.IsSupersededOlder)
            .ThenBy(p => p.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.OriginalName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static Version ParseSortableVersion(string raw)
    {
        if (Version.TryParse(raw, out var v)) return v;
        return new Version(0, 0, 0, 0);
    }
}

public static class HealthAlertEvaluator
{
    public static IReadOnlyList<HealthAlertItem> Evaluate(LiveSystemSnapshot snapshot)
    {
        var alerts = new List<HealthAlertItem>();

        foreach (var d in snapshot.Drives)
        {
            if (d.TotalGb >= 20 && d.UsedPercent >= 90)
            {
                alerts.Add(new HealthAlertItem(
                    $"disk_low_{d.Name}",
                    "Warning",
                    "alert.disk_low",
                    new object[] { d.Name, d.FreeGb, 100 - d.UsedPercent }));
            }
        }

        foreach (var h in snapshot.DiskHealth)
        {
            if (h.RemainingLifePercent.HasValue && h.RemainingLifePercent.Value <= 20)
            {
                alerts.Add(new HealthAlertItem(
                    $"ssd_life_{h.Model}",
                    "Critical",
                    "alert.ssd_life_low",
                    new object[] { h.Model, h.RemainingLifePercent.Value }));
            }

            if (h.TemperatureC.HasValue && h.TemperatureC.Value >= 65)
            {
                alerts.Add(new HealthAlertItem(
                    $"ssd_temp_{h.Model}",
                    "Warning",
                    "alert.ssd_temp_high",
                    new object[] { h.Model, h.TemperatureC.Value }));
            }
        }

        if (snapshot.Battery.HasBattery && snapshot.Battery.HealthPercent.HasValue && snapshot.Battery.HealthPercent.Value <= 50)
        {
            alerts.Add(new HealthAlertItem(
                "battery_health_low",
                "Warning",
                "alert.battery_health_low",
                new object[] { snapshot.Battery.HealthPercent.Value }));
        }

        return alerts;
    }
}

public static class HealthReportBuilder
{
    public static string BuildHtml(HealthReportData data)
    {
        static string H(string? s) => WebUtility.HtmlEncode(s ?? "");

        var sb = new StringBuilder(4096);
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"zh-Hant\"><head><meta charset=\"utf-8\">");
        sb.AppendLine($"<title>WinOptSuite 電腦健檢報告 — {H(data.MachineName)}</title>");
        sb.AppendLine("<style>");
        sb.AppendLine("body{font-family:'Microsoft JhengHei UI','Segoe UI',sans-serif;background:#f8fafc;color:#0f172a;margin:0;padding:24px;}");
        sb.AppendLine(".wrap{max-width:960px;margin:0 auto;background:#fff;border-radius:12px;box-shadow:0 4px 20px rgba(15,23,42,.08);overflow:hidden;}");
        sb.AppendLine(".hdr{background:#0f172a;color:#fff;padding:20px 28px;display:flex;justify-content:space-between;align-items:center;}");
        sb.AppendLine(".hdr h1{margin:0;font-size:20px;} .hdr .meta{font-size:13px;color:#cbd5e1;text-align:right;}");
        sb.AppendLine(".sec{padding:18px 28px;border-bottom:1px solid #e2e8f0;} .sec h2{margin:0 0 12px;font-size:15px;color:#0e7490;}");
        sb.AppendLine(".grid{display:grid;grid-template-columns:repeat(3,1fr);gap:12px;}");
        sb.AppendLine(".card{background:#f8fafc;border:1px solid #e2e8f0;border-radius:8px;padding:12px;}");
        sb.AppendLine(".card .k{font-size:12px;color:#64748b;} .card .v{font-size:14px;font-weight:700;margin-top:4px;}");
        sb.AppendLine("table{width:100%;border-collapse:collapse;font-size:13px;} th,td{border:1px solid #e2e8f0;padding:8px 10px;text-align:left;} th{background:#f1f5f9;}");
        sb.AppendLine(".ok{color:#15803d;font-weight:700;} .warn{color:#b45309;font-weight:700;} .bad{color:#b91c1c;font-weight:700;}");
        sb.AppendLine(".ftr{padding:14px 28px;font-size:12px;color:#64748b;background:#f8fafc;text-align:center;}");
        sb.AppendLine("</style></head><body><div class=\"wrap\">");

        sb.AppendLine("<div class=\"hdr\"><div>");
        sb.AppendLine($"<h1>WinOptSuite 電腦健檢報告</h1><div>電腦名稱：{H(data.MachineName)}</div>");
        sb.AppendLine("</div><div class=\"meta\">");
        sb.AppendLine($"<div>版本：{H(data.AppVersion)}</div>");
        sb.AppendLine($"<div>產生時間：{data.GeneratedAtLocal:yyyy-MM-dd HH:mm:ss}</div>");
        sb.AppendLine("<div>Matt@it診療室</div>");
        sb.AppendLine("</div></div>");

        // Hardware summary
        sb.AppendLine("<div class=\"sec\"><h2>硬體與系統總覽</h2><div class=\"grid\">");
        sb.AppendLine($"<div class=\"card\"><div class=\"k\">作業系統</div><div class=\"v\">{H(data.Hardware.Os.Name)} ({H(data.Hardware.Os.DisplayVersion)})</div></div>");
        sb.AppendLine($"<div class=\"card\"><div class=\"k\">處理器 (CPU)</div><div class=\"v\">{H(data.Hardware.Cpu.Name)} ({data.Hardware.Cpu.PhysicalCores}C/{data.Hardware.Cpu.LogicalProcessors}T)</div></div>");
        sb.AppendLine($"<div class=\"card\"><div class=\"k\">記憶體 (RAM)</div><div class=\"v\">{data.Hardware.Ram.TotalGb:F1} GB（使用中 {data.Live.Ram.UsedPercent}%）</div></div>");
        string gpuName = data.Hardware.Gpus.FirstOrDefault()?.Name ?? "—";
        sb.AppendLine($"<div class=\"card\"><div class=\"k\">顯示卡 (GPU)</div><div class=\"v\">{H(gpuName)}</div></div>");
        string form = data.Hardware.Power.HasBattery ? "筆電（含電池）" : "桌機";
        string batHealth = data.Live.Battery.HealthPercent.HasValue ? $" / 電池健康度 {data.Live.Battery.HealthPercent.Value}%" : "";
        sb.AppendLine($"<div class=\"card\"><div class=\"k\">裝置類型與電池</div><div class=\"v\">{form}{batHealth}</div></div>");
        sb.AppendLine($"<div class=\"card\"><div class=\"k\">開機啟動項目</div><div class=\"v\">已啟用 {data.StartupEnabledCount} 項</div></div>");
        sb.AppendLine("</div></div>");

        // Drives
        sb.AppendLine("<div class=\"sec\"><h2>各磁碟機剩餘空間</h2><table><tr><th>磁碟機</th><th>可用空間</th><th>總容量</th><th>使用率</th></tr>");
        foreach (var d in data.Live.Drives)
        {
            string cls = d.UsedPercent >= 90 ? "bad" : d.UsedPercent >= 80 ? "warn" : "ok";
            sb.AppendLine($"<tr><td>{H(d.Name)} {H(d.Label)}</td><td>{d.FreeGb:F1} GB</td><td>{d.TotalGb:F1} GB</td><td class=\"{cls}\">{d.UsedPercent}%</td></tr>");
        }
        sb.AppendLine("</table></div>");

        // Disk Health
        sb.AppendLine("<div class=\"sec\"><h2>SSD / 硬碟健康度（Storage Reliability）</h2><table><tr><th>型號</th><th>類型</th><th>剩餘壽命</th><th>溫度</th><th>通電時數</th><th>讀/寫錯誤</th></tr>");
        foreach (var h in data.Live.DiskHealth)
        {
            string life = h.RemainingLifePercent.HasValue ? $"{h.RemainingLifePercent.Value}%" : "—";
            string temp = h.TemperatureC.HasValue ? $"{h.TemperatureC.Value} °C" : "—";
            string hrs = h.PowerOnHours.HasValue ? $"{h.PowerOnHours.Value} h" : "—";
            string err = (h.ReadErrors.HasValue || h.WriteErrors.HasValue) ? $"{h.ReadErrors ?? 0}/{h.WriteErrors ?? 0}" : "—";
            sb.AppendLine($"<tr><td>{H(h.Model)}</td><td>{h.MediaType}</td><td>{life}</td><td>{temp}</td><td>{hrs}</td><td>{err}</td></tr>");
        }
        sb.AppendLine("</table></div>");

        // BSOD & Critical Events
        sb.AppendLine("<div class=\"sec\"><h2>藍屏紀錄（Minidump）與近期系統重大錯誤</h2>");
        if (data.RecentMinidumps.Count == 0)
        {
            sb.AppendLine("<p class=\"ok\">✓ 未發現近期藍屏傾印檔（C:\\Windows\\Minidump）。</p>");
        }
        else
        {
            sb.AppendLine($"<p class=\"bad\">⚠ 發現 {data.RecentMinidumps.Count} 個藍屏傾印檔：{H(string.Join(", ", data.RecentMinidumps.Take(5)))}</p>");
        }

        if (data.RecentCriticalEvents.Count > 0)
        {
            sb.AppendLine("<table><tr><th>時間</th><th>等級</th><th>來源</th><th>ID</th><th>摘要</th></tr>");
            foreach (var ev in data.RecentCriticalEvents.Take(10))
            {
                sb.AppendLine($"<tr><td>{ev.TimeLocal:yyyy-MM-dd HH:mm}</td><td>{H(ev.Level)}</td><td>{H(ev.Source)}</td><td>{ev.EventId}</td><td>{H(ev.Message)}</td></tr>");
            }
            sb.AppendLine("</table>");
        }
        else
        {
            sb.AppendLine("<p class=\"ok\">✓ 近 7 天內無重大系統錯誤事件。</p>");
        }
        sb.AppendLine("</div>");

        sb.AppendLine("<div class=\"ftr\">Generated by WinOptSuite · Matt@it診療室 · Pure Native Windows Diagnostics (Zero WinRing0)</div>");
        sb.AppendLine("</div></body></html>");
        return sb.ToString();
    }
}
