namespace WinOptSuite.Core.Services;

/// <summary>
/// Pure helper computing CPU usage percentage from consecutive Win32 GetSystemTimes counters.
/// Note: Win32 kernelTime includes idleTime.
/// </summary>
public static class CpuUsageCalculator
{
    public static int ComputeUsagePercent(
        ulong prevIdle,
        ulong prevKernel,
        ulong prevUser,
        ulong curIdle,
        ulong curKernel,
        ulong curUser)
    {
        if (curKernel < prevKernel || curUser < prevUser || curIdle < prevIdle)
        {
            return 0;
        }

        ulong idleDelta = curIdle - prevIdle;
        ulong kernelDelta = curKernel - prevKernel;
        ulong userDelta = curUser - prevUser;
        ulong totalDelta = kernelDelta + userDelta;

        if (totalDelta == 0 || idleDelta >= totalDelta)
        {
            return 0;
        }

        ulong busyDelta = totalDelta - idleDelta;
        int percent = (int)Math.Round(busyDelta * 100.0 / totalDelta);
        return WinOptSuite.Core.CompatMath.Clamp(percent, 0, 100);
    }
}
