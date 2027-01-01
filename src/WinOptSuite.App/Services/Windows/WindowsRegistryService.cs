using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsRegistryService : IRegistryService
{
    private const uint WM_SETTINGCHANGE = 0x001A;
    private const uint SMTO_ABORTIFHUNG = 0x0002;
    private const uint SPI_SETANIMATION = 0x0049;
    private const uint SPIF_UPDATEINIFILE = 0x01;
    private const uint SPIF_SENDCHANGE = 0x02;
    private static readonly IntPtr HWND_BROADCAST = new(0xffff);

    [StructLayout(LayoutKind.Sequential)]
    private struct ANIMATIONINFO
    {
        public uint cbSize;
        public int iMinAnimate;
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hWnd,
        uint Msg,
        UIntPtr wParam,
        string lParam,
        uint fuFlags,
        uint uTimeout,
        out UIntPtr lpdwResult);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(
        uint uiAction,
        uint uiParam,
        ref ANIMATIONINFO pvParam,
        uint fWinIni);

    public bool SubKeyExists(RegistryHiveType hive, string keyPath)
    {
        using var baseKey = OpenBase(hive);
        using var subKey = baseKey.OpenSubKey(keyPath, writable: false);
        return subKey is not null;
    }

    public RegistryValueReadResult ReadValue(RegistryHiveType hive, string keyPath, string valueName)
    {
        using var baseKey = OpenBase(hive);
        using var subKey = baseKey.OpenSubKey(keyPath, writable: false);
        if (subKey is null)
        {
            return new RegistryValueReadResult { Exists = false };
        }

        object? raw = subKey.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (raw is null)
        {
            return new RegistryValueReadResult { Exists = false };
        }

        var kind = subKey.GetValueKind(valueName);
        return kind switch
        {
            RegistryValueKind.DWord => new RegistryValueReadResult { Exists = true, Kind = RegistryKind.DWord, DWordValue = Convert.ToInt32(raw) },
            RegistryValueKind.QWord => new RegistryValueReadResult { Exists = true, Kind = RegistryKind.QWord, QWordValue = Convert.ToInt64(raw) },
            RegistryValueKind.ExpandString => new RegistryValueReadResult { Exists = true, Kind = RegistryKind.ExpandString, StringValue = raw.ToString() },
            RegistryValueKind.Binary => new RegistryValueReadResult { Exists = true, Kind = RegistryKind.Binary, BinaryValue = raw as byte[] },
            _ => new RegistryValueReadResult { Exists = true, Kind = RegistryKind.String, StringValue = raw.ToString() }
        };
    }

    public void WriteValue(
        RegistryHiveType hive,
        string keyPath,
        string valueName,
        RegistryKind kind,
        int? dwordValue = null,
        string? stringValue = null,
        long? qwordValue = null,
        byte[]? binaryValue = null)
    {
        using var baseKey = OpenBase(hive);
        using var subKey = baseKey.CreateSubKey(keyPath, writable: true)
            ?? throw new InvalidOperationException($"Unable to open or create key: {hive}\\{keyPath}");

        switch (kind)
        {
            case RegistryKind.DWord:
                subKey.SetValue(valueName, dwordValue ?? 0, RegistryValueKind.DWord);
                break;
            case RegistryKind.QWord:
                subKey.SetValue(valueName, qwordValue ?? 0L, RegistryValueKind.QWord);
                break;
            case RegistryKind.ExpandString:
                subKey.SetValue(valueName, stringValue ?? "", RegistryValueKind.ExpandString);
                break;
            case RegistryKind.Binary:
                subKey.SetValue(valueName, binaryValue ?? Array.Empty<byte>(), RegistryValueKind.Binary);
                break;
            default:
                subKey.SetValue(valueName, stringValue ?? "", RegistryValueKind.String);
                break;
        }
    }

    public void DeleteValue(RegistryHiveType hive, string keyPath, string valueName)
    {
        using var baseKey = OpenBase(hive);
        using var subKey = baseKey.OpenSubKey(keyPath, writable: true);
        subKey?.DeleteValue(valueName, throwOnMissingValue: false);
    }

    public void DeleteSubKeyTree(RegistryHiveType hive, string keyPath)
    {
        using var baseKey = OpenBase(hive);
        baseKey.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false);
    }

    public void BroadcastSettingsChanged()
    {
        try
        {
            var minAnimate = ReadValue(RegistryHiveType.Hkcu, @"Control Panel\Desktop\WindowMetrics", "MinAnimate");
            var animInfo = new ANIMATIONINFO
            {
                cbSize = (uint)Marshal.SizeOf<ANIMATIONINFO>(),
                iMinAnimate = minAnimate.Exists && minAnimate.StringValue == "0" ? 0 : 1
            };
            SystemParametersInfo(SPI_SETANIMATION, animInfo.cbSize, ref animInfo, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);

            SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, UIntPtr.Zero, "Policy", SMTO_ABORTIFHUNG, 1000, out _);
            SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, UIntPtr.Zero, "Desktop", SMTO_ABORTIFHUNG, 1000, out _);
        }
        catch
        {
            // Non-fatal UI refresh broadcast.
        }
    }

    public void RestartExplorer()
    {
        try
        {
            foreach (var proc in Process.GetProcessesByName("explorer"))
            {
                try
                {
                    proc.Kill();
                    proc.WaitForExit(3000);
                }
                catch
                {
                    // Ignore individual kill races.
                }
                finally
                {
                    proc.Dispose();
                }
            }

            if (Process.GetProcessesByName("explorer").Length == 0)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    UseShellExecute = true
                });
            }
        }
        catch
        {
            // Non-fatal if Explorer auto-restarts on its own.
        }
    }

    private static RegistryKey OpenBase(RegistryHiveType hive) => hive switch
    {
        RegistryHiveType.Hklm => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64),
        _ => RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64)
    };
}
