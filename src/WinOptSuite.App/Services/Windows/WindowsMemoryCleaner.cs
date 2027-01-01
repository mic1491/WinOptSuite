using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsMemoryCleaner : IMemoryCleaner
{
    private const int SystemMemoryListInformation = 80;
    private const int MemoryPurgeStandbyList = 4;
    private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
    private const uint TOKEN_QUERY = 0x0008;
    private const uint SE_PRIVILEGE_ENABLED = 0x00000002;
    private const string SE_PROF_SINGLE_PROCESS_NAME = "SeProfileSingleProcessPrivilege";

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_PRIVILEGES
    {
        public uint PrivilegeCount;
        public LUID Luid;
        public uint Attributes;
    }

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    [DllImport("ntdll.dll", SetLastError = true)]
    private static extern int NtSetSystemInformation(int SystemInformationClass, ref int SystemInformation, int SystemInformationLength);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern bool LookupPrivilegeValue(string? lpSystemName, string lpName, out LUID lpLuid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAllPrivileges, ref TOKEN_PRIVILEGES NewState, uint BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    private readonly IHardwareDetector _hardwareDetector;

    public WindowsMemoryCleaner(IHardwareDetector hardwareDetector)
    {
        _hardwareDetector = hardwareDetector;
    }

    public Task<MemoryCleanResult> CleanAsync(MemoryCleanTrigger trigger, bool cleanStandbyList, CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            var before = _hardwareDetector.GetCurrentRamInfo();
            int trimmed = 0;

            foreach (var proc in Process.GetProcesses())
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (proc.Id <= 4)
                    {
                        continue;
                    }

                    if (EmptyWorkingSet(proc.Handle))
                    {
                        trimmed++;
                    }
                }
                catch
                {
                    // Protected/system processes throw AccessDenied; skip safely.
                }
                finally
                {
                    proc.Dispose();
                }
            }

            bool standbyPurged = false;
            if (cleanStandbyList && ElevationHelper.IsAdministrator())
            {
                standbyPurged = TryPurgeStandbyList();
            }

            var after = _hardwareDetector.GetCurrentRamInfo();
            double freedMb = Math.Max(0, (after.AvailableGb - before.AvailableGb) * 1024d);

            return new MemoryCleanResult
            {
                TimestampUtc = DateTime.UtcNow,
                BeforeUsedPercent = before.UsedPercent,
                AfterUsedPercent = after.UsedPercent,
                FreedMb = Math.Round(freedMb, 1),
                ProcessesTrimmed = trimmed,
                StandbyPurged = standbyPurged,
                TriggerSource = trigger,
                Message = $"RAM {before.UsedPercent}% -> {after.UsedPercent}%"
            };
        }, cancellationToken);

    private static bool TryPurgeStandbyList()
    {
        try
        {
            if (!EnablePrivilege(SE_PROF_SINGLE_PROCESS_NAME))
            {
                return false;
            }

            int command = MemoryPurgeStandbyList;
            int status = NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int));
            return status == 0;
        }
        catch
        {
            return false;
        }
    }

    private static bool EnablePrivilege(string privilegeName)
    {
        if (!OpenProcessToken(Process.GetCurrentProcess().Handle, TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out var tokenHandle))
        {
            return false;
        }

        try
        {
            if (!LookupPrivilegeValue(null, privilegeName, out var luid))
            {
                return false;
            }

            var tp = new TOKEN_PRIVILEGES
            {
                PrivilegeCount = 1,
                Luid = luid,
                Attributes = SE_PRIVILEGE_ENABLED
            };

            return AdjustTokenPrivileges(tokenHandle, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
        }
        finally
        {
            CloseHandle(tokenHandle);
        }
    }
}
