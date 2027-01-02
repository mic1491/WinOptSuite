using System.Text.RegularExpressions;

namespace WinOptSuite.Core.Services;

public static class CrashDiagnosticsAdvisor
{
    private static readonly HashSet<string> ProtectedSystemProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Idle", "smss", "csrss", "wininit", "winlogon",
        "services", "lsass", "svchost", "dwm", "fontdrvhost", "MsMpEng", "NisSrv"
    };

    private static readonly Regex HexCodeRegex = new(@"0x[0-9a-fA-F]{1,8}", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool IsProtectedSystemProcess(string? processName) =>
        string.IsNullOrWhiteSpace(processName) || ProtectedSystemProcesses.Contains(processName!.Trim());

    public static string ExtractBugCheckCode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "UNKNOWN";
        }

        var match = HexCodeRegex.Match(text);
        return match.Success ? match.Value.ToUpperInvariant() : "UNKNOWN";
    }

    public static string DiagnoseEvent(string source, int eventId, string? message)
    {
        if (eventId == 41 && source.IndexOf("Kernel-Power", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return "異常斷電或強制重開機（Kernel-Power 41）：常見於電源供應器不穩、過熱保護、超頻不穩或按電源鍵強制關機。";
        }

        if (source.IndexOf("WHEA", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return "硬體層級錯誤（WHEA-Logger）：常見於 CPU 降壓/超頻不穩、記憶體 XMP/EXPO 錯誤、PCIe 接觸不良或 SSD 異常。";
        }

        string code = ExtractBugCheckCode(message);
        return DiagnoseBugCheckCode(code);
    }

    public static string DiagnoseBugCheckCode(string? rawCode)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            return "藍屏重啟（BugCheck）：建議檢查近期更新的驅動程式與硬體溫度。";
        }

        string norm = rawCode!.Trim().ToUpperInvariant();
        if (norm.StartsWith("0X", StringComparison.Ordinal))
        {
            norm = "0x" + norm.Substring(2).TrimStart('0').PadLeft(2, '0');
        }

        return norm switch
        {
            "0x1A" => "MEMORY_MANAGEMENT（0x1A）：記憶體異常，建議檢查 RAM 金手指、XMP/EXPO 設定或執行記憶體檢測。",
            "0x0A" or "0xD1" => "IRQL_NOT_LESS_OR_EQUAL / DRIVER_IRQL（0x0A/0xD1）：驅動程式衝突或記憶體位址錯誤，建議更新網卡／顯卡驅動。",
            "0x3B" => "SYSTEM_SERVICE_EXCEPTION（0x3B）：系統服務或顯卡／防毒驅動異常，建議更新顯卡驅動並執行 SFC / DISM。",
            "0x50" => "PAGE_FAULT_IN_NONPAGED_AREA（0x50）：記憶體或 SSD／防毒驅動讀寫異常。",
            "0x7E" or "0x8E" => "SYSTEM_THREAD_EXCEPTION（0x7E/0x8E）：核心驅動程式發生例外，常見於過舊驅動或 BIOS 相容性問題。",
            "0x9F" => "DRIVER_POWER_STATE_FAILURE（0x9F）：驅動程式在休眠／睡眠切換時卡死，常見於筆電顯卡或網卡驅動。",
            "0x116" or "0x119" => "VIDEO_TDR_FAILURE / SCHEDULER（0x116/0x119）：顯示卡驅動無回應重設，建議用 DDU 乾淨重裝顯卡驅動並檢查顯卡溫度。",
            "0x124" => "WHEA_UNCORRECTABLE_ERROR（0x124）：嚴重硬體錯誤（CPU 電壓／散熱／主機板或 NVMe SSD 異常）。",
            "0x133" => "DPC_WATCHDOG_VIOLATION（0x133）：驅動回應超時，常見於 NVMe SSD 韌體、Wi-Fi 網卡或顯卡驅動。",
            "0xEF" => "CRITICAL_PROCESS_DIED（0xEF）：Windows 核心系統程序異常中止，建議執行 DISM / SFC 並檢查系統碟健康度。",
            "0x139" => "KERNEL_SECURITY_CHECK_FAILURE（0x139）：核心資料結構損毀，常見於記憶體錯誤或舊版反作弊／系統驅動。",
            _ => $"藍屏代碼 {rawCode}：建議更新晶片組與顯卡驅動、執行 SFC / DISM 修復並檢查記憶體與磁碟健康度。"
        };
    }
}
