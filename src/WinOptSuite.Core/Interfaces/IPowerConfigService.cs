using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Interfaces;

public interface IPowerConfigService
{
    Task<ActionSnapshot> CaptureSnapshotAsync(PowerActionType actionType, CancellationToken cancellationToken = default);
    Task<string> ApplyAsync(PowerActionType actionType, AppSettings settings, CancellationToken cancellationToken = default);
    Task RestoreAsync(ActionSnapshot snapshot, CancellationToken cancellationToken = default);
    Task ApplyLaptopPowerModeAsync(bool onAcPower, CancellationToken cancellationToken = default);
    Task<bool> IsHibernateEnabledAsync(CancellationToken cancellationToken = default);
}
