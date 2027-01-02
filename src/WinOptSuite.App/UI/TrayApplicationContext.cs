using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.App.UI;

[SupportedOSPlatform("windows")]
public sealed class TrayApplicationContext : ApplicationContext
{
    public const string PipeName = "WinOptSuite.SingleInstance.Pipe";

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    private readonly IHardwareDetector _hardwareDetector;
    private readonly IRegistryService _registry;
    private readonly IServiceControlService _services;
    private readonly IPowerConfigService _power;
    private readonly IRestorePointService _restorePoints;
    private readonly ITempCleanupService _tempCleanup;
    private readonly IBackupStore _backupStore;
    private readonly ISettingsStore _settingsStore;
    private readonly IMemoryCleaner _memoryCleaner;
    private readonly IStartupManager _startupManager;
    private readonly IAppxManager _appxManager;
    private readonly IAutostartTaskService _autostartTask;
    private readonly ILiveMonitorService _liveMonitor;
    private readonly IMaintenanceService _maintenanceService;
    private readonly IAppUpdateService _appUpdateService;
    private readonly IITClinicService _itClinicService;
    private readonly ILocalizationService _loc;
    private readonly AppSettings _settings;
    private readonly bool _initialDryRun;

    private readonly TrayIconGenerator _iconGenerator = new();
    private readonly NotifyIcon _primaryNotifyIcon;
    private readonly NotifyIcon _cpuNotifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _cpuStatusItem;
    private readonly ToolStripMenuItem _ramStatusItem;
    private readonly ToolStripMenuItem _openItem;
    private readonly ToolStripMenuItem _cleanItem;
    private readonly ToolStripMenuItem _thresholdToggleItem;
    private readonly ToolStripMenuItem _scheduledToggleItem;
    private readonly ToolStripMenuItem _checkUpdateItem;
    private readonly ToolStripMenuItem _exitItem;
    private readonly System.Windows.Forms.Timer _pollTimer;
    private readonly CancellationTokenSource _pipeCts = new();
    private readonly SynchronizationContext? _uiSyncContext;
    private readonly Dictionary<string, DateTime> _lastHealthAlertsUtc = new(StringComparer.OrdinalIgnoreCase);

    private MainForm? _mainForm;
    private bool _isExiting;
    private bool _isCleaning;
    private bool _lastAcState;
    private bool _isLaptopDevice;
    private bool _inFullscreenFocus;
    private ActionSnapshot? _preFocusPowerSnapshot;
    private DateTime? _lastThresholdCleanUtc;
    private DateTime? _lastScheduledCleanUtc;
    private DateTime _lastHealthCheckUtc = DateTime.MinValue;
    private MemoryCleanResult? _lastCleanResult;
    private int _currentCpuPercent;
    private int _currentRamPercent;

    public TrayApplicationContext(
        IHardwareDetector hardwareDetector,
        IRegistryService registry,
        IServiceControlService services,
        IPowerConfigService power,
        IRestorePointService restorePoints,
        ITempCleanupService tempCleanup,
        IBackupStore backupStore,
        ISettingsStore settingsStore,
        IMemoryCleaner memoryCleaner,
        IStartupManager startupManager,
        IAppxManager appxManager,
        IAutostartTaskService autostartTask,
        ILiveMonitorService liveMonitor,
        IMaintenanceService maintenanceService,
        IAppUpdateService appUpdateService,
        IITClinicService itClinicService,
        ILocalizationService localization,
        AppSettings settings,
        bool startHiddenInTray,
        bool initialDryRun)
    {
        _hardwareDetector = hardwareDetector;
        _registry = registry;
        _services = services;
        _power = power;
        _restorePoints = restorePoints;
        _tempCleanup = tempCleanup;
        _backupStore = backupStore;
        _settingsStore = settingsStore;
        _memoryCleaner = memoryCleaner;
        _startupManager = startupManager;
        _appxManager = appxManager;
        _autostartTask = autostartTask;
        _liveMonitor = liveMonitor;
        _maintenanceService = maintenanceService;
        _appUpdateService = appUpdateService;
        _itClinicService = itClinicService;
        _loc = localization;
        _settings = settings;
        _initialDryRun = initialDryRun;
        _uiSyncContext = SynchronizationContext.Current;

        _cpuStatusItem = new ToolStripMenuItem { Enabled = false };
        _ramStatusItem = new ToolStripMenuItem { Enabled = false };
        _openItem = new ToolStripMenuItem();
        _cleanItem = new ToolStripMenuItem();
        _thresholdToggleItem = new ToolStripMenuItem { CheckOnClick = false };
        _scheduledToggleItem = new ToolStripMenuItem { CheckOnClick = false };
        _checkUpdateItem = new ToolStripMenuItem();
        _exitItem = new ToolStripMenuItem();

        _openItem.Click += (_, _) => ShowMainWindow();
        _cleanItem.Click += async (_, _) => await RunMemoryCleanAsync(MemoryCleanTrigger.Manual, showBalloon: true);
        _thresholdToggleItem.Click += (_, _) =>
        {
            _settings.Tray.EnableThresholdAutoClean = !_settings.Tray.EnableThresholdAutoClean;
            _settingsStore.Save(_settings);
            UpdateLocalizedMenuText();
            _mainForm?.SyncSettingsFromTray();
        };
        _scheduledToggleItem.Click += (_, _) =>
        {
            _settings.Tray.EnableScheduledClean = !_settings.Tray.EnableScheduledClean;
            if (_settings.Tray.EnableScheduledClean)
            {
                _lastScheduledCleanUtc = DateTime.UtcNow;
            }
            _settingsStore.Save(_settings);
            UpdateLocalizedMenuText();
            _mainForm?.SyncSettingsFromTray();
        };
        _checkUpdateItem.Click += async (_, _) =>
        {
            ShowMainWindow();
            if (_mainForm is not null && !_mainForm.IsDisposed)
            {
                await _mainForm.CheckForUpdatesInteractiveAsync();
            }
        };
        _exitItem.Click += (_, _) => ExitCompletely();

        _menu = new ContextMenuStrip();
        _menu.Items.AddRange(new ToolStripItem[]
        {
            _cpuStatusItem,
            _ramStatusItem,
            new ToolStripSeparator(),
            _openItem,
            _cleanItem,
            new ToolStripSeparator(),
            _thresholdToggleItem,
            _scheduledToggleItem,
            new ToolStripSeparator(),
            _checkUpdateItem,
            _exitItem
        });

        var ram = _hardwareDetector.GetCurrentRamInfo();
        _currentRamPercent = ram.UsedPercent;
        _currentCpuPercent = _hardwareDetector.GetCurrentCpuUsagePercent();
        _lastAcState = _hardwareDetector.IsOnAcPower();
        _lastScheduledCleanUtc = DateTime.UtcNow;

        _primaryNotifyIcon = new NotifyIcon
        {
            ContextMenuStrip = _menu,
            Visible = true
        };
        _primaryNotifyIcon.DoubleClick += (_, _) => ShowMainWindow();

        _cpuNotifyIcon = new NotifyIcon
        {
            ContextMenuStrip = _menu,
            Visible = false
        };
        _cpuNotifyIcon.DoubleClick += (_, _) => ShowMainWindow();

        UpdateMetricVisuals(_currentCpuPercent, ram);

        _loc.LanguageChanged += (_, _) => UpdateLocalizedMenuText();
        UpdateLocalizedMenuText();

        SystemEvents.PowerModeChanged += OnPowerModeChanged;

        _pollTimer = new System.Windows.Forms.Timer { Interval = 2000 };
        _pollTimer.Tick += async (_, _) => await OnPollTickAsync();
        _pollTimer.Start();

        _ = StartSingleInstancePipeListenerAsync(_pipeCts.Token);
        _ = DetectLaptopFlagAsync();

        if (!startHiddenInTray)
        {
            ShowMainWindow();
        }
    }

    public MemoryCleanResult? LastCleanResult => _lastCleanResult;

    public void UpdateDeviceFormFactor(bool isLaptop) => _isLaptopDevice = isLaptop;

    public void RefreshTrayLabels()
    {
        UpdateLocalizedMenuText();
        UpdateMetricVisuals(_currentCpuPercent, _hardwareDetector.GetCurrentRamInfo());
    }

    public void ResetScheduledClock() => _lastScheduledCleanUtc = DateTime.UtcNow;

    public async Task<MemoryCleanResult?> RunMemoryCleanAsync(MemoryCleanTrigger trigger, bool showBalloon)
    {
        if (_isCleaning)
        {
            return null;
        }

        _isCleaning = true;
        try
        {
            var result = await _memoryCleaner.CleanAsync(trigger, _settings.Tray.CleanStandbyList);
            _lastCleanResult = result;

            if (trigger == MemoryCleanTrigger.Threshold)
            {
                _lastThresholdCleanUtc = DateTime.UtcNow;
            }
            else if (trigger == MemoryCleanTrigger.Scheduled)
            {
                _lastScheduledCleanUtc = DateTime.UtcNow;
            }

            PostToUi(() =>
            {
                UpdateMetricVisuals(_currentCpuPercent, _hardwareDetector.GetCurrentRamInfo());
                _mainForm?.NotifyMemoryCleaned(result);

                if (showBalloon)
                {
                    string standbyTag = result.StandbyPurged ? _loc.T("tray.standby_tag") : "";
                    string body = _loc.T(
                        "tray.clean_result_fmt",
                        result.BeforeUsedPercent,
                        result.AfterUsedPercent,
                        result.FreedMb,
                        result.ProcessesTrimmed,
                        standbyTag);
                    _primaryNotifyIcon.ShowBalloonTip(3500, _loc.T("tray.balloon_title"), body, ToolTipIcon.Info);
                }
            });

            return result;
        }
        finally
        {
            _isCleaning = false;
        }
    }

    public void ShowMainWindow()
    {
        if (_mainForm is null || _mainForm.IsDisposed)
        {
            var engine = new TweakExecutionEngine(
                _registry,
                _services,
                _power,
                _restorePoints,
                _tempCleanup,
                _backupStore,
                _loc);

            _mainForm = new MainForm(
                this,
                _hardwareDetector,
                engine,
                _registry,
                _services,
                _backupStore,
                _settingsStore,
                _startupManager,
                _appxManager,
                _autostartTask,
                _liveMonitor,
                _maintenanceService,
                _appUpdateService,
                _itClinicService,
                _loc,
                _settings,
                _initialDryRun);
        }

        if (!_mainForm.Visible)
        {
            _mainForm.Show();
        }

        if (_mainForm.WindowState == FormWindowState.Minimized)
        {
            _mainForm.WindowState = FormWindowState.Normal;
        }

        _mainForm.Activate();
        _mainForm.BringToFront();
    }

    public bool IsExiting => _isExiting;

    public void ExitCompletely()
    {
        _isExiting = true;
        _pipeCts.Cancel();
        _pollTimer.Stop();
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        _primaryNotifyIcon.Visible = false;
        _cpuNotifyIcon.Visible = false;

        if (_mainForm is not null && !_mainForm.IsDisposed)
        {
            _mainForm.Close();
            _mainForm.Dispose();
        }

        _primaryNotifyIcon.Dispose();
        _cpuNotifyIcon.Dispose();
        _menu.Dispose();
        _iconGenerator.Dispose();
        _pipeCts.Dispose();
        ExitThread();
    }

    private async Task OnPollTickAsync()
    {
        if (_isExiting)
        {
            return;
        }

        int cpuPercent = _hardwareDetector.GetCurrentCpuUsagePercent();
        var ram = _hardwareDetector.GetCurrentRamInfo();
        UpdateMetricVisuals(cpuPercent, ram);
        _mainForm?.UpdateLiveMetrics(cpuPercent, ram);

        await EvaluateGameFocusModeAsync();

        var nowUtc = DateTime.UtcNow;
        if (!_inFullscreenFocus)
        {
            if (MemoryMonitorPolicy.ShouldTriggerThresholdClean(ram.UsedPercent, _settings.Tray, _lastThresholdCleanUtc, nowUtc))
            {
                await RunMemoryCleanAsync(MemoryCleanTrigger.Threshold, showBalloon: false);
            }
            else if (MemoryMonitorPolicy.ShouldTriggerScheduledClean(_settings.Tray, _lastScheduledCleanUtc, nowUtc))
            {
                await RunMemoryCleanAsync(MemoryCleanTrigger.Scheduled, showBalloon: false);
            }
        }

        if (_settings.Tray.EnableHealthAlerts && (nowUtc - _lastHealthCheckUtc).TotalMinutes >= 30)
        {
            _lastHealthCheckUtc = nowUtc;
            _ = CheckProactiveHealthAlertsAsync(nowUtc);
        }
    }

    private async Task EvaluateGameFocusModeAsync()
    {
        bool enabled = _settings.Tray.EnableGameFocusMode;
        bool isFullscreen = enabled && IsForegroundWindowFullscreenApp();

        if (isFullscreen && !_inFullscreenFocus)
        {
            _inFullscreenFocus = true;
            try
            {
                _preFocusPowerSnapshot = await _power.CaptureSnapshotAsync(PowerActionType.DesktopHighPerformance);
                await _power.ApplyAsync(PowerActionType.DesktopHighPerformance, _settings);
            }
            catch
            {
                // Ignore if unprivileged.
            }
        }
        else if (!isFullscreen && _inFullscreenFocus)
        {
            _inFullscreenFocus = false;
            if (_preFocusPowerSnapshot is not null)
            {
                try
                {
                    await _power.RestoreAsync(_preFocusPowerSnapshot);
                }
                catch
                {
                    // Ignore restore failure.
                }
                _preFocusPowerSnapshot = null;
            }
        }
    }

    private static bool IsForegroundWindowFullscreenApp()
    {
        try
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return false;

            var sb = new StringBuilder(64);
            _ = GetClassName(hwnd, sb, sb.Capacity);
            string cls = sb.ToString();
            if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
            {
                return false;
            }

            if (!GetWindowRect(hwnd, out var rect)) return false;
            var bounds = Screen.FromHandle(hwnd).Bounds;
            return rect.Left <= bounds.Left && rect.Top <= bounds.Top &&
                   rect.Right >= bounds.Right && rect.Bottom >= bounds.Bottom;
        }
        catch
        {
            return false;
        }
    }

    private async Task CheckProactiveHealthAlertsAsync(DateTime nowUtc)
    {
        try
        {
            var snap = await _liveMonitor.CaptureSnapshotAsync(refreshSlowStorageAndBattery: true);
            var alerts = HealthAlertEvaluator.Evaluate(snap);
            foreach (var alert in alerts)
            {
                if (_lastHealthAlertsUtc.TryGetValue(alert.AlertKey, out var last) &&
                    (nowUtc - last).TotalHours < 24)
                {
                    continue;
                }

                _lastHealthAlertsUtc[alert.AlertKey] = nowUtc;
                string body = _loc.T(alert.MessageKey, alert.Args);
                var icon = alert.Severity == "Critical" ? ToolTipIcon.Error : ToolTipIcon.Warning;
                PostToUi(() => _primaryNotifyIcon.ShowBalloonTip(5000, _loc.T("alert.balloon_title"), body, icon));
            }
        }
        catch
        {
            // Keep background alert check silent on error.
        }
    }

    private void UpdateMetricVisuals(int cpuPercent, RamInfo ram)
    {
        _currentCpuPercent = cpuPercent;
        _currentRamPercent = ram.UsedPercent;

        string combinedTip = $"WinOptSuite | CPU {cpuPercent}% | RAM {ram.UsedPercent}% ({ram.AvailableGb:F1}G free)";
        if (combinedTip.Length > 63) combinedTip = combinedTip[..63];

        switch (_settings.Tray.DisplayMode)
        {
            case TrayDisplayMode.DualSideBySideCpuRam:
                _cpuNotifyIcon.Icon = _iconGenerator.GetCpuIcon(cpuPercent);
                _cpuNotifyIcon.Text = $"WinOptSuite - CPU {cpuPercent}%";
                _cpuNotifyIcon.Visible = true;

                _primaryNotifyIcon.Icon = _iconGenerator.GetRamIcon(ram.UsedPercent, showLabel: true);
                _primaryNotifyIcon.Text = combinedTip;
                break;

            case TrayDisplayMode.SingleStackedCpuRam:
                _cpuNotifyIcon.Visible = false;
                _primaryNotifyIcon.Icon = _iconGenerator.GetStackedCpuRamIcon(cpuPercent, ram.UsedPercent);
                _primaryNotifyIcon.Text = combinedTip;
                break;

            default:
                _cpuNotifyIcon.Visible = false;
                _primaryNotifyIcon.Icon = _iconGenerator.GetRamIcon(ram.UsedPercent, showLabel: false);
                _primaryNotifyIcon.Text = combinedTip;
                break;
        }

        _cpuStatusItem.Text = _loc.T("tray.menu_cpu", cpuPercent);
        _ramStatusItem.Text = _loc.T("tray.menu_ram", ram.UsedPercent);
    }

    private void UpdateLocalizedMenuText()
    {
        _cpuStatusItem.Text = _loc.T("tray.menu_cpu", _currentCpuPercent);
        _ramStatusItem.Text = _loc.T("tray.menu_ram", _currentRamPercent);
        _openItem.Text = _loc.T("tray.menu_open");
        _cleanItem.Text = _loc.T("tray.menu_clean");
        _thresholdToggleItem.Text = _loc.T("tray.menu_toggle_threshold", _settings.Tray.ThresholdPercent);
        _thresholdToggleItem.Checked = _settings.Tray.EnableThresholdAutoClean;
        _scheduledToggleItem.Text = _loc.T("tray.menu_toggle_scheduled", _settings.Tray.ScheduledIntervalMinutes);
        _scheduledToggleItem.Checked = _settings.Tray.EnableScheduledClean;
        _checkUpdateItem.Text = _loc.T("tray.menu_check_update");
        _exitItem.Text = _loc.T("tray.menu_exit");
    }

    private async void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.StatusChange || !_isLaptopDevice || !_settings.Tray.AutoSwitchLaptopPowerOnAcChange)
        {
            return;
        }

        bool onAc = _hardwareDetector.IsOnAcPower();
        if (onAc == _lastAcState)
        {
            return;
        }

        _lastAcState = onAc;
        try
        {
            await _power.ApplyLaptopPowerModeAsync(onAc);
        }
        catch
        {
            // Silently ignore if running unprivileged.
        }
    }

    private async Task DetectLaptopFlagAsync()
    {
        try
        {
            var profile = await _hardwareDetector.DetectAsync();
            _isLaptopDevice = profile.Power.HasBattery || profile.Power.FormFactor == FormFactor.Laptop;
        }
        catch
        {
            // Ignore startup detection errors.
        }
    }

    private async Task StartSingleInstancePipeListenerAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    PipeName,
                    PipeDirection.In,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(ct);
                PostToUi(ShowMainWindow);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(500, ct).ConfigureAwait(false);
            }
        }
    }

    private void PostToUi(Action action)
    {
        if (_uiSyncContext is not null)
        {
            _uiSyncContext.Post(_ =>
            {
                if (!_isExiting) action();
            }, null);
        }
        else if (!_isExiting)
        {
            action();
        }
    }
}
