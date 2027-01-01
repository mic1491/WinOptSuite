using System.Management;
using System.Runtime.Versioning;
using WinOptSuite.Core.Interfaces;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsRestorePointService : IRestorePointService
{
    public Task<RestorePointResult> CreateRestorePointAsync(string description, CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            if (!ElevationHelper.IsAdministrator())
            {
                return new RestorePointResult(false, "Administrator privileges required.");
            }

            try
            {
                var scope = new ManagementScope(@"\\.\root\default");
                scope.Connect();
                using var restoreClass = new ManagementClass(scope, new ManagementPath("SystemRestore"), null);
                using var inParams = restoreClass.GetMethodParameters("CreateRestorePoint");
                inParams["Description"] = description.Length > 100 ? description[..100] : description;
                inParams["RestorePointType"] = (uint)12; // MODIFY_SETTINGS
                inParams["EventType"] = (uint)100;       // BEGIN_SYSTEM_CHANGE

                using var outParams = restoreClass.InvokeMethod("CreateRestorePoint", inParams, null);
                uint returnValue = Convert.ToUInt32(outParams["ReturnValue"] ?? 1);
                if (returnValue == 0)
                {
                    return new RestorePointResult(true, description);
                }

                // 1058 = service disabled, 0x422 etc.
                return new RestorePointResult(false, $"WMI ReturnValue={returnValue} (System Restore may be disabled or created within the last 24h)");
            }
            catch (Exception ex)
            {
                return new RestorePointResult(false, ex.Message);
            }
        }, cancellationToken);
}
