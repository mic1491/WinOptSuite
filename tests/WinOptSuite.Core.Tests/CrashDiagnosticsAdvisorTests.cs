using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.Core.Tests;

public sealed class CrashDiagnosticsAdvisorTests
{
    [Theory]
    [InlineData("System", true)]
    [InlineData("lsass", true)]
    [InlineData("csrss", true)]
    [InlineData("svchost", true)]
    [InlineData("MsMpEng", true)]
    [InlineData("notepad", false)]
    [InlineData("chrome", false)]
    [InlineData("excel", false)]
    public void IsProtectedSystemProcess_ProtectsCoreWindowsProcesses(string name, bool expected)
    {
        Assert.Equal(expected, CrashDiagnosticsAdvisor.IsProtectedSystemProcess(name));
    }

    [Theory]
    [InlineData("The computer has rebooted from a bugcheck. The bugcheck was: 0x00000116 (0x0, 0x0)", "0X00000116")]
    [InlineData("Stop code 0x1a memory error", "0X1A")]
    [InlineData("No hex code present", "UNKNOWN")]
    public void ExtractBugCheckCode_ExtractsExpectedCode(string message, string expected)
    {
        Assert.Equal(expected, CrashDiagnosticsAdvisor.ExtractBugCheckCode(message));
    }

    [Fact]
    public void DiagnoseEvent_RecognizesKernelPowerWheaAndBugChecks()
    {
        var kp = CrashDiagnosticsAdvisor.DiagnoseEvent("Microsoft-Windows-Kernel-Power", 41, "");
        Assert.Contains("Kernel-Power 41", kp);

        var whea = CrashDiagnosticsAdvisor.DiagnoseEvent("Microsoft-Windows-WHEA-Logger", 18, "");
        Assert.Contains("WHEA", whea);

        var gpu = CrashDiagnosticsAdvisor.DiagnoseBugCheckCode("0x00000116");
        Assert.Contains("VIDEO_TDR_FAILURE", gpu);

        var mem = CrashDiagnosticsAdvisor.DiagnoseBugCheckCode("0x0000001A");
        Assert.Contains("MEMORY_MANAGEMENT", mem);
    }

    [Fact]
    public void NewV2Tweaks_ExistAndAreReversible()
    {
        string[] expectedIds =
        {
            "priv_win11_recall_off",
            "ux_show_file_extensions",
            "ux_disable_lockscreen_ads",
            "ux_disable_aero_shake",
            "wu_enterprise_security_policy"
        };

        var byId = TweakCatalog.All.ToDictionary(t => t.Id);
        foreach (var id in expectedIds)
        {
            Assert.True(byId.ContainsKey(id), $"Missing tweak: {id}");
            Assert.True(byId[id].Reversible, $"Tweak must be reversible: {id}");
            Assert.Equal(TweakRisk.Safe, byId[id].Risk);
        }

        Assert.True(byId.ContainsKey("pwr_laptop_force_hibernate_disable_sleep"));
        Assert.True(byId["pwr_laptop_force_hibernate_disable_sleep"].Reversible);

        var laptop = new HardwareProfile
        {
            Power = new PowerChassisInfo { FormFactor = FormFactor.Laptop, HasBattery = true }
        };
        var desktop = new HardwareProfile
        {
            Power = new PowerChassisInfo { FormFactor = FormFactor.Desktop, HasBattery = false }
        };

        var laptopEval = HardwareAdvisor.EvaluateTweaks(OptimizationMode.Laptop8Gb, laptop, TweakCatalog.All)
            .First(e => e.Definition.Id == "pwr_laptop_force_hibernate_disable_sleep");
        var desktopEval = HardwareAdvisor.EvaluateTweaks(OptimizationMode.DesktopPerformance, desktop, TweakCatalog.All)
            .First(e => e.Definition.Id == "pwr_laptop_force_hibernate_disable_sleep");

        Assert.True(laptopEval.IsApplicable);
        Assert.False(laptopEval.IsRecommendedChecked);
        Assert.False(desktopEval.IsApplicable);
    }
}
