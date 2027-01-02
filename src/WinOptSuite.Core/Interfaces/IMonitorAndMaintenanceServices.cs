using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Interfaces;

public interface ILiveMonitorService : IDisposable
{
    Task<LiveSystemSnapshot> CaptureSnapshotAsync(bool refreshSlowStorageAndBattery, CancellationToken cancellationToken = default);
}

public interface IMaintenanceService
{
    Task<(bool Succeeded, string Summary)> ResetWindowsUpdateCacheAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> ApplyDnsPresetAsync(DnsPreset preset, IProgress<string>? progress = null, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> FlushDnsCacheAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> ResetNetworkStackAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> RunDismRestoreHealthAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> RunSfcScanNowAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default);
}
