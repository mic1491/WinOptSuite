using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows.Forms;
using WinOptSuite.App.Services.Windows;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.App.UI;

[SupportedOSPlatform("windows")]
public sealed class MainForm : Form
{
    private readonly TrayApplicationContext _trayContext;
    private readonly IHardwareDetector _hardwareDetector;
    private readonly TweakExecutionEngine _engine;
    private readonly IRegistryService _registryService;
    private readonly IServiceControlService _serviceControl;
    private readonly IBackupStore _backupStore;
    private readonly ISettingsStore _settingsStore;
    private readonly IStartupManager _startupManager;
    private readonly IAppxManager _appxManager;
    private readonly IAutostartTaskService _autostartTask;
    private readonly ILiveMonitorService _liveMonitor;
    private readonly IMaintenanceService _maintenanceService;
    private readonly IAppUpdateService _appUpdateService;
    private readonly IITClinicService _itClinicService;
    private readonly ILocalizationService _loc;
    private readonly AppSettings _settings;
    private readonly bool _isAdmin;

    private HardwareProfile? _profile;
    private OptimizationMode _selectedMode = OptimizationMode.Safe;
    private OptimizationMode _recommendedMode = OptimizationMode.Safe;
    private readonly Dictionary<string, bool> _tweakCheckedState = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, TweakCurrentState> _tweakStates = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<EvaluatedTweak> _evaluatedTweaks = Array.Empty<EvaluatedTweak>();
    private IReadOnlyList<StartupItem> _startupItems = Array.Empty<StartupItem>();
    private IReadOnlyList<InstalledAppxItem> _appxItems = Array.Empty<InstalledAppxItem>();
    private List<TweakChangeRecord> _historyRecords = new();
    private LiveSystemSnapshot? _lastMonitorSnapshot;
    private UpdateCheckResult? _latestAvailableUpdate;
    private SystemHealthAssessment? _healthAssessment;
    private int _recentCrashCount;

    private readonly System.Windows.Forms.Timer _monitorTimer = new() { Interval = 2000 };
    private CancellationTokenSource? _toolsCts;
    private bool _suppressUiEvents;
    private bool _isBusy;
    private bool _isMonitorPolling;
    private bool _isToolRunning;
    private bool _isUpdating;
    private bool _isLogExpanded;

    // Sidebar & Page Header
    private Label _lblTitle = null!;
    private Label _lblSubtitle = null!;
    private Label _lblPageTitle = null!;
    private Label _lblAdminBadge = null!;
    private Button _btnRelaunchAdmin = null!;
    private Button _btnRefreshHw = null!;
    private IosButton _btnSmartRec = null!;
    private List<string> _smartRecDetailLines = new();
    private Button _btnCheckUpdate = null!;
    private Button _btnThemeToggle = null!;
    private Label _lblLang = null!;
    private ComboBox _cmbLang = null!;
    private Label _lblRecommendBanner = null!;
    private Label _lblCpuAdvisory = null!;
    private Label _lblAdminWarnBanner = null!;

    // Left Sidebar Navigation + Stacked Pages
    private Panel _pageHost = null!;
    private string _activePageKey = "overview";
    private readonly Dictionary<string, IosNavButton> _navButtons = new();
    private readonly Dictionary<string, Panel> _pages = new();
    private Panel _tabOverview = null!;
    private Panel _tabTweaks = null!;
    private Panel _tabMonitor = null!;
    private Panel _tabTools = null!;
    private Panel _tabClinic = null!;
    private Panel _tabStartup = null!;
    private Panel _tabAppx = null!;
    private Panel _tabTray = null!;
    private Panel _tabHistory = null!;
    private ITClinicPanel _clinicPanel = null!;

    // Overview health score strip + hardware cards
    private IosCardPanel _healthCard = null!;
    private IosStatusDot _healthDot = null!;
    private Label _lblHealthScore = null!;
    private IosProgressBar _pbHealthScore = null!;
    private IosButton _btnHealthDetails = null!;
    private readonly Dictionary<string, (Label Title, Label Value, Label Sub)> _hwCards = new();

    // Live Monitor tab controls
    private Label _lblMonitorNote = null!;
    private readonly Dictionary<string, (Label Title, Label Value, Label Sub)> _monCards = new();
    private IosSectionCard _grpDrives = null!;
    private ListView _lvDrives = null!;
    private IosSectionCard _grpDiskHealth = null!;
    private ListView _lvDiskHealth = null!;
    private Button _btnRefreshHealth = null!;

    // Maintenance & Network Tools tab controls
    private Panel _toolsBusyBar = null!;
    private IosProgressBar _pbToolsBusy = null!;
    private IosButton _btnToolsCancel = null!;
    private IosSectionCard _grpToolsWu = null!;
    private Label _lblToolsWuDesc = null!;
    private Button _btnToolsWuReset = null!;
    private IosSectionCard _grpToolsDns = null!;
    private Button _btnDnsCf = null!;
    private Button _btnDnsGoogle = null!;
    private Button _btnDnsQuad9 = null!;
    private Button _btnDnsDhcp = null!;
    private Button _btnDnsFlush = null!;
    private Button _btnNetReset = null!;
    private IosSectionCard _grpToolsRepair = null!;
    private Label _lblToolsRepairDesc = null!;
    private Button _btnRunDism = null!;
    private Button _btnRunSfc = null!;
    private IosSectionCard _grpToolsLog = null!;
    private TextBox _txtToolsLog = null!;

    // Overview mode cards & collapsible log drawer
    private readonly Dictionary<OptimizationMode, (IosCardPanel Card, Label Badge, Label Title, Label Desc, IosButton Btn)> _modeCards = new();
    private readonly Dictionary<OptimizationMode, IosButton> _modeInfoButtons = new();
    private IosSectionCard _grpDesktopTimers = null!;
    private Label _lblMonitorTimeout = null!;
    private Label _lblSleepTimeout = null!;
    private NumericUpDown _numMonitorTimeout = null!;
    private NumericUpDown _numSleepTimeout = null!;
    private IosToggleSwitch _chkCreateRestorePoint = null!;
    private IosToggleSwitch _chkDryRun = null!;
    private Button _btnApply = null!;
    private Button _btnPreview = null!;
    private TableLayoutPanel _overviewLayout = null!;
    private IosCardPanel _grpLog = null!;
    private Label _lblLogSummary = null!;
    private IosButton _btnToggleLog = null!;
    private Panel _logBodyPanel = null!;
    private TextBox _txtLog = null!;

    // Tweaks tab
    private ListView _lvTweaks = null!;
    private TextBox _txtTweakSearch = null!;
    private ComboBox _cmbTweakCategory = null!;
    private IosButton _btnTweakDetail = null!;
    private Button _btnTweaksReset = null!;
    private Button _btnTweaksSelectSafe = null!;
    private Button _btnTweaksUnselectAll = null!;

    // Startup tab
    private Label _lblStartupInfo = null!;
    private ListView _lvStartup = null!;
    private Button _btnStartupEnable = null!;
    private Button _btnStartupDisable = null!;
    private Button _btnStartupRefresh = null!;

    // AppX tab
    private Label _lblAppxInfo = null!;
    private ListView _lvAppx = null!;
    private Button _btnAppxScan = null!;
    private Button _btnAppxSelectRec = null!;
    private Button _btnAppxRemove = null!;

    // Tray tab
    private Label _lblCpuLive = null!;
    private IosProgressBar _pbCpu = null!;
    private Label _lblRamLive = null!;
    private IosProgressBar _pbRam = null!;
    private Button _btnCleanNow = null!;
    private Label _lblLastClean = null!;
    private Label _lblHighRamAdvisory = null!;
    private Label _lblTrayDisplayMode = null!;
    private ComboBox _cmbTrayDisplayMode = null!;
    private IosToggleSwitch _chkEnableScheduled = null!;
    private Label _lblIntervalMin = null!;
    private NumericUpDown _numIntervalMin = null!;
    private IosToggleSwitch _chkEnableThreshold = null!;
    private Label _lblThresholdPct = null!;
    private NumericUpDown _numThresholdPct = null!;
    private Label _lblCooldownMin = null!;
    private NumericUpDown _numCooldownMin = null!;
    private IosToggleSwitch _chkCleanStandby = null!;
    private IosToggleSwitch _chkAutostartHidden = null!;
    private IosToggleSwitch _chkMinimizeOnClose = null!;
    private IosToggleSwitch _chkLaptopAutoPower = null!;
    private IosToggleSwitch _chkEnableHealthAlerts = null!;
    private IosToggleSwitch _chkEnableGameFocus = null!;
    private Button _btnSaveTray = null!;

    // History tab
    private Label _lblHistoryInfo = null!;
    private ListView _lvHistory = null!;
    private Button _btnRevertSelected = null!;
    private Button _btnRevertBatch = null!;
    private Button _btnOpenRstrui = null!;
    private Button _btnHistoryRefresh = null!;

    public MainForm(
        TrayApplicationContext trayContext,
        IHardwareDetector hardwareDetector,
        TweakExecutionEngine engine,
        IRegistryService registryService,
        IServiceControlService serviceControl,
        IBackupStore backupStore,
        ISettingsStore settingsStore,
        IStartupManager startupManager,
        IAppxManager appxManager,
        IAutostartTaskService autostartTask,
        ILiveMonitorService liveMonitor,
        IMaintenanceService maintenanceService,
        IAppUpdateService appUpdateService,
        IITClinicService itClinicService,
        ILocalizationService localization,
        AppSettings settings,
        bool initialDryRun)
    {
        _trayContext = trayContext;
        _hardwareDetector = hardwareDetector;
        _engine = engine;
        _registryService = registryService;
        _serviceControl = serviceControl;
        _backupStore = backupStore;
        _settingsStore = settingsStore;
        _startupManager = startupManager;
        _appxManager = appxManager;
        _autostartTask = autostartTask;
        _liveMonitor = liveMonitor;
        _maintenanceService = maintenanceService;
        _appUpdateService = appUpdateService;
        _itClinicService = itClinicService;
        _loc = localization;
        _settings = settings;
        _isAdmin = ElevationHelper.IsAdministrator();

        if (initialDryRun)
        {
            _settings.DryRunMode = true;
        }

        // Fast startup: suspend layout passes while the whole UI tree is constructed,
        // then perform a single layout pass at the end.
        SuspendLayout();
        BuildLayout();
        ApplyFontForLocale(_loc.CurrentLanguage);
        ApplyLocalization();
        LoadSettingsIntoControls();
        ThemeManager.ApplyTheme(this, _settings.DarkMode);
        UpdateModeCardVisuals();
        UpdateLiveMetrics(_hardwareDetector.GetCurrentCpuUsagePercent(), _hardwareDetector.GetCurrentRamInfo());
        LoadHistoryList();
        ResumeLayout(performLayout: true);

        _monitorTimer.Tick += async (_, _) =>
        {
            if (Visible && _activePageKey == "monitor")
            {
                await PollLiveMonitorAsync(forceSlowRefresh: false);
            }
        };
        _monitorTimer.Start();

        _loc.LanguageChanged += (_, _) =>
        {
            if (IsDisposed) return;
            ApplyFontForLocale(_loc.CurrentLanguage);
            ApplyLocalization();
            RefreshHardwareDisplay();
            UpdateHealthScoreCard();
            RebuildTweakListView();
            RebuildStartupListView();
            RebuildAppxListView();
            LoadHistoryList();
            if (_lastMonitorSnapshot is not null)
            {
                RenderLiveMonitorSnapshot(_lastMonitorSnapshot);
            }
        };

        FormClosing += OnMainFormClosing;
        FormClosed += (_, _) =>
        {
            _monitorTimer.Stop();
            _toolsCts?.Cancel();
            _toolsCts?.Dispose();
        };
        Shown += async (_, _) =>
        {
            // Fast startup: run independent background scans concurrently instead of serially.
            await Task.WhenAll(
                RefreshHardwareAsync(applyRecommendedMode: true),
                RefreshStartupAsync(),
                SyncAutostartCheckboxAsync());
            // Refresh live tweak states & recent crash count in background for Health Score + Tweaks status column
            _ = RefreshPostStartupDiagnosticsAsync();
            // Defer the network update check so it never competes with first paint.
            await Task.Delay(3000);
            if (!IsDisposed)
            {
                _ = CheckForUpdatesQuietAsync();
            }
        };
    }

    public void UpdateLiveMetrics(int cpuPercent, RamInfo ram)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            if (IsDisposed) return;
            int clampedCpu = WinOptSuite.Core.CompatMath.Clamp(cpuPercent, 0, 100);
            _pbCpu.Value = clampedCpu;
            _lblCpuLive.Text = _loc.T("tray.cpu_live", clampedCpu);

            _pbRam.Value = WinOptSuite.Core.CompatMath.Clamp(ram.UsedPercent, 0, 100);
            _lblRamLive.Text = _loc.T("tray.ram_live", ram.UsedPercent, ram.AvailableGb, ram.TotalGb);
            if (_profile is not null)
            {
                _profile = _profile with { Ram = ram };
                if (_hwCards.TryGetValue("ram", out var card))
                {
                    card.Value.Text = _loc.T("hw.ram_fmt", ram.TotalGb, ram.UsedPercent);
                }
            }
        });
    }

    public void NotifyMemoryCleaned(MemoryCleanResult result)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            if (IsDisposed) return;
            string standbyTag = result.StandbyPurged ? _loc.T("tray.standby_tag") : "";
            string summary = _loc.T("tray.clean_result_fmt", result.BeforeUsedPercent, result.AfterUsedPercent, result.FreedMb, result.ProcessesTrimmed, standbyTag);
            _lblLastClean.Text = _loc.T("tray.last_clean", $"{DateTime.Now:HH:mm:ss} — {summary}");
        });
    }

    public void SyncSettingsFromTray()
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            if (IsDisposed) return;
            _suppressUiEvents = true;
            _chkEnableThreshold.Checked = _settings.Tray.EnableThresholdAutoClean;
            _chkEnableScheduled.Checked = _settings.Tray.EnableScheduledClean;
            _suppressUiEvents = false;
        });
    }

    private const string DeveloperCredit = "Matt@it診療室";

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    private const int EmSetCueBanner = 0x1501;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

    private static void SetTextBoxCueBanner(TextBox? textBox, string cueText)
    {
        if (textBox is null || textBox.IsDisposed) return;
        if (textBox.IsHandleCreated)
        {
            SendMessage(textBox.Handle, EmSetCueBanner, (IntPtr)1, cueText);
        }
        else
        {
            EventHandler? handler = null;
            handler = (_, _) =>
            {
                textBox.HandleCreated -= handler;
                if (!textBox.IsDisposed)
                {
                    SendMessage(textBox.Handle, EmSetCueBanner, (IntPtr)1, cueText);
                }
            };
            textBox.HandleCreated += handler;
        }
    }

    private static string GetVersionTag()
    {
        var ver = Assembly.GetExecutingAssembly().GetName().Version;
        return ver is null ? "v1.3.1" : $"v{ver.Major}.{ver.Minor}.{ver.Build}";
    }

    private void OnMainFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_trayContext.IsExiting && _settings.Tray.MinimizeToTrayOnClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            TrimSelfWorkingSet();
        }
    }

    private static void TrimSelfWorkingSet()
    {
        try
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false);
            EmptyWorkingSet(Process.GetCurrentProcess().Handle);
        }
        catch
        {
            // Non-fatal memory optimization.
        }
    }

    private void BuildLayout()
    {
        Text = $"WinOptSuite {GetVersionTag()} — {DeveloperCredit}";
        Size = new Size(1280, 820);
        MinimumSize = new Size(1020, 680);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = IosPalette.Canvas(_settings.DarkMode);
        AutoScaleMode = AutoScaleMode.Dpi;
        Load += (_, _) =>
        {
            var wa = Screen.FromControl(this).WorkingArea;
            if (Width > wa.Width - 24) Width = Math.Max(MinimumSize.Width, wa.Width - 24);
            if (Height > wa.Height - 24) Height = Math.Max(MinimumSize.Height, wa.Height - 24);
            CenterToScreen();
        };
        try
        {
            if (!string.IsNullOrEmpty(Application.ExecutablePath))
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
        }
        catch { }

        // Root Split-View: [Left iOS Sidebar (232px)] | [1px Hairline] | [Right Content Area (100%)]
        var splitRoot = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        splitRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 232));
        splitRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 1));
        splitRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        splitRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(splitRoot);

        // === LEFT LIQUID GLASS SIDEBAR ===
        var sidebar = new GlassSidebarPanel
        {
            Tag = "sidebar",
            Dock = DockStyle.Fill,
            IsDark = _settings.DarkMode,
            BackColor = IosPalette.Sidebar(_settings.DarkMode),
            Padding = new Padding(12, 16, 12, 12)
        };

        var sidebarLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent
        };
        sidebarLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // Brand header
        sidebarLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Nav list
        sidebarLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // Footer controls

        // Brand block
        var brandStack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            WrapContents = false,
            Dock = DockStyle.Top,
            BackColor = Color.Transparent,
            Padding = new Padding(4, 0, 4, 10)
        };
        _lblTitle = new Label
        {
            AutoSize = true,
            Font = new Font("Microsoft JhengHei UI", 13.5f, FontStyle.Bold),
            ForeColor = IosPalette.TextPrimary(_settings.DarkMode),
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        _lblSubtitle = new Label
        {
            AutoSize = true,
            Font = new Font("Microsoft JhengHei UI", 8.2f),
            ForeColor = IosPalette.TextSecondary(_settings.DarkMode),
            BackColor = Color.Transparent,
            Margin = new Padding(0, 2, 0, 6)
        };
        _lblAdminBadge = new Label
        {
            Tag = "badge",
            AutoSize = true,
            ForeColor = Color.White,
            BackColor = _isAdmin ? IosPalette.Green(false) : Color.FromArgb(142, 142, 147),
            Font = new Font("Microsoft JhengHei UI", 8f, FontStyle.Bold),
            Padding = new Padding(8, 3, 8, 3),
            Margin = new Padding(0, 0, 0, 2)
        };
        brandStack.Controls.AddRange(new Control[] { _lblTitle, _lblSubtitle, _lblAdminBadge });
        sidebarLayout.Controls.Add(brandStack, 0, 0);

        // Vertical Liquid Glass Navigation Menu
        var navStack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 4, 0, 4)
        };

        (string Key, string Glyph, string Fluent)[] navSpec =
        {
            ("overview", "🏠", "\uE80F"),
            ("tweaks",   "⚡", "\uE945"),
            ("monitor",  "📊", "\uE9D9"),
            ("clinic",   "🩺", "\uE95E"),
            ("tools",    "🛠", "\uE90F"),
            ("startup",  "🚀", "\uE7FC"),
            ("appx",     "🧹", "\uE74D"),
            ("tray",     "📌", "\uE718"),
            ("history",  "⏪", "\uE81C")
        };

        foreach (var (key, glyph, fluent) in navSpec)
        {
            var navBtn = new IosNavButton
            {
                Glyph = glyph,
                FluentGlyph = fluent,
                Width = 204,
                IsDark = _settings.DarkMode,
                IsActive = key == _activePageKey
            };
            string capturedKey = key;
            navBtn.Click += async (_, _) => await NavigateToAsync(capturedKey);
            _navButtons[key] = navBtn;
            navStack.Controls.Add(navBtn);
        }
        sidebarLayout.Controls.Add(navStack, 0, 1);

        // Sidebar Footer Controls (Translucent Glass Pills)
        var footerStack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Dock = DockStyle.Bottom,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 8, 0, 0)
        };

        _btnRelaunchAdmin = new IosButton
        {
            Tag = "glass_warning",
            AutoSize = false,
            Width = 204,
            Height = 32,
            IsGlass = true,
            IsDark = _settings.DarkMode,
            PillBackColor = IosPalette.Orange(_settings.DarkMode),
            PillForeColor = _settings.DarkMode ? Color.FromArgb(253, 186, 116) : Color.FromArgb(180, 83, 9),
            Visible = !_isAdmin,
            Margin = new Padding(0, 0, 0, 6)
        };
        _btnRelaunchAdmin.Click += (_, _) =>
        {
            if (ElevationHelper.RestartAsAdministrator(_settings.DryRunMode ? "--dry-run" : ""))
            {
                _trayContext.ExitCompletely();
            }
        };

        _btnCheckUpdate = new IosButton
        {
            Tag = "glass_accent",
            AutoSize = false,
            Width = 204,
            Height = 32,
            IsGlass = true,
            IsDark = _settings.DarkMode,
            PillBackColor = IosPalette.Blue(_settings.DarkMode),
            PillForeColor = _settings.DarkMode ? Color.FromArgb(147, 197, 253) : Color.FromArgb(0, 85, 204),
            Margin = new Padding(0, 0, 0, 6)
        };
        _btnCheckUpdate.Click += async (_, _) => await CheckForUpdatesInteractiveAsync();

        _btnThemeToggle = new IosButton
        {
            Tag = "glass_neutral",
            AutoSize = false,
            Width = 204,
            Height = 32,
            IsGlass = true,
            IsDark = _settings.DarkMode,
            PillBackColor = Color.White,
            PillForeColor = IosPalette.TextPrimary(_settings.DarkMode),
            Margin = new Padding(0, 0, 0, 8)
        };
        _btnThemeToggle.Click += (_, _) =>
        {
            _settings.DarkMode = !_settings.DarkMode;
            _settingsStore.Save(_settings);
            ThemeManager.ApplyTheme(this, _settings.DarkMode);
            UpdateModeCardVisuals();
            RebuildTweakListView();
            RebuildStartupListView();
            LoadHistoryList();
            _btnThemeToggle.Text = _settings.DarkMode ? _loc.T("app.light_mode") : _loc.T("app.dark_mode");
        };

        var langRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
        _lblLang = new Label { AutoSize = true, BackColor = Color.Transparent, Margin = new Padding(2, 5, 6, 0), ForeColor = IosPalette.TextSecondary(_settings.DarkMode) };
        _cmbLang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 132, Margin = new Padding(0) };
        _cmbLang.Items.AddRange(new object[]
        {
            new LangOption("zh-TW", "繁體中文"),
            new LangOption("ja-JP", "日本語"),
            new LangOption("en-US", "English")
        });
        _cmbLang.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            if (_cmbLang.SelectedItem is LangOption opt)
            {
                _settings.Language = opt.Code;
                _settingsStore.Save(_settings);
                _loc.SetLanguage(opt.Code);
            }
        };
        langRow.Controls.AddRange(new Control[] { _lblLang, _cmbLang });

        footerStack.Controls.AddRange(new Control[] { _btnRelaunchAdmin, _btnCheckUpdate, _btnThemeToggle, langRow });
        sidebarLayout.Controls.Add(footerStack, 0, 2);
        sidebar.Controls.Add(sidebarLayout);
        sidebar.SizeChanged += (_, _) =>
        {
            int btnW = Math.Max(140, sidebar.ClientSize.Width - sidebar.Padding.Horizontal - 6);
            foreach (var nb in _navButtons.Values) nb.Width = btnW;
            _btnRelaunchAdmin.Width = btnW;
            _btnCheckUpdate.Width = btnW;
            _btnThemeToggle.Width = btnW;
        };
        splitRoot.Controls.Add(sidebar, 0, 0);

        // === 1px HAIRLINE DIVIDER ===
        var divider = new Panel { Tag = "hairline", Dock = DockStyle.Fill, BackColor = IosPalette.Hairline(_settings.DarkMode), Margin = new Padding(0) };
        splitRoot.Controls.Add(divider, 1, 0);

        // === RIGHT CONTENT AREA ===
        var rightRoot = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(16, 12, 16, 10)
        };
        rightRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // Top page title bar
        rightRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // Admin warning banner only (clean!)
        rightRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Active page host

        // Top page header bar (Minimalist Glass Header + Smart Rec Pill)
        var topBar = new Panel { Tag = "topbar", Dock = DockStyle.Top, Height = 42, Margin = new Padding(0, 0, 0, 6) };
        _lblPageTitle = new Label
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            Font = new Font("Microsoft JhengHei UI", 15.5f, FontStyle.Bold),
            ForeColor = IosPalette.TextPrimary(_settings.DarkMode),
            TextAlign = ContentAlignment.MiddleLeft
        };
        var topRightFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 3, 0, 0),
            BackColor = Color.Transparent
        };
        _btnRefreshHw = new IosButton
        {
            Tag = "glass_neutral",
            IsGlass = true,
            IsDark = _settings.DarkMode,
            Height = 32,
            PillBackColor = Color.White,
            PillForeColor = IosPalette.TextPrimary(_settings.DarkMode),
            Margin = new Padding(6, 0, 0, 0)
        };
        _btnRefreshHw.Click += async (_, _) => await RefreshHardwareAsync(applyRecommendedMode: false);

        _btnSmartRec = new IosButton
        {
            Tag = "glass_accent",
            IsGlass = true,
            IsDark = _settings.DarkMode,
            Height = 32,
            PillBackColor = IosPalette.Blue(_settings.DarkMode),
            PillForeColor = _settings.DarkMode ? Color.FromArgb(147, 197, 253) : Color.FromArgb(0, 85, 204),
            Margin = new Padding(0)
        };
        _btnSmartRec.Click += (_, _) =>
        {
            var lines = _smartRecDetailLines.Count > 0
                ? _smartRecDetailLines
                : new List<string> { _lblRecommendBanner.Text, _lblCpuAdvisory.Text };
            GlassDetailDialog.Show(
                this,
                _loc.T("ui.detail_badge_smart"),
                _btnSmartRec.Text,
                lines,
                _settings.DarkMode,
                _loc.T("ui.detail_ok"));
        };
        topRightFlow.Controls.Add(_btnRefreshHw);
        topRightFlow.Controls.Add(_btnSmartRec);
        topBar.Controls.Add(_lblPageTitle);
        topBar.Controls.Add(topRightFlow);
        rightRoot.Controls.Add(topBar, 0, 0);

        // Minimal banners: Recommend/CPU details live inside _btnSmartRec popup; only show Admin warning if needed.
        var bannerStack = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 3, Margin = new Padding(0, 0, 0, 4) };
        _lblRecommendBanner = CreateBannerLabel(Color.FromArgb(229, 243, 255), Color.FromArgb(0, 95, 196));
        _lblRecommendBanner.Visible = false;
        _lblCpuAdvisory = CreateBannerLabel(Color.FromArgb(232, 248, 238), Color.FromArgb(20, 118, 56));
        _lblCpuAdvisory.Visible = false;
        _lblAdminWarnBanner = CreateBannerLabel(Color.FromArgb(255, 244, 224), Color.FromArgb(166, 94, 0));
        _lblAdminWarnBanner.Visible = !_isAdmin;
        bannerStack.Controls.Add(_lblRecommendBanner, 0, 0);
        bannerStack.Controls.Add(_lblCpuAdvisory, 0, 1);
        bannerStack.Controls.Add(_lblAdminWarnBanner, 0, 2);
        rightRoot.Controls.Add(bannerStack, 0, 1);

        rightRoot.SizeChanged += (_, _) =>
        {
            int maxW = Math.Max(360, rightRoot.ClientSize.Width - rightRoot.Padding.Horizontal - 8);
            _lblAdminWarnBanner.MaximumSize = new Size(maxW, 0);
        };

        // Stacked Page Host
        _pageHost = new Panel { Tag = "page_host", Dock = DockStyle.Fill, Margin = new Padding(0) };
        _tabOverview = CreatePagePanel("overview");
        _tabTweaks = CreatePagePanel("tweaks");
        _tabMonitor = CreatePagePanel("monitor");
        _tabClinic = CreatePagePanel("clinic");
        _tabTools = CreatePagePanel("tools");
        _tabStartup = CreatePagePanel("startup");
        _tabAppx = CreatePagePanel("appx");
        _tabTray = CreatePagePanel("tray");
        _tabHistory = CreatePagePanel("history");

        BuildOverviewTab();
        BuildTweaksTab();
        BuildMonitorTab();
        BuildToolsTab();
        _clinicPanel = new ITClinicPanel(
            _itClinicService,
            _loc,
            () => _isAdmin,
            async () =>
            {
                var snap = await _liveMonitor.CaptureSnapshotAsync(refreshSlowStorageAndBattery: true);
                return (_profile, snap, _startupItems.Count(s => s.IsEnabled), GetVersionTag());
            },
            ExportProfileInteractive,
            ImportProfileInteractive,
            JumpToForceHibernateTweak);
        _tabClinic.Controls.Add(_clinicPanel);
        BuildStartupTab();
        BuildAppxTab();
        BuildTrayTab();
        BuildHistoryTab();

        foreach (var p in _pages.Values)
        {
            p.Visible = false;
            _pageHost.Controls.Add(p);
        }
        _pages[_activePageKey].Visible = true;

        rightRoot.Controls.Add(_pageHost, 0, 2);
        splitRoot.Controls.Add(rightRoot, 2, 0);
    }

    private Panel CreatePagePanel(string key)
    {
        var p = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0) };
        _pages[key] = p;
        return p;
    }

    private async Task NavigateToAsync(string pageKey)
    {
        if (!_pages.ContainsKey(pageKey)) return;
        _activePageKey = pageKey;

        foreach (var (k, p) in _pages)
        {
            p.Visible = k == pageKey;
        }
        foreach (var (k, btn) in _navButtons)
        {
            btn.IsActive = k == pageKey;
        }

        UpdateActivePageTitle();

        if (pageKey == "monitor")
        {
            await PollLiveMonitorAsync(forceSlowRefresh: _lastMonitorSnapshot is null);
        }
        else if (pageKey == "clinic")
        {
            await _clinicPanel.OnTabActivatedAsync();
        }
    }

    private void UpdateActivePageTitle()
    {
        if (_navButtons.TryGetValue(_activePageKey, out var btn))
        {
            _lblPageTitle.Text = $"{btn.Glyph}  {btn.Text}";
        }
    }

    private void BuildMonitorTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 184));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblMonitorNote = CreateBannerLabel(Color.FromArgb(224, 242, 254), Color.FromArgb(3, 105, 161));
        layout.Controls.Add(_lblMonitorNote, 0, 0);
        _tabMonitor.SizeChanged += (_, _) =>
        {
            _lblMonitorNote.MaximumSize = new Size(Math.Max(360, _tabMonitor.ClientSize.Width - 16), 0);
        };

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Margin = new Padding(0, 2, 0, 4) };
        for (int c = 0; c < 3; c++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        for (int r = 0; r < 2; r++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

        string[] keys = { "cpu", "ram", "gpu", "net", "disk_io", "battery" };
        for (int i = 0; i < keys.Length; i++)
        {
            var card = new IosCardPanel { Dock = DockStyle.Fill, CornerRadius = 14, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(4) };
            var lblT = new Label { Dock = DockStyle.Top, AutoSize = true, ForeColor = IosPalette.TextSecondary(false), Font = new Font(Font.FontFamily, 8.4f, FontStyle.Bold), BackColor = Color.Transparent, Padding = new Padding(0, 0, 0, 2) };
            var lblV = new Label { Dock = DockStyle.Top, AutoSize = true, ForeColor = IosPalette.TextPrimary(false), Font = new Font(Font.FontFamily, 9.8f, FontStyle.Bold), AutoEllipsis = true, BackColor = Color.Transparent, Padding = new Padding(0, 0, 0, 2) };
            var lblS = new Label { Dock = DockStyle.Fill, ForeColor = IosPalette.TextSecondary(false), Font = new Font(Font.FontFamily, 8.2f), AutoEllipsis = true, BackColor = Color.Transparent };
            card.Controls.Add(lblS);
            card.Controls.Add(lblV);
            card.Controls.Add(lblT);
            _monCards[keys[i]] = (lblT, lblV, lblS);
            grid.Controls.Add(card, i % 3, i / 3);
        }
        layout.Controls.Add(grid, 0, 1);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2, 2, 2, 4), BackColor = Color.Transparent };
        _btnRefreshHealth = IosPalette.CreatePrimaryButton(_settings.DarkMode);
        _btnRefreshHealth.Click += async (_, _) => await PollLiveMonitorAsync(forceSlowRefresh: true);
        bar.Controls.Add(_btnRefreshHealth);
        layout.Controls.Add(bar, 0, 2);

        var bottomSplit = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        bottomSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
        bottomSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));

        _grpDrives = new IosSectionCard { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 6, 0) };
        _lvDrives = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = false, BorderStyle = BorderStyle.None };
        _lvDrives.Columns.Add("", 110);
        _lvDrives.Columns.Add("", 90);
        _lvDrives.Columns.Add("", 90);
        _lvDrives.Columns.Add("", 70);
        _grpDrives.Content.Controls.Add(_lvDrives);
        bottomSplit.Controls.Add(_grpDrives, 0, 0);

        _grpDiskHealth = new IosSectionCard { Dock = DockStyle.Fill, Margin = new Padding(0) };
        _lvDiskHealth = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = false, BorderStyle = BorderStyle.None };
        _lvDiskHealth.Columns.Add("", 175);
        _lvDiskHealth.Columns.Add("", 58);
        _lvDiskHealth.Columns.Add("", 76);
        _lvDiskHealth.Columns.Add("", 60);
        _lvDiskHealth.Columns.Add("", 82);
        _lvDiskHealth.Columns.Add("", 78);
        _grpDiskHealth.Content.Controls.Add(_lvDiskHealth);
        bottomSplit.Controls.Add(_grpDiskHealth, 1, 0);

        layout.Controls.Add(bottomSplit, 0, 3);
        _tabMonitor.Controls.Add(layout);
    }

    private void BuildToolsTab()
    {
        _tabTools.AutoScroll = true;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // 0. Busy progress strip + Cancel button
        _toolsBusyBar = new Panel { Dock = DockStyle.Top, Height = 34, Visible = false, Margin = new Padding(0, 0, 0, 4), BackColor = Color.Transparent };
        _btnToolsCancel = IosPalette.CreateDangerButton(_settings.DarkMode);
        _btnToolsCancel.Dock = DockStyle.Right;
        _btnToolsCancel.AutoSize = false;
        _btnToolsCancel.Width = 104;
        _btnToolsCancel.Height = 28;
        _btnToolsCancel.Margin = new Padding(8, 2, 0, 2);
        _btnToolsCancel.Click += (_, _) =>
        {
            try { _toolsCts?.Cancel(); AppendToolsLog($"[{DateTime.Now:HH:mm:ss}] [Cancel] Stopping active maintenance task..."); } catch { }
        };
        _pbToolsBusy = new IosProgressBar { Dock = DockStyle.Fill, Height = 8, AutoHeatColor = false };
        var pbWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(2, 11, 10, 11), BackColor = Color.Transparent };
        pbWrap.Controls.Add(_pbToolsBusy);
        _toolsBusyBar.Controls.Add(pbWrap);
        _toolsBusyBar.Controls.Add(_btnToolsCancel);
        layout.Controls.Add(_toolsBusyBar, 0, 0);

        // 1. Windows Update Cache Reset
        _grpToolsWu = new IosSectionCard(autoSizeContent: true) { Dock = DockStyle.Top };
        var wuStack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, BackColor = Color.Transparent };
        _lblToolsWuDesc = new Label { AutoSize = true, MaximumSize = new Size(760, 0), ForeColor = IosPalette.TextSecondary(false), BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 6) };
        _btnToolsWuReset = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnToolsWuReset.Click += async (_, _) => await RunMaintenanceToolAsync(
            requireAdmin: true,
            (p, ct) => _maintenanceService.ResetWindowsUpdateCacheAsync(p, ct));
        wuStack.Controls.AddRange(new Control[] { _lblToolsWuDesc, _btnToolsWuReset });
        _grpToolsWu.Content.Controls.Add(wuStack);
        layout.Controls.Add(_grpToolsWu, 0, 1);

        // 2. High-Speed DNS & One-Click Network Stack Emergency Reset
        _grpToolsDns = new IosSectionCard(autoSizeContent: true) { Dock = DockStyle.Top };
        var dnsFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Color.Transparent };
        _btnDnsCf = IosPalette.CreatePrimaryButton(_settings.DarkMode);
        _btnDnsGoogle = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnDnsQuad9 = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnDnsDhcp = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnDnsFlush = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnNetReset = IosPalette.CreateDangerButton(_settings.DarkMode);

        _btnDnsCf.Click += async (_, _) => await RunMaintenanceToolAsync(true, (p, ct) => _maintenanceService.ApplyDnsPresetAsync(DnsPreset.Cloudflare, p, ct));
        _btnDnsGoogle.Click += async (_, _) => await RunMaintenanceToolAsync(true, (p, ct) => _maintenanceService.ApplyDnsPresetAsync(DnsPreset.Google, p, ct));
        _btnDnsQuad9.Click += async (_, _) => await RunMaintenanceToolAsync(true, (p, ct) => _maintenanceService.ApplyDnsPresetAsync(DnsPreset.Quad9, p, ct));
        _btnDnsDhcp.Click += async (_, _) => await RunMaintenanceToolAsync(true, (p, ct) => _maintenanceService.ApplyDnsPresetAsync(DnsPreset.AutomaticDhcp, p, ct));
        _btnDnsFlush.Click += async (_, _) => await RunMaintenanceToolAsync(false, (p, ct) => _maintenanceService.FlushDnsCacheAsync(p, ct));
        _btnNetReset.Click += async (_, _) => await RunMaintenanceToolAsync(true, (p, ct) => _maintenanceService.ResetNetworkStackAsync(p, ct));

        dnsFlow.Controls.AddRange(new Control[] { _btnDnsCf, _btnDnsGoogle, _btnDnsQuad9, _btnDnsDhcp, _btnDnsFlush, _btnNetReset });
        _grpToolsDns.Content.Controls.Add(dnsFlow);
        layout.Controls.Add(_grpToolsDns, 0, 2);

        // 3. System Health Repair (DISM / SFC)
        _grpToolsRepair = new IosSectionCard(autoSizeContent: true) { Dock = DockStyle.Top };
        var repStack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, BackColor = Color.Transparent };
        _lblToolsRepairDesc = new Label { AutoSize = true, MaximumSize = new Size(760, 0), ForeColor = IosPalette.TextSecondary(false), BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 6) };
        var repBtns = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent };
        _btnRunDism = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnRunSfc = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnRunDism.Click += async (_, _) => await RunMaintenanceToolAsync(true, (p, ct) => _maintenanceService.RunDismRestoreHealthAsync(p, ct));
        _btnRunSfc.Click += async (_, _) => await RunMaintenanceToolAsync(true, (p, ct) => _maintenanceService.RunSfcScanNowAsync(p, ct));
        repBtns.Controls.AddRange(new Control[] { _btnRunDism, _btnRunSfc });
        repStack.Controls.AddRange(new Control[] { _lblToolsRepairDesc, repBtns });
        _grpToolsRepair.Content.Controls.Add(repStack);
        layout.Controls.Add(_grpToolsRepair, 0, 3);

        // 4. Live output console
        _grpToolsLog = new IosSectionCard { Dock = DockStyle.Fill, MinimumSize = new Size(0, 120), Margin = new Padding(0) };
        _txtToolsLog = new TextBox
        {
            Tag = "console_log",
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(18, 24, 38),
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Consolas", 9f)
        };
        _grpToolsLog.Content.Controls.Add(_txtToolsLog);
        layout.Controls.Add(_grpToolsLog, 0, 4);

        _tabTools.SizeChanged += (_, _) =>
        {
            int maxW = Math.Max(360, _tabTools.ClientSize.Width - 64);
            _lblToolsWuDesc.MaximumSize = new Size(maxW, 0);
            _lblToolsRepairDesc.MaximumSize = new Size(maxW, 0);
        };

        _tabTools.Controls.Add(layout);
    }

    private void BuildOverviewTab()
    {
        _tabOverview.AutoScroll = true;

        _overviewLayout = new TableLayoutPanel
        {
            Location = new Point(0, 0),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 5,
            Margin = new Padding(0),
            Padding = new Padding(0, 0, 6, 8)
        };
        _overviewLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _overviewLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));   // 0: System Health Score bar
        _overviewLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 144));  // 1: 6 Hardware cards
        _overviewLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));  // 2: 4 Mode cards
        _overviewLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 3: Options & Apply/Preview
        _overviewLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 4: Collapsible log drawer

        // 0. System Health Score Strip (0-100 + progress pill + ⓘ Health Details)
        _healthCard = new IosCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 14,
            Padding = new Padding(14, 8, 14, 8),
            Margin = new Padding(4, 0, 4, 6)
        };
        var healthRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        healthRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 24));
        healthRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        healthRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        healthRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _healthDot = new IosStatusDot
        {
            Dock = DockStyle.Fill,
            IsDark = _settings.DarkMode,
            DotColor = IosPalette.Green(_settings.DarkMode),
            Margin = new Padding(0, 0, 4, 0)
        };

        _lblHealthScore = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font(Font.FontFamily, 10.0f, FontStyle.Bold),
            ForeColor = IosPalette.TextPrimary(_settings.DarkMode),
            BackColor = Color.Transparent,
            Padding = new Padding(0, 0, 12, 0)
        };
        _pbHealthScore = new IosProgressBar
        {
            Dock = DockStyle.Fill,
            Height = 10,
            AutoHeatColor = false,
            AccentColor = IosPalette.Green(_settings.DarkMode),
            Value = 100,
            IsDark = _settings.DarkMode
        };
        var healthPbWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 13, 14, 13), BackColor = Color.Transparent };
        healthPbWrap.Controls.Add(_pbHealthScore);

        _btnHealthDetails = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnHealthDetails.Tag = "glass_accent";
        _btnHealthDetails.PillBackColor = IosPalette.Blue(_settings.DarkMode);
        _btnHealthDetails.PillForeColor = _settings.DarkMode ? Color.FromArgb(147, 197, 253) : Color.FromArgb(0, 85, 204);
        _btnHealthDetails.Margin = new Padding(0, 2, 0, 2);
        _btnHealthDetails.Click += (_, _) => ShowHealthAssessmentDialog();

        healthRow.Controls.Add(_healthDot, 0, 0);
        healthRow.Controls.Add(_lblHealthScore, 1, 0);
        healthRow.Controls.Add(healthPbWrap, 2, 0);
        healthRow.Controls.Add(_btnHealthDetails, 3, 0);
        _healthCard.Controls.Add(healthRow);
        _overviewLayout.Controls.Add(_healthCard, 0, 0);

        // 1. Hardware cards (3x2 grid — Clean Minimalist Liquid Glass Cards, click for full specs)
        var hwGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Margin = new Padding(0, 0, 0, 6) };
        for (int c = 0; c < 3; c++) hwGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        for (int r = 0; r < 2; r++) hwGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

        string[] cardKeys = { "os", "cpu", "ram", "disk", "power", "gpu" };
        for (int i = 0; i < cardKeys.Length; i++)
        {
            string capturedHwKey = cardKeys[i];
            var card = new IosCardPanel { Dock = DockStyle.Fill, CornerRadius = 14, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(4), Cursor = Cursors.Hand };
            var lblT = new Label { Dock = DockStyle.Top, AutoSize = true, ForeColor = IosPalette.TextSecondary(false), Font = new Font(Font.FontFamily, 8.2f, FontStyle.Bold), BackColor = Color.Transparent, Padding = new Padding(0, 0, 0, 2), Cursor = Cursors.Hand };
            var lblV = new Label { Dock = DockStyle.Top, AutoSize = true, ForeColor = IosPalette.TextPrimary(false), Font = new Font(Font.FontFamily, 9.8f, FontStyle.Bold), AutoEllipsis = true, BackColor = Color.Transparent, Padding = new Padding(0, 0, 0, 1), Cursor = Cursors.Hand };
            var lblS = new Label { Dock = DockStyle.Fill, ForeColor = IosPalette.TextSecondary(false), Font = new Font(Font.FontFamily, 8.0f), AutoEllipsis = true, BackColor = Color.Transparent, Visible = false };
            void OpenHwDetail(object? s, EventArgs e)
            {
                GlassDetailDialog.Show(
                    this,
                    _loc.T("ui.detail_badge_hw"),
                    $"{lblT.Text} — {lblV.Text}",
                    new[] { lblV.Text, lblS.Text },
                    _settings.DarkMode,
                    _loc.T("ui.detail_ok"));
            }
            card.Click += OpenHwDetail;
            lblT.Click += OpenHwDetail;
            lblV.Click += OpenHwDetail;
            card.Controls.Add(lblS);
            card.Controls.Add(lblV);
            card.Controls.Add(lblT);
            _hwCards[capturedHwKey] = (lblT, lblV, lblS);
            hwGrid.Controls.Add(card, i % 3, i / 3);
        }
        _overviewLayout.Controls.Add(hwGrid, 0, 1);

        // 2. 4 Mode cards (Minimalist: Big Title + 1-line short subtitle + Select & ⓘ Detail glass buttons)
        var modeGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0, 0, 0, 6) };
        for (int c = 0; c < 4; c++) modeGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

        OptimizationMode[] modes = { OptimizationMode.Laptop8Gb, OptimizationMode.DesktopPerformance, OptimizationMode.EsportsGaming, OptimizationMode.Safe };
        for (int i = 0; i < modes.Length; i++)
        {
            var mode = modes[i];
            var card = new IosCardPanel { Tag = "mode_card", Dock = DockStyle.Fill, CornerRadius = 14, Padding = new Padding(12, 9, 12, 9), Margin = new Padding(4), Cursor = Cursors.Hand };
            var badge = new Label { Tag = "badge", Dock = DockStyle.Top, AutoSize = true, ForeColor = IosPalette.Blue(false), Font = new Font(Font.FontFamily, 8.0f, FontStyle.Bold), Visible = false, BackColor = Color.Transparent, Padding = new Padding(0, 0, 0, 2) };
            var title = new Label { Dock = DockStyle.Top, AutoSize = true, ForeColor = IosPalette.TextPrimary(false), Font = new Font(Font.FontFamily, 10.2f, FontStyle.Bold), BackColor = Color.Transparent, Padding = new Padding(0, 0, 0, 3) };
            var desc = new Label { Dock = DockStyle.Fill, ForeColor = IosPalette.TextSecondary(false), Font = new Font(Font.FontFamily, 8.2f), AutoEllipsis = true, BackColor = Color.Transparent };

            var btnRow = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 30, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent, Margin = new Padding(0), Padding = new Padding(0) };
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));

            var btn = new IosButton { AutoSize = false, Dock = DockStyle.Fill, Height = 28, CornerRadius = 8, Margin = new Padding(0, 0, 4, 0) };
            btn.Click += (_, _) => SelectMode(mode, logChange: true);

            var btnInfo = new IosButton
            {
                Tag = "glass_neutral",
                AutoSize = false,
                Dock = DockStyle.Fill,
                Height = 28,
                CornerRadius = 8,
                IsGlass = true,
                IsDark = _settings.DarkMode,
                PillBackColor = Color.White,
                PillForeColor = IosPalette.TextPrimary(_settings.DarkMode),
                Margin = new Padding(2, 0, 0, 0)
            };
            btnInfo.Click += (_, _) => ShowModeDetailDialog(mode);
            _modeInfoButtons[mode] = btnInfo;

            btnRow.Controls.Add(btn, 0, 0);
            btnRow.Controls.Add(btnInfo, 1, 0);

            card.Click += (_, _) => SelectMode(mode, logChange: true);
            title.Click += (_, _) => SelectMode(mode, logChange: true);
            desc.Click += (_, _) => SelectMode(mode, logChange: true);

            card.Controls.Add(desc);
            card.Controls.Add(title);
            card.Controls.Add(badge);
            card.Controls.Add(btnRow);
            _modeCards[mode] = (card, badge, title, desc, btn);
            modeGrid.Controls.Add(card, i, 0);
        }
        _overviewLayout.Controls.Add(modeGrid, 0, 2);

        // 3. Action / options strip
        var optRow = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Margin = new Padding(4, 2, 4, 6) };
        optRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        optRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));

        var leftOpts = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
        _grpDesktopTimers = new IosSectionCard(autoSizeContent: true) { Dock = DockStyle.Top, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(0, 0, 0, 6) };
        var timerFlow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent };
        _lblMonitorTimeout = new Label { AutoSize = true, BackColor = Color.Transparent, Margin = new Padding(0, 6, 4, 0) };
        _numMonitorTimeout = new NumericUpDown { Minimum = 0, Maximum = 1440, Width = 68, Value = 15 };
        _lblSleepTimeout = new Label { AutoSize = true, BackColor = Color.Transparent, Margin = new Padding(12, 6, 4, 0) };
        _numSleepTimeout = new NumericUpDown { Minimum = 0, Maximum = 1440, Width = 68, Value = 0 };
        _numMonitorTimeout.ValueChanged += (_, _) => SaveOverviewSettings();
        _numSleepTimeout.ValueChanged += (_, _) => SaveOverviewSettings();
        timerFlow.Controls.AddRange(new Control[] { _lblMonitorTimeout, _numMonitorTimeout, _lblSleepTimeout, _numSleepTimeout });
        _grpDesktopTimers.Content.Controls.Add(timerFlow);

        _chkCreateRestorePoint = new IosToggleSwitch { IsDark = _settings.DarkMode, Margin = new Padding(2, 4, 2, 2) };
        _chkDryRun = new IosToggleSwitch { IsDark = _settings.DarkMode, Margin = new Padding(2, 2, 2, 2) };
        _chkCreateRestorePoint.CheckedChanged += (_, _) => SaveOverviewSettings();
        _chkDryRun.CheckedChanged += (_, _) => SaveOverviewSettings();
        leftOpts.Controls.AddRange(new Control[] { _grpDesktopTimers, _chkCreateRestorePoint, _chkDryRun });
        optRow.Controls.Add(leftOpts, 0, 0);

        var rightBtns = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, Padding = new Padding(0, 14, 0, 0), BackColor = Color.Transparent };
        _btnApply = new IosButton { Tag = "btn_primary", Height = 40, CornerRadius = 11, PillBackColor = IosPalette.Blue(_settings.DarkMode), PillForeColor = Color.White, Padding = new Padding(20, 6, 20, 6), Font = new Font(Font.FontFamily, 9.6f, FontStyle.Bold) };
        _btnApply.Click += async (_, _) => await RunApplyAsync(forceDryRun: false);

        var previewBtn = IosPalette.CreateGlassButton(_settings.DarkMode);
        previewBtn.Height = 40;
        previewBtn.CornerRadius = 11;
        previewBtn.Padding = new Padding(14, 6, 14, 6);
        previewBtn.Click += async (_, _) => await RunApplyAsync(forceDryRun: true);
        _btnPreview = previewBtn;

        rightBtns.Controls.Add(_btnApply);
        rightBtns.Controls.Add(_btnPreview);
        optRow.Controls.Add(rightBtns, 1, 0);
        _overviewLayout.Controls.Add(optRow, 0, 3);

        // 4. Collapsible Execution Log Drawer (starts collapsed for clean Liquid Glass breathing room)
        _grpLog = new IosCardPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, CornerRadius = 14, Padding = new Padding(14, 8, 14, 8), Margin = new Padding(4, 2, 4, 4) };
        var logStack = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent, Margin = new Padding(0) };
        logStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        logStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        logStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var logHeaderRow = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        _btnToggleLog = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnToggleLog.Dock = DockStyle.Right;
        _btnToggleLog.Height = 28;
        _btnToggleLog.Margin = new Padding(0);
        _btnToggleLog.Click += (_, _) => SetOverviewLogExpanded(!_isLogExpanded);

        _lblLogSummary = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            ForeColor = IosPalette.TextSecondary(_settings.DarkMode),
            BackColor = Color.Transparent
        };
        logHeaderRow.Controls.Add(_lblLogSummary);
        logHeaderRow.Controls.Add(_btnToggleLog);
        logStack.Controls.Add(logHeaderRow, 0, 0);

        _logBodyPanel = new Panel { Dock = DockStyle.Top, Height = 156, Visible = false, Padding = new Padding(0, 8, 0, 2), BackColor = Color.Transparent };
        _txtLog = new TextBox
        {
            Tag = "console_log",
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(18, 24, 38),
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Consolas", 9f)
        };
        _logBodyPanel.Controls.Add(_txtLog);
        logStack.Controls.Add(_logBodyPanel, 0, 1);

        _grpLog.Controls.Add(logStack);
        _overviewLayout.Controls.Add(_grpLog, 0, 4);

        void SyncOverviewWidth()
        {
            int w = Math.Max(680, _tabOverview.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4);
            _overviewLayout.Width = w;
            _overviewLayout.MinimumSize = new Size(w, 0);
        }

        _tabOverview.SizeChanged += (_, _) => SyncOverviewWidth();
        _tabOverview.Controls.Add(_overviewLayout);
    }

    private void SetOverviewLogExpanded(bool expanded)
    {
        _isLogExpanded = expanded;
        _logBodyPanel.Visible = expanded;
        _btnToggleLog.Text = expanded ? _loc.T("ui.log_collapse") : _loc.T("ui.log_expand");
    }

    private void ShowHealthAssessmentDialog()
    {
        if (_healthAssessment is null) return;
        var lines = new List<string>
        {
            _loc.T("health.score_summary", _healthAssessment.Score, _loc.T(_healthAssessment.GradeKey))
        };
        if (_healthAssessment.Findings.Count == 0)
        {
            lines.Add(_loc.T("health.no_issues"));
        }
        else
        {
            foreach (var f in _healthAssessment.Findings)
            {
                string prefix = f.Severity == HealthIssueSeverity.Critical ? "⚠ " : "• ";
                string msg = f.Arg0 is not null ? _loc.T(f.MessageKey, f.Arg0) : _loc.T(f.MessageKey);
                lines.Add($"{prefix}{msg} (-{f.PenaltyPoints})");
            }
        }
        GlassDetailDialog.Show(
            this,
            _loc.T("ui.detail_badge_health"),
            _loc.T("health.dialog_title", _healthAssessment.Score),
            lines,
            _settings.DarkMode,
            _loc.T("ui.detail_ok"),
            _loc.T("ui.copy_btn"));
    }

    private void ShowModeDetailDialog(OptimizationMode mode)
    {
        string descKey = mode switch
        {
            OptimizationMode.Laptop8Gb => "mode.laptop8gb.desc",
            OptimizationMode.DesktopPerformance => "mode.desktop.desc",
            OptimizationMode.EsportsGaming => "mode.esports.desc",
            _ => "mode.safe.desc"
        };
        var lines = new List<string> { _loc.T(descKey) };
        if (_profile is not null)
        {
            int count = HardwareAdvisor.EvaluateTweaks(mode, _profile, TweakCatalog.All).Count(e => e.IsRecommendedChecked);
            lines.Add(_loc.T("ui.mode_detail_count", count));
        }
        GlassDetailDialog.Show(
            this,
            _loc.T("ui.detail_badge_mode"),
            GetModeDisplayName(mode),
            lines,
            _settings.DarkMode,
            _loc.T("ui.detail_ok"));
    }

    private void BuildTweaksTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(0, 0, 0, 6), BackColor = Color.Transparent };
        _txtTweakSearch = new TextBox { Width = 195, Margin = new Padding(0, 4, 8, 4) };
        _txtTweakSearch.TextChanged += (_, _) => RebuildTweakListView();

        _cmbTweakCategory = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 122, Margin = new Padding(0, 4, 8, 4) };
        _cmbTweakCategory.SelectedIndexChanged += (_, _) =>
        {
            if (!_suppressUiEvents) RebuildTweakListView();
        };

        _btnTweakDetail = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnTweakDetail.Tag = "glass_accent";
        _btnTweakDetail.PillBackColor = IosPalette.Blue(_settings.DarkMode);
        _btnTweakDetail.PillForeColor = _settings.DarkMode ? Color.FromArgb(147, 197, 253) : Color.FromArgb(0, 85, 204);
        _btnTweakDetail.Click += (_, _) => ShowSelectedTweakDetail();

        _btnTweaksReset = IosPalette.CreatePrimaryButton(_settings.DarkMode);
        _btnTweaksSelectSafe = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnTweaksUnselectAll = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnTweaksReset.Click += (_, _) => SelectMode(_selectedMode, logChange: false);
        _btnTweaksSelectSafe.Click += (_, _) =>
        {
            _suppressUiEvents = true;
            foreach (var eval in _evaluatedTweaks)
            {
                _tweakCheckedState[eval.Definition.Id] = eval.IsApplicable && eval.Definition.Reversible && eval.Definition.Risk == TweakRisk.Safe;
            }
            _suppressUiEvents = false;
            RebuildTweakListView();
        };
        _btnTweaksUnselectAll.Click += (_, _) =>
        {
            _suppressUiEvents = true;
            foreach (var key in _tweakCheckedState.Keys.ToList()) _tweakCheckedState[key] = false;
            _suppressUiEvents = false;
            RebuildTweakListView();
        };
        bar.Controls.AddRange(new Control[] { _txtTweakSearch, _cmbTweakCategory, _btnTweakDetail, _btnTweaksReset, _btnTweaksSelectSafe, _btnTweaksUnselectAll });
        layout.Controls.Add(bar, 0, 0);

        var card = new IosSectionCard { Dock = DockStyle.Fill, Margin = new Padding(0) };
        _lvTweaks = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            CheckBoxes = true,
            FullRowSelect = true,
            GridLines = false,
            BorderStyle = BorderStyle.None
        };
        _lvTweaks.Columns.Add("", 290); // 0: Name
        _lvTweaks.Columns.Add("", 84);  // 1: Current Live State
        _lvTweaks.Columns.Add("", 100); // 2: Category
        _lvTweaks.Columns.Add("", 68);  // 3: Risk
        _lvTweaks.Columns.Add("", 72);  // 4: Reversible
        _lvTweaks.Columns.Add("", 310); // 5: Reason / Description
        _lvTweaks.DoubleClick += (_, _) => ShowSelectedTweakDetail();
        _lvTweaks.ItemChecked += (_, e) =>
        {
            if (_suppressUiEvents || e.Item.Tag is not EvaluatedTweak eval) return;
            if (e.Item.Checked && eval.WarningKey is not null)
            {
                var confirm = MessageBox.Show(this, _loc.T("overview.hibernate_laptop_confirm"), _loc.T("app.title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (confirm != DialogResult.Yes)
                {
                    _suppressUiEvents = true;
                    e.Item.Checked = false;
                    _suppressUiEvents = false;
                    _tweakCheckedState[eval.Definition.Id] = false;
                    return;
                }
            }
            _tweakCheckedState[eval.Definition.Id] = e.Item.Checked;
        };

        card.Content.Controls.Add(_lvTweaks);
        layout.Controls.Add(card, 0, 1);
        _tabTweaks.Controls.Add(layout);
    }

    private void ShowSelectedTweakDetail()
    {
        if (_lvTweaks.SelectedItems.Count == 0 || _lvTweaks.SelectedItems[0].Tag is not EvaluatedTweak eval)
        {
            return;
        }

        string liveState = FormatTweakLiveState(_tweakStates.TryGetValue(eval.Definition.Id, out var st) ? st : TweakCurrentState.Unknown);
        var lines = new List<string>
        {
            _loc.T(eval.Definition.DescriptionKey),
            $"{_loc.T("tweaks.col_state")}: {liveState} · {_loc.T("tweaks.col_category")}: {_loc.T($"cat.{eval.Definition.Category}")} · {_loc.T("tweaks.col_risk")}: {_loc.T($"risk.{eval.Definition.Risk}")} · {_loc.T("tweaks.col_reversible")}: {(eval.Definition.Reversible ? _loc.T("tweaks.yes") : _loc.T("tweaks.no"))}"
        };
        if (eval.ReasonKey is not null) lines.Add(_loc.T(eval.ReasonKey));
        if (eval.WarningKey is not null) lines.Add(_loc.T(eval.WarningKey));

        GlassDetailDialog.Show(
            this,
            _loc.T("ui.detail_badge_tweak"),
            _loc.T(eval.Definition.TitleKey),
            lines,
            _settings.DarkMode,
            _loc.T("ui.detail_ok"));
    }

    private void BuildStartupTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblStartupInfo = new Label { AutoSize = true, ForeColor = IosPalette.TextSecondary(false), Margin = new Padding(2, 2, 2, 6), BackColor = Color.Transparent };
        layout.Controls.Add(_lblStartupInfo, 0, 0);
        _tabStartup.SizeChanged += (_, _) => _lblStartupInfo.MaximumSize = new Size(Math.Max(360, _tabStartup.ClientSize.Width - 16), 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(0, 0, 0, 6), BackColor = Color.Transparent };
        _btnStartupEnable = IosPalette.CreatePrimaryButton(_settings.DarkMode);
        _btnStartupDisable = IosPalette.CreateDangerButton(_settings.DarkMode);
        _btnStartupRefresh = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnStartupEnable.Click += async (_, _) => await ToggleSelectedStartupAsync(true);
        _btnStartupDisable.Click += async (_, _) => await ToggleSelectedStartupAsync(false);
        _btnStartupRefresh.Click += async (_, _) => await RefreshStartupAsync();
        bar.Controls.AddRange(new Control[] { _btnStartupEnable, _btnStartupDisable, _btnStartupRefresh });
        layout.Controls.Add(bar, 0, 1);

        var card = new IosSectionCard { Dock = DockStyle.Fill, Margin = new Padding(0) };
        _lvStartup = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = false, BorderStyle = BorderStyle.None, MultiSelect = false };
        _lvStartup.Columns.Add("", 200);
        _lvStartup.Columns.Add("", 90);
        _lvStartup.Columns.Add("", 150);
        _lvStartup.Columns.Add("", 480);
        card.Content.Controls.Add(_lvStartup);
        layout.Controls.Add(card, 0, 2);

        _tabStartup.Controls.Add(layout);
    }

    private void BuildAppxTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblAppxInfo = new Label { AutoSize = true, ForeColor = IosPalette.TextSecondary(false), Margin = new Padding(2, 2, 2, 6), BackColor = Color.Transparent };
        layout.Controls.Add(_lblAppxInfo, 0, 0);
        _tabAppx.SizeChanged += (_, _) => _lblAppxInfo.MaximumSize = new Size(Math.Max(360, _tabAppx.ClientSize.Width - 16), 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(0, 0, 0, 6), BackColor = Color.Transparent };
        _btnAppxScan = IosPalette.CreatePrimaryButton(_settings.DarkMode);
        _btnAppxSelectRec = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnAppxRemove = IosPalette.CreateDangerButton(_settings.DarkMode);
        _btnAppxScan.Click += async (_, _) => await ScanAppxAsync();
        _btnAppxSelectRec.Click += (_, _) =>
        {
            foreach (ListViewItem lvi in _lvAppx.Items)
            {
                if (lvi.Tag is InstalledAppxItem item) lvi.Checked = item.CatalogEntry.RecommendedRemove;
            }
        };
        _btnAppxRemove.Click += async (_, _) => await RemoveSelectedAppxAsync();
        bar.Controls.AddRange(new Control[] { _btnAppxScan, _btnAppxSelectRec, _btnAppxRemove });
        layout.Controls.Add(bar, 0, 1);

        var card = new IosSectionCard { Dock = DockStyle.Fill, Margin = new Padding(0) };
        _lvAppx = new ListView { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, GridLines = false, BorderStyle = BorderStyle.None };
        _lvAppx.Columns.Add("", 240);
        _lvAppx.Columns.Add("", 100);
        _lvAppx.Columns.Add("", 130);
        _lvAppx.Columns.Add("", 440);
        card.Content.Controls.Add(_lvAppx);
        layout.Controls.Add(card, 0, 2);

        _tabAppx.Controls.Add(layout);
    }

    private void BuildTrayTab()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(6)
        };

        var ramBox = new IosCardPanel { Width = 780, Height = 204, CornerRadius = 14, Padding = new Padding(16, 12, 16, 12) };
        _lblCpuLive = new Label { Dock = DockStyle.Top, AutoSize = true, Font = new Font(Font.FontFamily, 10.2f, FontStyle.Bold), ForeColor = IosPalette.Blue(_settings.DarkMode), BackColor = Color.Transparent, Padding = new Padding(0, 0, 0, 5) };
        _pbCpu = new IosProgressBar { Dock = DockStyle.Top, Height = 12, Minimum = 0, Maximum = 100, IsDark = _settings.DarkMode };
        var spacer = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Color.Transparent };
        _lblRamLive = new Label { Dock = DockStyle.Top, AutoSize = true, Font = new Font(Font.FontFamily, 10.2f, FontStyle.Bold), ForeColor = IosPalette.TextPrimary(_settings.DarkMode), BackColor = Color.Transparent, Padding = new Padding(0, 0, 0, 5) };
        _pbRam = new IosProgressBar { Dock = DockStyle.Top, Height = 12, Minimum = 0, Maximum = 100, IsDark = _settings.DarkMode };
        var cleanRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, WrapContents = true, Padding = new Padding(0, 6, 0, 0), BackColor = Color.Transparent };
        _btnCleanNow = IosPalette.CreatePrimaryButton(_settings.DarkMode);
        _btnCleanNow.Click += async (_, _) =>
        {
            _btnCleanNow.Enabled = false;
            try
            {
                await _trayContext.RunMemoryCleanAsync(MemoryCleanTrigger.Manual, showBalloon: true);
            }
            finally
            {
                _btnCleanNow.Enabled = true;
            }
        };
        _lblLastClean = new Label { AutoSize = true, ForeColor = IosPalette.TextSecondary(_settings.DarkMode), BackColor = Color.Transparent, Margin = new Padding(12, 8, 0, 0) };
        cleanRow.Controls.AddRange(new Control[] { _btnCleanNow, _lblLastClean });
        ramBox.Controls.Add(cleanRow);
        ramBox.Controls.Add(_pbRam);
        ramBox.Controls.Add(_lblRamLive);
        ramBox.Controls.Add(spacer);
        ramBox.Controls.Add(_pbCpu);
        ramBox.Controls.Add(_lblCpuLive);
        panel.Controls.Add(ramBox);

        _lblHighRamAdvisory = CreateBannerLabel(Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14));
        _lblHighRamAdvisory.Width = 780;
        _lblHighRamAdvisory.MaximumSize = new Size(780, 0);
        _lblHighRamAdvisory.Margin = new Padding(0, 8, 0, 4);
        _lblHighRamAdvisory.Visible = false;
        panel.Controls.Add(_lblHighRamAdvisory);

        var settingsBox = new IosCardPanel { Width = 780, AutoSize = true, CornerRadius = 14, Padding = new Padding(16, 12, 16, 14), Margin = new Padding(0, 6, 0, 8) };
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, BackColor = Color.Transparent };

        var displayModeRow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 2, 0, 8), BackColor = Color.Transparent };
        _lblTrayDisplayMode = new Label { AutoSize = true, Margin = new Padding(0, 6, 8, 0), BackColor = Color.Transparent };
        _cmbTrayDisplayMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 340 };
        displayModeRow.Controls.AddRange(new Control[] { _lblTrayDisplayMode, _cmbTrayDisplayMode });

        var schedRow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 2, 0, 6), BackColor = Color.Transparent };
        _chkEnableScheduled = new IosToggleSwitch { IsDark = _settings.DarkMode, Margin = new Padding(0, 2, 14, 0) };
        _lblIntervalMin = new Label { AutoSize = true, Margin = new Padding(0, 6, 4, 0), BackColor = Color.Transparent };
        _numIntervalMin = new NumericUpDown { Minimum = 5, Maximum = 1440, Width = 68, Value = 30 };
        schedRow.Controls.AddRange(new Control[] { _chkEnableScheduled, _lblIntervalMin, _numIntervalMin });

        var threshRow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 2, 0, 6), BackColor = Color.Transparent };
        _chkEnableThreshold = new IosToggleSwitch { IsDark = _settings.DarkMode, Margin = new Padding(0, 2, 14, 0) };
        _lblThresholdPct = new Label { AutoSize = true, Margin = new Padding(0, 6, 4, 0), BackColor = Color.Transparent };
        _numThresholdPct = new NumericUpDown { Minimum = 50, Maximum = 98, Width = 64, Value = 80 };
        _lblCooldownMin = new Label { AutoSize = true, Margin = new Padding(14, 6, 4, 0), BackColor = Color.Transparent };
        _numCooldownMin = new NumericUpDown { Minimum = 1, Maximum = 120, Width = 64, Value = 5 };
        threshRow.Controls.AddRange(new Control[] { _chkEnableThreshold, _lblThresholdPct, _numThresholdPct, _lblCooldownMin, _numCooldownMin });

        _chkCleanStandby = new IosToggleSwitch { IsDark = _settings.DarkMode, Margin = new Padding(0, 4, 0, 4) };
        _chkAutostartHidden = new IosToggleSwitch { IsDark = _settings.DarkMode, Margin = new Padding(0, 4, 0, 4) };
        _chkMinimizeOnClose = new IosToggleSwitch { IsDark = _settings.DarkMode, Margin = new Padding(0, 4, 0, 4) };
        _chkLaptopAutoPower = new IosToggleSwitch { IsDark = _settings.DarkMode, Margin = new Padding(0, 4, 0, 4) };
        _chkEnableHealthAlerts = new IosToggleSwitch { IsDark = _settings.DarkMode, Margin = new Padding(0, 4, 0, 4) };
        _chkEnableGameFocus = new IosToggleSwitch { IsDark = _settings.DarkMode, Margin = new Padding(0, 4, 0, 10) };

        _btnSaveTray = IosPalette.CreatePrimaryButton(_settings.DarkMode);
        _btnSaveTray.Click += async (_, _) => await SaveTraySettingsAsync();

        stack.Controls.AddRange(new Control[] { displayModeRow, schedRow, threshRow, _chkCleanStandby, _chkAutostartHidden, _chkMinimizeOnClose, _chkLaptopAutoPower, _chkEnableHealthAlerts, _chkEnableGameFocus, _btnSaveTray });
        settingsBox.Controls.Add(stack);
        panel.Controls.Add(settingsBox);

        panel.SizeChanged += (_, _) =>
        {
            int cardW = Math.Max(520, panel.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 20);
            ramBox.Width = cardW;
            settingsBox.Width = cardW;
            _lblHighRamAdvisory.Width = cardW;
            _lblHighRamAdvisory.MaximumSize = new Size(cardW, 0);
        };

        _tabTray.Controls.Add(panel);
    }

    private void BuildHistoryTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblHistoryInfo = new Label { AutoSize = true, ForeColor = IosPalette.TextSecondary(false), Margin = new Padding(2, 2, 2, 6), BackColor = Color.Transparent };
        layout.Controls.Add(_lblHistoryInfo, 0, 0);
        _tabHistory.SizeChanged += (_, _) => _lblHistoryInfo.MaximumSize = new Size(Math.Max(360, _tabHistory.ClientSize.Width - 16), 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(0, 0, 0, 6), BackColor = Color.Transparent };
        _btnRevertSelected = IosPalette.CreatePrimaryButton(_settings.DarkMode);
        _btnRevertBatch = IosPalette.CreateDangerButton(_settings.DarkMode);
        _btnOpenRstrui = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnHistoryRefresh = IosPalette.CreateGlassButton(_settings.DarkMode);
        _btnRevertSelected.Click += async (_, _) => await RevertSelectedAsync();
        _btnRevertBatch.Click += async (_, _) => await RevertSelectedBatchAsync();
        _btnOpenRstrui.Click += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = "rstrui.exe", UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        _btnHistoryRefresh.Click += (_, _) => LoadHistoryList();
        bar.Controls.AddRange(new Control[] { _btnRevertSelected, _btnRevertBatch, _btnOpenRstrui, _btnHistoryRefresh });
        layout.Controls.Add(bar, 0, 1);

        var card = new IosSectionCard { Dock = DockStyle.Fill, Margin = new Padding(0) };
        _lvHistory = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = false, BorderStyle = BorderStyle.None, MultiSelect = false };
        _lvHistory.Columns.Add("", 130);
        _lvHistory.Columns.Add("", 95);
        _lvHistory.Columns.Add("", 105);
        _lvHistory.Columns.Add("", 200);
        _lvHistory.Columns.Add("", 290);
        _lvHistory.Columns.Add("", 95);
        card.Content.Controls.Add(_lvHistory);
        layout.Controls.Add(card, 0, 2);

        _tabHistory.Controls.Add(layout);
    }

    private void ApplyFontForLocale(string languageCode)
    {
        string family = languageCode switch
        {
            "ja-JP" => "Yu Gothic UI",
            "en-US" => "Segoe UI",
            _ => "Microsoft JhengHei UI"
        };

        try
        {
            var baseFont = new Font(family, 9f, FontStyle.Regular);
            Font = baseFont;
            _lblTitle.Font = new Font(family, 15.5f, FontStyle.Bold);
            _lblSubtitle.Font = new Font(family, 8.8f);
            _btnApply.Font = new Font(family, 9.5f, FontStyle.Bold);
            foreach (var (_, t, v, s) in _hwCards.Values.Select(x => (0, x.Title, x.Value, x.Sub)))
            {
                t.Font = new Font(family, 8.2f, FontStyle.Bold);
                v.Font = new Font(family, 9.4f, FontStyle.Bold);
                s.Font = new Font(family, 8f);
            }
            foreach (var (_, badge, title, desc, _) in _modeCards.Values)
            {
                badge.Font = new Font(family, 8.2f, FontStyle.Bold);
                title.Font = new Font(family, 10.5f, FontStyle.Bold);
                desc.Font = new Font(family, 8.3f);
            }
        }
        catch
        {
            // Keep default font if requested family unavailable.
        }
    }

    private void ApplyLocalization()
    {
        string verTag = GetVersionTag();
        Text = $"{_loc.T("app.title")} {verTag} — {DeveloperCredit}";
        _lblTitle.Text = $"{_loc.T("app.title")} {verTag}";
        _lblSubtitle.Text = $"{_loc.T("app.subtitle")}  |  {DeveloperCredit}";
        _lblAdminBadge.Text = _isAdmin ? _loc.T("app.admin_yes") : _loc.T("app.admin_no");
        _btnRelaunchAdmin.Text = _loc.T("app.relaunch_admin");
        _btnRefreshHw.Text = _loc.T("app.refresh_hw");
        _btnCheckUpdate.Text = _latestAvailableUpdate is { UpdateAvailable: true }
            ? _loc.T("update.new_badge_btn", _latestAvailableUpdate.LatestVersion)
            : _loc.T("update.check_btn");
        _btnThemeToggle.Text = _settings.DarkMode ? _loc.T("app.light_mode") : _loc.T("app.dark_mode");
        _lblLang.Text = _loc.T("app.language");
        _lblAdminWarnBanner.Text = _loc.T("overview.need_admin_warn");

        _navButtons["overview"].Text = _loc.T("tab.overview");
        _navButtons["tweaks"].Text = _loc.T("tab.tweaks");
        _navButtons["monitor"].Text = _loc.T("tab.monitor");
        _navButtons["clinic"].Text = _loc.T("tab.clinic");
        _clinicPanel.ApplyLocalization();
        _navButtons["tools"].Text = _loc.T("tab.tools");
        _navButtons["startup"].Text = _loc.T("tab.startup");
        _navButtons["appx"].Text = _loc.T("tab.appx");
        _navButtons["tray"].Text = _loc.T("tab.tray");
        _navButtons["history"].Text = _loc.T("tab.history");
        foreach (var nb in _navButtons.Values) nb.Invalidate();
        UpdateActivePageTitle();

        _lblMonitorNote.Text = _loc.T("mon.note");
        _monCards["cpu"].Title.Text = _loc.T("mon.cpu_card");
        _monCards["ram"].Title.Text = _loc.T("mon.ram_card");
        _monCards["gpu"].Title.Text = _loc.T("mon.gpu_card");
        _monCards["net"].Title.Text = _loc.T("mon.net_card");
        _monCards["disk_io"].Title.Text = _loc.T("mon.disk_io_card");
        _monCards["battery"].Title.Text = _loc.T("mon.battery_card");
        _btnRefreshHealth.Text = _loc.T("mon.refresh_health");
        _grpDrives.Text = _loc.T("mon.drives_title");
        _lvDrives.Columns[0].Text = _loc.T("mon.drive_col_name");
        _lvDrives.Columns[1].Text = _loc.T("mon.drive_col_free");
        _lvDrives.Columns[2].Text = _loc.T("mon.drive_col_total");
        _lvDrives.Columns[3].Text = _loc.T("mon.drive_col_used");
        _grpDiskHealth.Text = _loc.T("mon.health_title");
        _lvDiskHealth.Columns[0].Text = _loc.T("mon.health_col_disk");
        _lvDiskHealth.Columns[1].Text = _loc.T("mon.health_col_type");
        _lvDiskHealth.Columns[2].Text = _loc.T("mon.health_col_life");
        _lvDiskHealth.Columns[3].Text = _loc.T("mon.health_col_temp");
        _lvDiskHealth.Columns[4].Text = _loc.T("mon.health_col_hours");
        _lvDiskHealth.Columns[5].Text = _loc.T("mon.health_col_errors");

        _btnToolsCancel.Text = _loc.T("ui.cancel_task");
        _grpToolsWu.Text = _loc.T("tools.wu_group");
        _lblToolsWuDesc.Text = _loc.T("tools.wu_reset_desc");
        _btnToolsWuReset.Text = _loc.T("tools.wu_reset_btn");
        _grpToolsDns.Text = _loc.T("tools.dns_group");
        _btnDnsCf.Text = _loc.T("tools.dns_cf_btn");
        _btnDnsGoogle.Text = _loc.T("tools.dns_google_btn");
        _btnDnsQuad9.Text = _loc.T("tools.dns_quad9_btn");
        _btnDnsDhcp.Text = _loc.T("tools.dns_dhcp_btn");
        _btnDnsFlush.Text = _loc.T("tools.dns_flush_btn");
        _btnNetReset.Text = _loc.T("tools.net_reset_btn");
        _grpToolsRepair.Text = _loc.T("tools.repair_group");
        _lblToolsRepairDesc.Text = _loc.T("tools.repair_desc");
        _btnRunDism.Text = _loc.T("tools.dism_btn");
        _btnRunSfc.Text = _loc.T("tools.sfc_btn");
        _grpToolsLog.Text = _loc.T("tools.log_title");

        _btnHealthDetails.Text = _loc.T("health.details_btn");
        if (_healthAssessment is null)
        {
            _lblHealthScore.Text = _loc.T("health.scanning");
        }
        else
        {
            UpdateHealthScoreCard();
        }

        _hwCards["os"].Title.Text = _loc.T("hw.os");
        _hwCards["cpu"].Title.Text = _loc.T("hw.cpu");
        _hwCards["ram"].Title.Text = _loc.T("hw.ram");
        _hwCards["disk"].Title.Text = _loc.T("hw.disk");
        _hwCards["power"].Title.Text = _loc.T("hw.power");
        _hwCards["gpu"].Title.Text = _loc.T("hw.gpu");

        _modeCards[OptimizationMode.Laptop8Gb].Title.Text = _loc.T("mode.laptop8gb.title");
        _modeCards[OptimizationMode.Laptop8Gb].Desc.Text = _loc.T("mode.laptop8gb.short");
        _modeCards[OptimizationMode.DesktopPerformance].Title.Text = _loc.T("mode.desktop.title");
        _modeCards[OptimizationMode.DesktopPerformance].Desc.Text = _loc.T("mode.desktop.short");
        _modeCards[OptimizationMode.EsportsGaming].Title.Text = _loc.T("mode.esports.title");
        _modeCards[OptimizationMode.EsportsGaming].Desc.Text = _loc.T("mode.esports.short");
        _modeCards[OptimizationMode.Safe].Title.Text = _loc.T("mode.safe.title");
        _modeCards[OptimizationMode.Safe].Desc.Text = _loc.T("mode.safe.short");
        foreach (var infoBtn in _modeInfoButtons.Values)
        {
            infoBtn.Text = _loc.T("ui.detail_btn");
        }
        UpdateModeCardVisuals();

        _grpDesktopTimers.Text = _loc.T("overview.desktop_timers");
        _lblMonitorTimeout.Text = _loc.T("overview.monitor_timeout");
        _lblSleepTimeout.Text = _loc.T("overview.sleep_timeout");
        _chkCreateRestorePoint.Text = _loc.T("overview.create_restore");
        _chkDryRun.Text = _loc.T("overview.dry_run");
        _btnApply.Text = _loc.T("overview.apply_btn");
        _btnPreview.Text = _loc.T("overview.preview_btn");
        _btnToggleLog.Text = _isLogExpanded ? _loc.T("ui.log_collapse") : _loc.T("ui.log_expand");
        if (string.IsNullOrWhiteSpace(_txtLog.Text))
        {
            _lblLogSummary.Text = _loc.T("ui.log_ready");
        }

        if (_profile is null)
        {
            _btnSmartRec.Text = _loc.T("ui.smart_rec_scanning");
        }
        SetTextBoxCueBanner(_txtTweakSearch, _loc.T("tweaks.search_placeholder"));
        _btnTweakDetail.Text = _loc.T("ui.detail_btn_long");
        var prevCat = (_cmbTweakCategory.SelectedItem as TweakCategoryOption)?.Category;
        _suppressUiEvents = true;
        _cmbTweakCategory.Items.Clear();
        _cmbTweakCategory.Items.Add(new TweakCategoryOption(null, _loc.T("tweaks.cat_all")));
        int selectedCatIdx = 0;
        foreach (TweakCategory cat in Enum.GetValues(typeof(TweakCategory)))
        {
            int idx = _cmbTweakCategory.Items.Add(new TweakCategoryOption(cat, _loc.T($"cat.{cat}")));
            if (prevCat.HasValue && prevCat.Value == cat) selectedCatIdx = idx;
        }
        _cmbTweakCategory.SelectedIndex = selectedCatIdx;
        _suppressUiEvents = false;

        _lvTweaks.Columns[0].Text = _loc.T("tweaks.col_name");
        _lvTweaks.Columns[1].Text = _loc.T("tweaks.col_state");
        _lvTweaks.Columns[2].Text = _loc.T("tweaks.col_category");
        _lvTweaks.Columns[3].Text = _loc.T("tweaks.col_risk");
        _lvTweaks.Columns[4].Text = _loc.T("tweaks.col_reversible");
        _lvTweaks.Columns[5].Text = _loc.T("tweaks.col_reason");
        _btnTweaksReset.Text = _loc.T("tweaks.reset_defaults");
        _btnTweaksSelectSafe.Text = _loc.T("tweaks.select_all_safe");
        _btnTweaksUnselectAll.Text = _loc.T("tweaks.unselect_all");

        _lblStartupInfo.Text = _loc.T("startup.info");
        _lvStartup.Columns[0].Text = _loc.T("startup.col_name");
        _lvStartup.Columns[1].Text = _loc.T("startup.col_status");
        _lvStartup.Columns[2].Text = _loc.T("startup.col_location");
        _lvStartup.Columns[3].Text = _loc.T("startup.col_command");
        _btnStartupEnable.Text = _loc.T("startup.enable_btn");
        _btnStartupDisable.Text = _loc.T("startup.disable_btn");
        _btnStartupRefresh.Text = _loc.T("startup.refresh_btn");

        _lblAppxInfo.Text = _loc.T("appx.info");
        _lvAppx.Columns[0].Text = _loc.T("appx.col_name");
        _lvAppx.Columns[1].Text = _loc.T("appx.col_category");
        _lvAppx.Columns[2].Text = _loc.T("appx.col_version");
        _lvAppx.Columns[3].Text = _loc.T("appx.col_desc");
        _btnAppxScan.Text = _loc.T("appx.scan_btn");
        _btnAppxSelectRec.Text = _loc.T("appx.select_rec_btn");
        _btnAppxRemove.Text = _loc.T("appx.remove_btn");

        _lblTrayDisplayMode.Text = _loc.T("tray.display_mode");
        var currentDisplayMode = _cmbTrayDisplayMode.SelectedItem is TrayDisplayOption curOpt
            ? curOpt.Mode
            : _settings.Tray.DisplayMode;
        _cmbTrayDisplayMode.Items.Clear();
        _cmbTrayDisplayMode.Items.AddRange(new object[]
        {
            new TrayDisplayOption(TrayDisplayMode.DualSideBySideCpuRam, _loc.T("tray.mode_dual_side_by_side")),
            new TrayDisplayOption(TrayDisplayMode.SingleStackedCpuRam, _loc.T("tray.mode_single_stacked")),
            new TrayDisplayOption(TrayDisplayMode.RamOnly, _loc.T("tray.mode_ram_only"))
        });
        SelectTrayDisplayModeItem(currentDisplayMode);

        _btnCleanNow.Text = _loc.T("tray.clean_now_btn");
        _lblHighRamAdvisory.Text = _loc.T("tray.high_ram_advisory");
        _chkEnableScheduled.Text = _loc.T("tray.enable_scheduled");
        _lblIntervalMin.Text = _loc.T("tray.interval_min");
        _chkEnableThreshold.Text = _loc.T("tray.enable_threshold");
        _lblThresholdPct.Text = _loc.T("tray.threshold_pct");
        _lblCooldownMin.Text = _loc.T("tray.cooldown_min");
        _chkCleanStandby.Text = _loc.T("tray.clean_standby");
        _chkAutostartHidden.Text = _loc.T("tray.autostart_hidden");
        _chkMinimizeOnClose.Text = _loc.T("tray.minimize_on_close");
        _chkLaptopAutoPower.Text = _loc.T("tray.laptop_auto_power");
        _chkEnableHealthAlerts.Text = _loc.T("tray.enable_health_alerts");
        _chkEnableGameFocus.Text = _loc.T("tray.enable_game_focus");
        _btnSaveTray.Text = _loc.T("tray.save_btn");
        if (_trayContext.LastCleanResult is null)
        {
            _lblLastClean.Text = _loc.T("tray.never_cleaned");
        }

        _lblHistoryInfo.Text = _loc.T("history.info");
        _lvHistory.Columns[0].Text = _loc.T("history.col_time");
        _lvHistory.Columns[1].Text = _loc.T("history.col_batch");
        _lvHistory.Columns[2].Text = _loc.T("history.col_mode");
        _lvHistory.Columns[3].Text = _loc.T("history.col_item");
        _lvHistory.Columns[4].Text = _loc.T("history.col_detail");
        _lvHistory.Columns[5].Text = _loc.T("history.col_status");
        _btnRevertSelected.Text = _loc.T("history.revert_selected");
        _btnRevertBatch.Text = _loc.T("history.revert_batch");
        _btnOpenRstrui.Text = _loc.T("history.open_rstrui");
        _btnHistoryRefresh.Text = _loc.T("history.refresh");
    }

    private void SelectTrayDisplayModeItem(TrayDisplayMode mode)
    {
        for (int i = 0; i < _cmbTrayDisplayMode.Items.Count; i++)
        {
            if (_cmbTrayDisplayMode.Items[i] is TrayDisplayOption opt && opt.Mode == mode)
            {
                _cmbTrayDisplayMode.SelectedIndex = i;
                return;
            }
        }
        if (_cmbTrayDisplayMode.Items.Count > 0)
        {
            _cmbTrayDisplayMode.SelectedIndex = 0;
        }
    }

    private void LoadSettingsIntoControls()
    {
        _suppressUiEvents = true;
        for (int i = 0; i < _cmbLang.Items.Count; i++)
        {
            if (_cmbLang.Items[i] is LangOption opt && string.Equals(opt.Code, _loc.CurrentLanguage, StringComparison.OrdinalIgnoreCase))
            {
                _cmbLang.SelectedIndex = i;
                break;
            }
        }

        _numMonitorTimeout.Value = WinOptSuite.Core.CompatMath.Clamp(_settings.DesktopMonitorTimeoutMinutes, 0, 1440);
        _numSleepTimeout.Value = WinOptSuite.Core.CompatMath.Clamp(_settings.DesktopSleepTimeoutMinutes, 0, 1440);
        _chkCreateRestorePoint.Checked = _settings.CreateRestorePointBeforeApply;
        _chkDryRun.Checked = _settings.DryRunMode;

        SelectTrayDisplayModeItem(_settings.Tray.DisplayMode);
        _chkEnableScheduled.Checked = _settings.Tray.EnableScheduledClean;
        _numIntervalMin.Value = WinOptSuite.Core.CompatMath.Clamp(_settings.Tray.ScheduledIntervalMinutes, 5, 1440);
        _chkEnableThreshold.Checked = _settings.Tray.EnableThresholdAutoClean;
        _numThresholdPct.Value = WinOptSuite.Core.CompatMath.Clamp(_settings.Tray.ThresholdPercent, 50, 98);
        _numCooldownMin.Value = WinOptSuite.Core.CompatMath.Clamp(_settings.Tray.CooldownMinutes, 1, 120);
        _chkCleanStandby.Checked = _settings.Tray.CleanStandbyList;
        _chkMinimizeOnClose.Checked = _settings.Tray.MinimizeToTrayOnClose;
        _chkLaptopAutoPower.Checked = _settings.Tray.AutoSwitchLaptopPowerOnAcChange;
        _chkEnableHealthAlerts.Checked = _settings.Tray.EnableHealthAlerts;
        _chkEnableGameFocus.Checked = _settings.Tray.EnableGameFocusMode;
        _suppressUiEvents = false;
    }

    private async Task SyncAutostartCheckboxAsync()
    {
        bool registered = await Task.Run(() => _autostartTask.IsRegistered());
        if (IsDisposed) return;
        _suppressUiEvents = true;
        _chkAutostartHidden.Checked = registered;
        _suppressUiEvents = false;
    }

    private async Task RefreshHardwareAsync(bool applyRecommendedMode)
    {
        _profile = await _hardwareDetector.DetectAsync();
        if (IsDisposed) return;

        bool isLaptop = _profile.Power.HasBattery || _profile.Power.FormFactor == FormFactor.Laptop;
        _trayContext.UpdateDeviceFormFactor(isLaptop);

        if (!_settings.TrayDefaultsInitialized)
        {
            _settings.Tray = HardwareAdvisor.GetRecommendedTrayDefaults(_profile);
            _settings.TrayDefaultsInitialized = true;
            _settingsStore.Save(_settings);
            LoadSettingsIntoControls();
            _trayContext.RefreshTrayLabels();
        }

        _recommendedMode = HardwareAdvisor.RecommendMode(_profile);
        _lblHighRamAdvisory.Visible = _profile.Ram.Tier == RamTier.High16GbOrMore;

        RefreshHardwareDisplay();
        if (applyRecommendedMode)
        {
            SelectMode(_recommendedMode, logChange: false);
        }
        else
        {
            _evaluatedTweaks = HardwareAdvisor.EvaluateTweaks(_selectedMode, _profile, TweakCatalog.All);
            RebuildTweakListView();
        }
    }

    private void RefreshHardwareDisplay()
    {
        if (_profile is null) return;

        _hwCards["os"].Value.Text = _profile.Os.Name;
        _hwCards["os"].Sub.Text = $"{_profile.Os.DisplayVersion} (Build {_profile.Os.BuildNumber})";

        _hwCards["cpu"].Value.Text = _profile.Cpu.Name;
        _hwCards["cpu"].Sub.Text = _loc.T("hw.cores_fmt", _profile.Cpu.PhysicalCores, _profile.Cpu.LogicalProcessors);

        _hwCards["ram"].Value.Text = _loc.T("hw.ram_fmt", _profile.Ram.TotalGb, _profile.Ram.UsedPercent);
        _hwCards["ram"].Sub.Text = _profile.Ram.Tier switch
        {
            RamTier.Low8GbOrLess => _loc.T("hw.ram_tier_low"),
            RamTier.High16GbOrMore => _loc.T("hw.ram_tier_high"),
            _ => _loc.T("hw.ram_tier_med")
        };

        var primaryDisk = _profile.Disks.FirstOrDefault(d => d.IsSystemDisk) ?? _profile.Disks.FirstOrDefault();
        string diskTypeLabel = _profile.PrimaryDiskType switch
        {
            DiskMediaType.Ssd => _loc.T("hw.disk_ssd"),
            DiskMediaType.Hdd => _loc.T("hw.disk_hdd"),
            _ => _loc.T("hw.disk_unknown")
        };
        _hwCards["disk"].Value.Text = primaryDisk is not null ? $"{diskTypeLabel} ({primaryDisk.SizeGb:F0} GB)" : diskTypeLabel;
        string trimText = _profile.PrimaryDiskType == DiskMediaType.Ssd ? $" | {(_profile.TrimEnabled ? _loc.T("hw.trim_on") : _loc.T("hw.trim_off"))}" : "";
        _hwCards["disk"].Sub.Text = primaryDisk is not null ? $"{primaryDisk.Model} [{primaryDisk.BusType}]{trimText}" : "";

        bool isLaptop = _profile.Power.HasBattery || _profile.Power.FormFactor == FormFactor.Laptop;
        _hwCards["power"].Value.Text = isLaptop ? _loc.T("hw.laptop") : _loc.T("hw.desktop");
        string pwrState = _profile.Power.IsOnAcPower ? _loc.T("hw.ac_power") : _loc.T("hw.battery_power");
        string hibState = _profile.Power.HibernateEnabled ? _loc.T("hw.hibernate_on") : _loc.T("hw.hibernate_off");
        _hwCards["power"].Sub.Text = $"{pwrState} | {hibState}";

        var discreteGpu = HardwareAdvisor.GetPrimaryDiscreteGamingGpu(_profile);
        var gpu = discreteGpu ?? _profile.Gpus.FirstOrDefault();
        _hwCards["gpu"].Value.Text = gpu?.Name ?? "—";
        _hwCards["gpu"].Sub.Text = gpu is not null && !string.IsNullOrEmpty(gpu.DriverVersion) ? $"Driver {gpu.DriverVersion}" : "";

        string modeName = GetModeDisplayName(_recommendedMode);
        string gpuSummaryPart = discreteGpu is not null ? $" · {discreteGpu.Name}" : "";
        string reasonSummary = $"{(isLaptop ? _loc.T("hw.laptop") : _loc.T("hw.desktop"))} · {_profile.Ram.TotalGb:F0}GB · {diskTypeLabel}{gpuSummaryPart}";
        var autoSummaryItems = HardwareAdvisor.GetAutoConfigSummaryKeys(_profile, _recommendedMode)
            .Select(k => _loc.T(k))
            .ToList();
        string autoSummaryLine = _loc.T("app.auto_summary_prefix", string.Join(" · ", autoSummaryItems));
        string recLine = _loc.T("app.recommend_banner", modeName, reasonSummary);
        _lblRecommendBanner.Text = $"{recLine}\n{autoSummaryLine}";

        string cpuAdvisoryKey = HardwareAdvisor.GetCpuAdvisoryKey(_profile.Cpu.ArchitectureClass) ?? "advisory.cpu_standard";
        string cpuAdvisoryText = _loc.T(cpuAdvisoryKey);
        _lblCpuAdvisory.Text = cpuAdvisoryText;

        _btnSmartRec.Text = _loc.T("ui.smart_rec_pill", modeName);
        _smartRecDetailLines = new List<string> { recLine };
        foreach (var item in autoSummaryItems)
        {
            _smartRecDetailLines.Add($"• {item}");
        }
        if (!string.IsNullOrWhiteSpace(cpuAdvisoryText))
        {
            _smartRecDetailLines.Add(cpuAdvisoryText);
        }
        UpdateModeCardVisuals();
        UpdateHealthScoreCard();
    }

    private void SelectMode(OptimizationMode mode, bool logChange)
    {
        _selectedMode = mode;
        if (_profile is not null)
        {
            _evaluatedTweaks = HardwareAdvisor.EvaluateTweaks(mode, _profile, TweakCatalog.All);
            _tweakCheckedState.Clear();
            foreach (var eval in _evaluatedTweaks)
            {
                _tweakCheckedState[eval.Definition.Id] = eval.IsRecommendedChecked;
            }
            RebuildTweakListView();
        }
        UpdateModeCardVisuals();
        if (logChange)
        {
            AppendLog($"[{DateTime.Now:HH:mm:ss}] {GetModeDisplayName(mode)} — {_loc.T("app.mode_applied_note")}");
        }
    }

    private void UpdateModeCardVisuals()
    {
        bool dark = _settings.DarkMode;
        foreach (var (mode, ui) in _modeCards)
        {
            bool isSelected = mode == _selectedMode;
            bool isRec = mode == _recommendedMode;
            ui.Badge.Visible = isRec;
            ui.Badge.Text = _loc.T("mode.recommended_badge");
            ui.Badge.ForeColor = IosPalette.Blue(dark);
            ui.Card.FillColor = isSelected ? IosPalette.CardSelected(dark) : IosPalette.Card(dark);
            ui.Card.BorderColor = isSelected ? IosPalette.Blue(dark) : IosPalette.Hairline(dark);
            ui.Card.Invalidate();
            ui.Btn.Text = isSelected ? _loc.T("mode.selected_btn") : _loc.T("mode.select_btn");
            ui.Btn.PillBackColor = isSelected ? IosPalette.Blue(dark) : IosPalette.SecondaryFill(dark);
            ui.Btn.PillForeColor = isSelected ? Color.White : IosPalette.TextPrimary(dark);
            ui.Btn.Invalidate();
        }
    }

    private async Task RefreshPostStartupDiagnosticsAsync()
    {
        try
        {
            var statesTask = Task.Run(() => TweakStateInspector.InspectAll(TweakCatalog.All, _registryService, _serviceControl, _profile));
            var crashesTask = _itClinicService.AnalyzeRecentCrashesAsync(30);
            await Task.WhenAll(statesTask, crashesTask);
            if (IsDisposed) return;

            _tweakStates = statesTask.Result;
            _recentCrashCount = crashesTask.Result.Count;
            UpdateHealthScoreCard();
            RebuildTweakListView();
        }
        catch
        {
            // Background inspection should never interrupt user workflow.
        }
    }

    private async Task RefreshTweakStatesAsync()
    {
        try
        {
            var map = await Task.Run(() => TweakStateInspector.InspectAll(TweakCatalog.All, _registryService, _serviceControl, _profile));
            if (IsDisposed) return;
            _tweakStates = map;
            RebuildTweakListView();
        }
        catch { }
    }

    private static double? GetSystemDriveFreeGb()
    {
        try
        {
            string root = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
            var di = new DriveInfo(root);
            if (di.IsReady) return di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
        }
        catch { }
        return null;
    }

    private void UpdateHealthScoreCard()
    {
        if (_profile is null || IsDisposed) return;
        int enabledStartups = _startupItems.Count(s => s.IsEnabled);
        double? sysFreeGb = GetSystemDriveFreeGb();
        _healthAssessment = SystemHealthScorer.Evaluate(_profile, enabledStartups, sysFreeGb, _recentCrashCount);

        string grade = _loc.T(_healthAssessment.GradeKey);
        int issues = _healthAssessment.Findings.Count;
        _lblHealthScore.Text = issues == 0
            ? _loc.T("health.bar_perfect", _healthAssessment.Score, grade)
            : _loc.T("health.bar_issues", _healthAssessment.Score, grade, issues);

        Color accent = _healthAssessment.Score >= 85
            ? IosPalette.Green(_settings.DarkMode)
            : _healthAssessment.Score >= 65
                ? IosPalette.Blue(_settings.DarkMode)
                : _healthAssessment.Score >= 50
                    ? IosPalette.Orange(_settings.DarkMode)
                    : IosPalette.Red(_settings.DarkMode);

        _pbHealthScore.Value = _healthAssessment.Score;
        _pbHealthScore.AccentColor = accent;
        _pbHealthScore.Invalidate();
        _healthDot.DotColor = accent;
    }

    private string FormatTweakLiveState(TweakCurrentState state) => state switch
    {
        TweakCurrentState.Applied => _loc.T("tweaks.state_applied"),
        TweakCurrentState.NotApplied => _loc.T("tweaks.state_not_applied"),
        TweakCurrentState.Partial => _loc.T("tweaks.state_partial"),
        _ => "—"
    };

    private void RebuildTweakListView()
    {
        _suppressUiEvents = true;
        _lvTweaks.BeginUpdate();
        _lvTweaks.Items.Clear();

        string query = (_txtTweakSearch?.Text ?? string.Empty).Trim();
        TweakCategory? selectedCat = (_cmbTweakCategory?.SelectedItem as TweakCategoryOption)?.Category;
        Color primaryFg = IosPalette.TextPrimary(_settings.DarkMode);
        Color mutedFg = IosPalette.TextSecondary(_settings.DarkMode);
        Color appliedFg = IosPalette.Green(_settings.DarkMode);

        foreach (var eval in _evaluatedTweaks)
        {
            if (selectedCat.HasValue && eval.Definition.Category != selectedCat.Value)
            {
                continue;
            }

            string rawTitle = _loc.T(eval.Definition.TitleKey);
            string title = eval.IsApplicable ? rawTitle : _loc.T("tweaks.na_prefix") + rawTitle;
            string catName = _loc.T($"cat.{eval.Definition.Category}");
            string desc = _loc.T(eval.Definition.DescriptionKey);
            string reason = eval.ReasonKey is not null ? _loc.T(eval.ReasonKey) : desc;
            if (eval.WarningKey is not null) reason = $"{_loc.T(eval.WarningKey)} {reason}";

            if (query.Length > 0 &&
                rawTitle.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                catName.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                desc.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                reason.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                eval.Definition.Id.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            var liveState = _tweakStates.TryGetValue(eval.Definition.Id, out var st) ? st : TweakCurrentState.Unknown;

            var item = new ListViewItem(title)
            {
                Checked = _tweakCheckedState.TryGetValue(eval.Definition.Id, out bool ck) && ck,
                Tag = eval,
                UseItemStyleForSubItems = false,
                ForeColor = eval.IsApplicable ? primaryFg : mutedFg
            };
            var stateSub = item.SubItems.Add(FormatTweakLiveState(liveState));
            stateSub.ForeColor = liveState == TweakCurrentState.Applied ? appliedFg : mutedFg;
            item.SubItems.Add(catName).ForeColor = eval.IsApplicable ? primaryFg : mutedFg;
            item.SubItems.Add(_loc.T($"risk.{eval.Definition.Risk}")).ForeColor = eval.IsApplicable ? primaryFg : mutedFg;
            item.SubItems.Add(eval.Definition.Reversible ? _loc.T("tweaks.yes") : _loc.T("tweaks.no")).ForeColor = eval.IsApplicable ? primaryFg : mutedFg;
            item.SubItems.Add(reason).ForeColor = mutedFg;
            _lvTweaks.Items.Add(item);
        }

        _lvTweaks.EndUpdate();
        _suppressUiEvents = false;
    }

    private void JumpToForceHibernateTweak()
    {
        _ = NavigateToAsync("tweaks");
        _suppressUiEvents = true;
        if (_cmbTweakCategory.Items.Count > 0) _cmbTweakCategory.SelectedIndex = 0;
        _suppressUiEvents = false;
        _txtTweakSearch.Text = "hibernate";
        foreach (ListViewItem item in _lvTweaks.Items)
        {
            if (item.Tag is EvaluatedTweak eval && eval.Definition.Id == "pwr_laptop_force_hibernate_disable_sleep")
            {
                item.Selected = true;
                item.EnsureVisible();
                break;
            }
        }
        _lvTweaks.Focus();
    }

    private async Task RunApplyAsync(bool forceDryRun)
    {
        if (_isBusy) return;

        var selectedDefs = _evaluatedTweaks
            .Where(e => _tweakCheckedState.TryGetValue(e.Definition.Id, out bool ck) && ck)
            .Select(e => e.Definition)
            .ToList();

        bool effectiveDryRun = forceDryRun || _chkDryRun.Checked;
        if (!effectiveDryRun && selectedDefs.Count > 0)
        {
            var confirm = MessageBox.Show(
                this,
                _loc.T("overview.apply_confirm", selectedDefs.Count, GetModeDisplayName(_selectedMode)),
                _loc.T("overview.apply_confirm_title"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;
        }

        _isBusy = true;
        _btnApply.Enabled = false;
        _btnPreview.Enabled = false;
        SetOverviewLogExpanded(true);

        var ramBefore = _hardwareDetector.GetCurrentRamInfo();
        double? diskBeforeGb = GetSystemDriveFreeGb();

        var progress = new Progress<ExecutionLogEntry>(entry => AppendLog($"[{entry.TimestampUtc.ToLocalTime():HH:mm:ss}] {entry.Message}"));
        try
        {
            var batchResult = await _engine.ApplyAsync(_selectedMode, selectedDefs, _settings, effectiveDryRun, progress);
            LoadHistoryList();
            if (!effectiveDryRun)
            {
                await RefreshHardwareAsync(applyRecommendedMode: false);
                await RefreshTweakStatesAsync();
                UpdateHealthScoreCard();
            }

            var ramAfter = _hardwareDetector.GetCurrentRamInfo();
            double? diskAfterGb = GetSystemDriveFreeGb();
            var summary = new OptimizationBeforeAfterReport(
                GetModeDisplayName(_selectedMode),
                batchResult.AppliedCount,
                batchResult.SkippedCount,
                batchResult.FailedCount,
                batchResult.BatchId,
                ramBefore.UsedPercent,
                ramAfter.UsedPercent,
                ramBefore.AvailableGb,
                ramAfter.AvailableGb,
                diskBeforeGb,
                diskAfterGb,
                effectiveDryRun);

            ShowBeforeAfterSummaryDialog(summary);
        }
        finally
        {
            _isBusy = false;
            _btnApply.Enabled = true;
            _btnPreview.Enabled = true;
        }
    }

    private void ShowBeforeAfterSummaryDialog(OptimizationBeforeAfterReport r)
    {
        var lines = new List<string>
        {
            _loc.T("summary.counts", r.AppliedCount, r.SkippedCount, r.FailedCount)
        };
        if (!r.IsDryRun)
        {
            lines.Add(_loc.T("summary.ram_compare", r.RamBeforePercent, r.RamAfterPercent, r.RamAvailBeforeGb, r.RamAvailAfterGb));
            if (r.SystemFreeBeforeGb.HasValue && r.SystemFreeAfterGb.HasValue)
            {
                lines.Add(_loc.T("summary.disk_compare", r.SystemFreeBeforeGb.Value, r.SystemFreeAfterGb.Value, r.FreedDiskMb));
            }
            if (!string.IsNullOrWhiteSpace(r.BatchId))
            {
                lines.Add(_loc.T("summary.batch_id", r.BatchId!));
            }
        }
        else
        {
            lines.Add(_loc.T("summary.dryrun_note"));
        }

        GlassDetailDialog.Show(
            this,
            r.IsDryRun ? _loc.T("summary.badge_dryrun") : _loc.T("summary.badge_done"),
            _loc.T("summary.title", r.ModeName),
            lines,
            _settings.DarkMode,
            _loc.T("ui.detail_ok"),
            _loc.T("ui.copy_btn"));
    }

    private async Task RefreshStartupAsync()
    {
        _startupItems = await _startupManager.GetItemsAsync();
        if (IsDisposed) return;
        RebuildStartupListView();
    }

    private void RebuildStartupListView()
    {
        Color primaryFg = IosPalette.TextPrimary(_settings.DarkMode);
        Color mutedFg = IosPalette.TextSecondary(_settings.DarkMode);
        _lvStartup.BeginUpdate();
        _lvStartup.Items.Clear();
        foreach (var s in _startupItems)
        {
            var item = new ListViewItem(s.Name) { Tag = s };
            item.SubItems.Add(s.IsEnabled ? _loc.T("startup.enabled") : _loc.T("startup.disabled"));
            item.SubItems.Add(s.Location.ToString());
            item.SubItems.Add(s.Command);
            item.ForeColor = s.IsEnabled ? primaryFg : mutedFg;
            _lvStartup.Items.Add(item);
        }
        _lvStartup.EndUpdate();
    }

    private async Task ToggleSelectedStartupAsync(bool enable)
    {
        if (_lvStartup.SelectedItems.Count == 0 || _lvStartup.SelectedItems[0].Tag is not StartupItem item) return;
        if (item.RequiresAdmin && !_isAdmin)
        {
            MessageBox.Show(this, _loc.T("startup.admin_needed"), _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            await _startupManager.SetEnabledAsync(item, enable);
            await RefreshStartupAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ScanAppxAsync()
    {
        _btnAppxScan.Enabled = false;
        _lblAppxInfo.Text = _loc.T("appx.scanning");
        try
        {
            _appxItems = await _appxManager.ScanInstalledBloatwareAsync();
            RebuildAppxListView();
        }
        finally
        {
            _lblAppxInfo.Text = _loc.T("appx.info");
            _btnAppxScan.Enabled = true;
        }
    }

    private void RebuildAppxListView()
    {
        _lvAppx.BeginUpdate();
        _lvAppx.Items.Clear();
        foreach (var app in _appxItems)
        {
            var item = new ListViewItem(_loc.T(app.CatalogEntry.DisplayNameKey))
            {
                Tag = app,
                Checked = false
            };
            item.SubItems.Add(app.CatalogEntry.Category);
            item.SubItems.Add(app.Version);
            item.SubItems.Add(_loc.T(app.CatalogEntry.DescriptionKey));
            _lvAppx.Items.Add(item);
        }
        _lvAppx.EndUpdate();
    }

    private async Task RemoveSelectedAppxAsync()
    {
        var selected = _lvAppx.CheckedItems.Cast<ListViewItem>()
            .Select(i => i.Tag as InstalledAppxItem)
            .Where(x => x is not null)
            .Cast<InstalledAppxItem>()
            .ToList();
        if (selected.Count == 0) return;

        var confirm = MessageBox.Show(this, _loc.T("appx.confirm_remove", selected.Count), _loc.T("app.title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;

        _btnAppxRemove.Enabled = false;
        int ok = 0, fail = 0;
        try
        {
            foreach (var app in selected)
            {
                var (succeeded, msg) = await _appxManager.RemovePackageAsync(app);
                if (succeeded) ok++;
                else
                {
                    fail++;
                    AppendLog($"[AppX] ✗ {app.PackageFullName}: {msg}");
                }
            }
            MessageBox.Show(this, _loc.T("appx.removed_summary", ok, fail), _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            await ScanAppxAsync();
        }
        finally
        {
            _btnAppxRemove.Enabled = true;
        }
    }

    private async Task SaveTraySettingsAsync()
    {
        if (_cmbTrayDisplayMode.SelectedItem is TrayDisplayOption modeOpt)
        {
            _settings.Tray.DisplayMode = modeOpt.Mode;
        }
        _settings.Tray.EnableScheduledClean = _chkEnableScheduled.Checked;
        _settings.Tray.ScheduledIntervalMinutes = (int)_numIntervalMin.Value;
        _settings.Tray.EnableThresholdAutoClean = _chkEnableThreshold.Checked;
        _settings.Tray.ThresholdPercent = (int)_numThresholdPct.Value;
        _settings.Tray.CooldownMinutes = (int)_numCooldownMin.Value;
        _settings.Tray.CleanStandbyList = _chkCleanStandby.Checked;
        _settings.Tray.StartWithWindowsHidden = _chkAutostartHidden.Checked;
        _settings.Tray.MinimizeToTrayOnClose = _chkMinimizeOnClose.Checked;
        _settings.Tray.AutoSwitchLaptopPowerOnAcChange = _chkLaptopAutoPower.Checked;
        _settings.Tray.EnableHealthAlerts = _chkEnableHealthAlerts.Checked;
        _settings.Tray.EnableGameFocusMode = _chkEnableGameFocus.Checked;

        _settingsStore.Save(_settings);
        _trayContext.ResetScheduledClock();
        _trayContext.RefreshTrayLabels();

        string? exePath = Application.ExecutablePath;
        if (!string.IsNullOrEmpty(exePath))
        {
            await _autostartTask.SetEnabledAsync(_chkAutostartHidden.Checked, exePath, _isAdmin);
        }

        MessageBox.Show(this, _loc.T("tray.saved_msg"), _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void LoadHistoryList()
    {
        var history = _backupStore.Load();
        _historyRecords = history.Records.OrderByDescending(r => r.TimestampUtc).ToList();
        Color primaryFg = IosPalette.TextPrimary(_settings.DarkMode);
        Color mutedFg = IosPalette.TextSecondary(_settings.DarkMode);

        _lvHistory.BeginUpdate();
        _lvHistory.Items.Clear();
        foreach (var rec in _historyRecords)
        {
            var item = new ListViewItem(rec.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm")) { Tag = rec };
            item.SubItems.Add(rec.BatchId);
            item.SubItems.Add(GetModeDisplayName(rec.Mode));
            item.SubItems.Add(_loc.T(rec.TitleKey));
            item.SubItems.Add(rec.Summary);
            string status = !rec.Reversible
                ? _loc.T("history.status_nonrev")
                : rec.IsReverted ? _loc.T("history.status_reverted") : _loc.T("history.status_applied");
            item.SubItems.Add(status);
            item.ForeColor = rec.IsReverted ? mutedFg : primaryFg;
            _lvHistory.Items.Add(item);
        }
        _lvHistory.EndUpdate();
    }

    private async Task RevertSelectedAsync()
    {
        if (_lvHistory.SelectedItems.Count == 0 || _lvHistory.SelectedItems[0].Tag is not TweakChangeRecord rec) return;
        if (!rec.Reversible || rec.IsReverted) return;

        var confirm = MessageBox.Show(this, _loc.T("history.confirm_revert", _loc.T(rec.TitleKey)), _loc.T("app.title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        var progress = new Progress<ExecutionLogEntry>(entry => AppendLog($"[{entry.TimestampUtc.ToLocalTime():HH:mm:ss}] {entry.Message}"));
        await _engine.RevertRecordAsync(rec.RecordId, progress);
        LoadHistoryList();
        await RefreshHardwareAsync(applyRecommendedMode: false);
        await RefreshTweakStatesAsync();
    }

    private async Task RevertSelectedBatchAsync()
    {
        if (_lvHistory.SelectedItems.Count == 0 || _lvHistory.SelectedItems[0].Tag is not TweakChangeRecord rec) return;
        var confirm = MessageBox.Show(this, _loc.T("history.confirm_revert_batch", rec.BatchId), _loc.T("app.title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        var progress = new Progress<ExecutionLogEntry>(entry => AppendLog($"[{entry.TimestampUtc.ToLocalTime():HH:mm:ss}] {entry.Message}"));
        await _engine.RevertBatchAsync(rec.BatchId, progress);
        LoadHistoryList();
        await RefreshHardwareAsync(applyRecommendedMode: false);
        await RefreshTweakStatesAsync();
    }

    private async Task PollLiveMonitorAsync(bool forceSlowRefresh)
    {
        if (_isMonitorPolling || IsDisposed) return;
        _isMonitorPolling = true;
        try
        {
            var snap = await _liveMonitor.CaptureSnapshotAsync(forceSlowRefresh);
            if (IsDisposed) return;
            _lastMonitorSnapshot = snap;
            RenderLiveMonitorSnapshot(snap);
        }
        catch
        {
            // Keep UI responsive on transient WMI/counter read errors.
        }
        finally
        {
            _isMonitorPolling = false;
        }
    }

    private void RenderLiveMonitorSnapshot(LiveSystemSnapshot snap)
    {
        if (IsDisposed) return;

        string na = _loc.T("mon.na_sensor");
        _monCards["cpu"].Value.Text = $"{snap.CpuUsagePercent}%";
        string clk = snap.CpuClockGhz.HasValue ? $"{snap.CpuClockGhz.Value:F2} GHz" : "—";
        string cTemp = snap.CpuTemperatureC.HasValue ? $"{snap.CpuTemperatureC.Value} °C" : na;
        _monCards["cpu"].Sub.Text = _loc.T("mon.clock_temp_fmt", clk, cTemp);

        _monCards["ram"].Value.Text = _loc.T("hw.ram_fmt", snap.Ram.TotalGb, snap.Ram.UsedPercent);
        _monCards["ram"].Sub.Text = $"{snap.Ram.AvailableGb:F1} GB free / {snap.Ram.TotalGb:F1} GB";

        string gpuPct = snap.Gpu.UsagePercent.HasValue ? $"{snap.Gpu.UsagePercent.Value}%" : "—";
        _monCards["gpu"].Value.Text = string.IsNullOrWhiteSpace(snap.Gpu.Name) ? gpuPct : $"{gpuPct} — {snap.Gpu.Name}";
        string vram = snap.Gpu.VramUsedMb.HasValue
            ? (snap.Gpu.VramTotalMb.HasValue ? $"{snap.Gpu.VramUsedMb.Value:F0}/{snap.Gpu.VramTotalMb.Value:F0} MB" : $"{snap.Gpu.VramUsedMb.Value:F0} MB")
            : "—";
        string gTemp = snap.Gpu.TemperatureC.HasValue ? $"{snap.Gpu.TemperatureC.Value} °C" : na;
        string extraGpu = snap.Gpu.PowerWatts.HasValue ? $" ({snap.Gpu.PowerWatts.Value:F0}W)" : "";
        _monCards["gpu"].Sub.Text = _loc.T("mon.gpu_sub_fmt", vram, gTemp) + extraGpu;

        _monCards["net"].Value.Text = _loc.T("mon.net_val_fmt", FormatNetSpeed(snap.NetDownloadKbPerSec), FormatNetSpeed(snap.NetUploadKbPerSec));
        _monCards["net"].Sub.Text = snap.TimestampUtc.ToLocalTime().ToString("HH:mm:ss");

        _monCards["disk_io"].Value.Text = _loc.T("mon.disk_io_fmt", snap.DiskReadMbPerSec, snap.DiskWriteMbPerSec);
        _monCards["disk_io"].Sub.Text = $"{snap.Drives.Count} drives";

        if (snap.Battery.HasBattery)
        {
            string acText = snap.Battery.IsOnAcPower ? _loc.T("hw.ac_power") : _loc.T("hw.battery_power");
            _monCards["battery"].Value.Text = _loc.T("mon.bat_val_fmt", snap.Battery.ChargePercent, acText);
            _monCards["battery"].Sub.Text = snap.Battery.HealthPercent.HasValue
                ? _loc.T("mon.bat_health_fmt", snap.Battery.HealthPercent.Value, snap.Battery.FullChargedCapacityMwh ?? 0, snap.Battery.DesignCapacityMwh ?? 0)
                : na;
        }
        else
        {
            _monCards["battery"].Value.Text = _loc.T("mon.no_battery");
            _monCards["battery"].Sub.Text = _loc.T("hw.ac_power");
        }

        _lvDrives.BeginUpdate();
        _lvDrives.Items.Clear();
        foreach (var d in snap.Drives)
        {
            string label = string.IsNullOrWhiteSpace(d.Label) ? d.Name : $"{d.Name} ({d.Label})";
            var item = new ListViewItem(label);
            item.SubItems.Add($"{d.FreeGb:F1} GB");
            item.SubItems.Add($"{d.TotalGb:F1} GB");
            item.SubItems.Add($"{d.UsedPercent}%");
            _lvDrives.Items.Add(item);
        }
        _lvDrives.EndUpdate();

        _lvDiskHealth.BeginUpdate();
        _lvDiskHealth.Items.Clear();
        foreach (var h in snap.DiskHealth)
        {
            var item = new ListViewItem(h.Model);
            item.SubItems.Add(h.MediaType.ToString());
            item.SubItems.Add(h.RemainingLifePercent.HasValue ? $"{h.RemainingLifePercent.Value}%" : "—");
            item.SubItems.Add(h.TemperatureC.HasValue ? $"{h.TemperatureC.Value} °C" : "—");
            item.SubItems.Add(h.PowerOnHours.HasValue ? $"{h.PowerOnHours.Value} h" : "—");
            string err = (h.ReadErrors.HasValue || h.WriteErrors.HasValue) ? $"{h.ReadErrors ?? 0}/{h.WriteErrors ?? 0}" : "—";
            item.SubItems.Add(err);
            _lvDiskHealth.Items.Add(item);
        }
        _lvDiskHealth.EndUpdate();
    }

    private static string FormatNetSpeed(double kbPerSec) =>
        kbPerSec >= 1024.0 ? $"{kbPerSec / 1024.0:F2} MB/s" : $"{kbPerSec:F0} KB/s";

    private async Task RunMaintenanceToolAsync(
        bool requireAdmin,
        Func<IProgress<string>, CancellationToken, Task<(bool Succeeded, string Summary)>> action)
    {
        if (_isToolRunning) return;
        if (requireAdmin && !_isAdmin)
        {
            MessageBox.Show(this, _loc.T("tools.admin_required"), _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _isToolRunning = true;
        _toolsCts?.Dispose();
        _toolsCts = new CancellationTokenSource();
        _toolsBusyBar.Visible = true;
        _pbToolsBusy.IsIndeterminate = true;
        SetToolsButtonsEnabled(false);
        AppendToolsLog($"[{DateTime.Now:HH:mm:ss}] {_loc.T("tools.running")}");

        var progress = new Progress<string>(line => AppendToolsLog($"[{DateTime.Now:HH:mm:ss}] {line}"));
        try
        {
            var (ok, summary) = await action(progress, _toolsCts.Token);
            AppendToolsLog($"[{DateTime.Now:HH:mm:ss}] {(ok ? "✓" : "✗")} {summary}");
        }
        catch (OperationCanceledException)
        {
            AppendToolsLog($"[{DateTime.Now:HH:mm:ss}] [Cancelled] Task stopped by user.");
        }
        catch (Exception ex)
        {
            AppendToolsLog($"[{DateTime.Now:HH:mm:ss}] ✗ {ex.Message}");
        }
        finally
        {
            _isToolRunning = false;
            _pbToolsBusy.IsIndeterminate = false;
            _toolsBusyBar.Visible = false;
            _toolsCts?.Dispose();
            _toolsCts = null;
            SetToolsButtonsEnabled(true);
        }
    }

    private void SetToolsButtonsEnabled(bool enabled)
    {
        _btnToolsWuReset.Enabled = enabled;
        _btnDnsCf.Enabled = enabled;
        _btnDnsGoogle.Enabled = enabled;
        _btnDnsQuad9.Enabled = enabled;
        _btnDnsDhcp.Enabled = enabled;
        _btnDnsFlush.Enabled = enabled;
        _btnNetReset.Enabled = enabled;
        _btnRunDism.Enabled = enabled;
        _btnRunSfc.Enabled = enabled;
    }

    private void AppendToolsLog(string line)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => AppendToolsLog(line));
            return;
        }
        _txtToolsLog.AppendText(line + Environment.NewLine);
    }

    private void SaveOverviewSettings()
    {
        if (_suppressUiEvents) return;
        _settings.DesktopMonitorTimeoutMinutes = (int)_numMonitorTimeout.Value;
        _settings.DesktopSleepTimeoutMinutes = (int)_numSleepTimeout.Value;
        _settings.CreateRestorePointBeforeApply = _chkCreateRestorePoint.Checked;
        _settings.DryRunMode = _chkDryRun.Checked;
        _settingsStore.Save(_settings);
    }

    private void AppendLog(string line)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => AppendLog(line));
            return;
        }
        _txtLog.AppendText(line + Environment.NewLine);
        _lblLogSummary.Text = line;
    }

    private string GetModeDisplayName(OptimizationMode mode) => mode switch
    {
        OptimizationMode.Laptop8Gb => _loc.T("mode.laptop8gb.title"),
        OptimizationMode.DesktopPerformance => _loc.T("mode.desktop.title"),
        OptimizationMode.EsportsGaming => _loc.T("mode.esports.title"),
        _ => _loc.T("mode.safe.title")
    };

    private static Label CreateBannerLabel(Color back, Color fore) => new()
    {
        Tag = "banner",
        Dock = DockStyle.Top,
        AutoSize = true,
        BackColor = back,
        ForeColor = fore,
        Padding = new Padding(12, 6, 12, 6),
        Margin = new Padding(0, 0, 0, 4)
    };

    private static Button MakeToolbarButton(Color back) => new IosButton
    {
        CornerRadius = 9,
        PillBackColor = back,
        PillForeColor = Color.White,
        Padding = new Padding(12, 5, 12, 5),
        Margin = new Padding(0, 0, 8, 4)
    };

    private static void SetButtonPillColor(Button btn, Color color)
    {
        if (btn is IosButton ios)
        {
            ios.PillBackColor = color;
            ios.Invalidate();
        }
        else
        {
            btn.BackColor = color;
        }
    }

    private static bool IsRunningStandaloneBinary()
    {
        try
        {
            string? exe = Application.ExecutablePath;
            if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
            {
                return new FileInfo(exe).Length > 20L * 1024 * 1024;
            }
        }
        catch
        {
            // Fall back to standalone asset if file size cannot be read.
        }
        return true;
    }

    private async Task CheckForUpdatesQuietAsync()
    {
        try
        {
            var result = await _appUpdateService.CheckForUpdateAsync(GetVersionTag(), IsRunningStandaloneBinary());
            if (IsDisposed || !result.Succeeded || !result.UpdateAvailable) return;

            _latestAvailableUpdate = result;
            SetButtonPillColor(_btnCheckUpdate, IosPalette.Green(_settings.DarkMode));
            _btnCheckUpdate.Text = _loc.T("update.new_badge_btn", result.LatestVersion);
        }
        catch
        {
            // Silent startup check should never interrupt the user when offline.
        }
    }

    public async Task CheckForUpdatesInteractiveAsync()
    {
        if (_isUpdating || IsDisposed) return;

        _isUpdating = true;
        _btnCheckUpdate.Enabled = false;
        _btnCheckUpdate.Text = _loc.T("update.checking");

        try
        {
            var result = await _appUpdateService.CheckForUpdateAsync(GetVersionTag(), IsRunningStandaloneBinary());
            if (IsDisposed) return;

            if (!result.Succeeded)
            {
                MessageBox.Show(this, _loc.T("update.check_failed", result.ErrorMessage), _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!result.UpdateAvailable || result.TargetAsset is null)
            {
                _latestAvailableUpdate = null;
                SetButtonPillColor(_btnCheckUpdate, IosPalette.Blue(_settings.DarkMode));
                MessageBox.Show(this, _loc.T("update.up_to_date", GetVersionTag()), _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _latestAvailableUpdate = result;
            SetButtonPillColor(_btnCheckUpdate, IosPalette.Green(_settings.DarkMode));

            double sizeMb = result.TargetAsset.SizeBytes / (1024.0 * 1024.0);
            var confirm = MessageBox.Show(
                this,
                _loc.T("update.available_prompt", result.LatestVersion, GetVersionTag(), result.TargetAsset.Name, sizeMb),
                _loc.T("app.title"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information);

            if (confirm != DialogResult.Yes) return;

            string? targetExe = Application.ExecutablePath;
            if (string.IsNullOrWhiteSpace(targetExe))
            {
                MessageBox.Show(this, _loc.T("update.apply_failed", "ProcessPath unavailable"), _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            int lastLoggedPct = -10;
            var progress = new Progress<UpdateDownloadProgress>(p =>
            {
                if (IsDisposed) return;
                _btnCheckUpdate.Text = _loc.T("update.downloading_btn", p.Percent);
                if (p.Percent >= lastLoggedPct + 20 || p.Percent == 100)
                {
                    lastLoggedPct = p.Percent;
                    AppendLog($"[{DateTime.Now:HH:mm:ss}] [Update] {p.Stage}: {p.Percent}% ({p.DownloadedMb:F1}/{p.TotalMb:F1} MB)");
                }
            });

            var (ok, message) = await _appUpdateService.DownloadVerifyAndStageUpdateAsync(result, targetExe, progress);
            if (IsDisposed) return;

            if (!ok)
            {
                AppendLog($"[{DateTime.Now:HH:mm:ss}] [Update] ✗ {message}");
                MessageBox.Show(this, _loc.T("update.apply_failed", message), _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            AppendLog($"[{DateTime.Now:HH:mm:ss}] [Update] ✓ {_loc.T("update.restarting")}");
            _trayContext.ExitCompletely();
        }
        finally
        {
            _isUpdating = false;
            if (!IsDisposed)
            {
                _btnCheckUpdate.Enabled = true;
                _btnCheckUpdate.Text = _latestAvailableUpdate is { UpdateAvailable: true }
                    ? _loc.T("update.new_badge_btn", _latestAvailableUpdate.LatestVersion)
                    : _loc.T("update.check_btn");
            }
        }
    }

    private void ExportProfileInteractive()
    {
        try
        {
            using var sfd = new SaveFileDialog
            {
                Filter = "WinOptSuite Profile (*.json)|*.json",
                FileName = $"WinOptSuite_Profile_{_selectedMode}_{DateTime.Now:yyyyMMdd}.json"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            var profile = new OptimizationProfile
            {
                ProfileName = Path.GetFileNameWithoutExtension(sfd.FileName),
                Version = GetVersionTag().TrimStart('v'),
                ExportedAtUtc = DateTime.UtcNow,
                Mode = _selectedMode,
                SelectedTweakIds = _tweakCheckedState.Where(kv => kv.Value).Select(kv => kv.Key).ToList(),
                DesktopMonitorTimeoutMinutes = _settings.DesktopMonitorTimeoutMinutes,
                DesktopSleepTimeoutMinutes = _settings.DesktopSleepTimeoutMinutes,
                Tray = _settings.Tray
            };

            File.WriteAllText(sfd.FileName, ProfileSerializer.Serialize(profile));
            _clinicPanel.AppendLog(_loc.T("clinic.profile_exported", sfd.FileName));
            MessageBox.Show(this, _loc.T("clinic.profile_exported", sfd.FileName), _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ImportProfileInteractive()
    {
        try
        {
            using var ofd = new OpenFileDialog { Filter = "WinOptSuite Profile (*.json)|*.json" };
            if (ofd.ShowDialog(this) != DialogResult.OK) return;

            var imported = ProfileSerializer.Deserialize(File.ReadAllText(ofd.FileName));
            if (imported is null)
            {
                MessageBox.Show(this, "Invalid profile JSON file.", _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SelectMode(imported.Mode, logChange: false);
            var idSet = new HashSet<string>(imported.SelectedTweakIds, StringComparer.OrdinalIgnoreCase);
            foreach (var key in _tweakCheckedState.Keys.ToList())
            {
                _tweakCheckedState[key] = idSet.Contains(key);
            }
            RebuildTweakListView();

            _settings.DesktopMonitorTimeoutMinutes = imported.DesktopMonitorTimeoutMinutes;
            _settings.DesktopSleepTimeoutMinutes = imported.DesktopSleepTimeoutMinutes;
            if (imported.Tray is not null)
            {
                _settings.Tray = imported.Tray;
            }
            _settingsStore.Save(_settings);
            LoadSettingsIntoControls();

            string msg = _loc.T("clinic.profile_imported", imported.ProfileName, GetModeDisplayName(imported.Mode), imported.SelectedTweakIds.Count);
            _clinicPanel.AppendLog(msg);
            MessageBox.Show(this, msg, _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private sealed record LangOption(string Code, string Label)
    {
        public override string ToString() => Label;
    }

    private sealed record TrayDisplayOption(TrayDisplayMode Mode, string Label)
    {
        public override string ToString() => Label;
    }

    private sealed record TweakCategoryOption(TweakCategory? Category, string Label)
    {
        public override string ToString() => Label;
    }
}
