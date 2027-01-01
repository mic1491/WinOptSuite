using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Windows.Forms;
using WinOptSuite.App.Services.Windows;
using WinOptSuite.App.UI;
using WinOptSuite.Core.Services;

namespace WinOptSuite.App;

[SupportedOSPlatform("windows")]
internal static class Program
{
    private const string MutexName = @"Local\WinOptSuite.SingleInstance.Mutex";

    [STAThread]
    private static void Main(string[] args)
    {
        bool startHiddenInTray = args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
        bool initialDryRun = args.Any(a => string.Equals(a, "--dry-run", StringComparison.OrdinalIgnoreCase));

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            if (!startHiddenInTray)
            {
                SignalExistingInstance();
            }
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        var settingsStore = new JsonSettingsStore(JsonSettingsStore.DefaultPath);
        var backupStore = new JsonBackupStore(JsonBackupStore.DefaultPath);
        var settings = settingsStore.Load();
        if (initialDryRun)
        {
            settings.DryRunMode = true;
        }

        var localization = new LocalizationService(settings.Language);
        var hardwareDetector = new WindowsHardwareDetector();
        var registryService = new WindowsRegistryService();
        var serviceControl = new WindowsServiceControlService();
        var powerConfig = new WindowsPowerConfigService();
        var restorePoints = new WindowsRestorePointService();
        var tempCleanup = new WindowsTempCleanupService();
        var memoryCleaner = new WindowsMemoryCleaner(hardwareDetector);
        var startupManager = new WindowsStartupManager();
        var appxManager = new WindowsAppxManager();
        var autostartTask = new WindowsAutostartTaskService();
        using var liveMonitor = new WindowsLiveMonitorService(hardwareDetector);
        var maintenanceService = new WindowsMaintenanceService();
        var appUpdateService = new WindowsAppUpdateService();

        using var context = new TrayApplicationContext(
            hardwareDetector,
            registryService,
            serviceControl,
            powerConfig,
            restorePoints,
            tempCleanup,
            backupStore,
            settingsStore,
            memoryCleaner,
            startupManager,
            appxManager,
            autostartTask,
            liveMonitor,
            maintenanceService,
            appUpdateService,
            localization,
            settings,
            startHiddenInTray,
            initialDryRun);

        Application.Run(context);
    }

    private static void SignalExistingInstance()
    {
        try
        {
            using var client = new NamedPipeClientStream(".", TrayApplicationContext.PipeName, PipeDirection.Out);
            client.Connect(timeout: 1200);
        }
        catch
        {
            // Existing instance may be starting or exiting; ignore.
        }
    }
}
