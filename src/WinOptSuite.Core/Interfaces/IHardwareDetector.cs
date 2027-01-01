using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Interfaces;

public interface IHardwareDetector
{
    Task<HardwareProfile> DetectAsync(CancellationToken cancellationToken = default);
    RamInfo GetCurrentRamInfo();
    int GetCurrentCpuUsagePercent();
    bool IsOnAcPower();
}
