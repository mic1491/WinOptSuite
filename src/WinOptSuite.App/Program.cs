using System.IO.Pipes;
using System.Net;
using System.Runtime.Versioning;
using System.Text;
using System.Windows.Forms;
using WinOptSuite.App.Services.Windows;
using WinOptSuite.App.UI;
using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.App;

[SupportedOSPlatform("windows")]
internal static class Program
{
    private const string MutexName = @"Local\WinOptSuite.SingleInstance.Mutex";

    [STAThread]
    private static void Main(string[] args)
    {
        // Ensure HTTPS (GitHub Release update check) always supports TLS 1.2+ on .NET Framework 4.8.
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }
        catch { }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => LogCrash("UIThreadException", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            LogCrash("AppDomainUnhandled", e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject?.ToString() ?? "Unknown crash"));
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            LogCrash("UnobservedTask", e.Exception);
            e.SetObserved();
        };

        var cli = CliArgumentParser.Parse(args);

        var settingsStore = new JsonSettingsStore(JsonSettingsStore.DefaultPath);
        var backupStore = new JsonBackupStore(JsonBackupStore.DefaultPath);
        var settings = settingsStore.Load();
        if (cli.DryRun)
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

        // Headless unattended CLI mode: WinOptSuite.exe --apply safe --silent [--dry-run]
        // or: WinOptSuite.exe --profile "path\to\profile.json" --silent
        if (cli.SilentApply && (cli.ApplyMode.HasValue || !string.IsNullOrWhiteSpace(cli.ImportProfilePath)))
        {
            RunSilentCliAsync(
                cli,
                settings,
                localization,
                hardwareDetector,
                registryService,
                serviceControl,
                powerConfig,
                restorePoints,
                tempCleanup,
                backupStore).GetAwaiter().GetResult();
            return;
        }

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            if (!cli.StartHiddenInTray)
            {
                SignalExistingInstance();
            }
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var memoryCleaner = new WindowsMemoryCleaner(hardwareDetector);
        var startupManager = new WindowsStartupManager();
        var appxManager = new WindowsAppxManager();
        var autostartTask = new WindowsAutostartTaskService();
        using var liveMonitor = new WindowsLiveMonitorService(hardwareDetector);
        var maintenanceService = new WindowsMaintenanceService();
        var appUpdateService = new WindowsAppUpdateService();
        var itClinicService = new WindowsITClinicService();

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
            itClinicService,
            localization,
            settings,
            cli.StartHiddenInTray,
            cli.DryRun);

        Application.Run(context);
    }

    private static async Task RunSilentCliAsync(
        CliLaunchOptions cli,
        AppSettings settings,
        LocalizationService localization,
        WindowsHardwareDetector hardwareDetector,
        WindowsRegistryService registryService,
        WindowsServiceControlService serviceControl,
        WindowsPowerConfigService powerConfig,
        WindowsRestorePointService restorePoints,
        WindowsTempCleanupService tempCleanup,
        JsonBackupStore backupStore)
    {
        var profile = await hardwareDetector.DetectAsync();
        OptimizationMode mode = cli.ApplyMode ?? HardwareAdvisor.RecommendMode(profile);
        IReadOnlyList<TweakDefinition> selected;

        if (!string.IsNullOrWhiteSpace(cli.ImportProfilePath) && File.Exists(cli.ImportProfilePath))
        {
            var imported = ProfileSerializer.Deserialize(File.ReadAllText(cli.ImportProfilePath));
            if (imported is not null)
            {
                mode = imported.Mode;
                settings.DesktopMonitorTimeoutMinutes = imported.DesktopMonitorTimeoutMinutes;
                settings.DesktopSleepTimeoutMinutes = imported.DesktopSleepTimeoutMinutes;
                var idSet = new HashSet<string>(imported.SelectedTweakIds, StringComparer.OrdinalIgnoreCase);
                selected = TweakCatalog.All.Where(t => idSet.Contains(t.Id)).ToList();
            }
            else
            {
                selected = HardwareAdvisor.EvaluateTweaks(mode, profile, TweakCatalog.All)
                    .Where(e => e.IsRecommendedChecked)
                    .Select(e => e.Definition)
                    .ToList();
            }
        }
        else
        {
            selected = HardwareAdvisor.EvaluateTweaks(mode, profile, TweakCatalog.All)
                .Where(e => e.IsRecommendedChecked)
                .Select(e => e.Definition)
                .ToList();
        }

        var engine = new TweakExecutionEngine(
            registryService,
            serviceControl,
            powerConfig,
            restorePoints,
            tempCleanup,
            backupStore,
            localization);

        await engine.ApplyAsync(mode, selected, settings, cli.DryRun, progress: null);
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

    private static void LogCrash(string source, Exception ex)
    {
        try
        {
            string logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WinOptSuite",
                "logs");
            Directory.CreateDirectory(logDir);
            string logPath = Path.Combine(logDir, "crash.log");
            string entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] {ex}\r\n{new string('-', 60)}\r\n";
            File.AppendAllText(logPath, entry, Encoding.UTF8);

            if (source == "UIThreadException")
            {
                MessageBox.Show(
                    $"WinOptSuite 發生未預期的錯誤，已自動記錄至：\n{logPath}\n\n{ex.Message}",
                    "WinOptSuite — Matt@it診療室",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }
        catch
        {
            // Never throw from the crash logger itself.
        }
    }
}
