using System.Diagnostics;
using System.Drawing;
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
    private readonly IBackupStore _backupStore;
    private readonly ISettingsStore _settingsStore;
    private readonly IStartupManager _startupManager;
    private readonly IAppxManager _appxManager;
    private readonly IAutostartTaskService _autostartTask;
    private readonly ILocalizationService _loc;
    private readonly AppSettings _settings;
    private readonly bool _isAdmin;

    private HardwareProfile? _profile;
    private OptimizationMode _selectedMode = OptimizationMode.Safe;
    private OptimizationMode _recommendedMode = OptimizationMode.Safe;
    private readonly Dictionary<string, bool> _tweakCheckedState = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<EvaluatedTweak> _evaluatedTweaks = Array.Empty<EvaluatedTweak>();
    private IReadOnlyList<StartupItem> _startupItems = Array.Empty<StartupItem>();
    private IReadOnlyList<InstalledAppxItem> _appxItems = Array.Empty<InstalledAppxItem>();
    private List<TweakChangeRecord> _historyRecords = new();

    private bool _suppressUiEvents;
    private bool _isBusy;

    // Header
    private Label _lblTitle = null!;
    private Label _lblSubtitle = null!;
    private Label _lblAdminBadge = null!;
    private Button _btnRelaunchAdmin = null!;
    private Button _btnRefreshHw = null!;
    private Label _lblLang = null!;
    private ComboBox _cmbLang = null!;
    private Label _lblRecommendBanner = null!;
    private Label _lblCpuAdvisory = null!;
    private Label _lblAdminWarnBanner = null!;

    // Tabs
    private TabControl _tabs = null!;
    private TabPage _tabOverview = null!;
    private TabPage _tabTweaks = null!;
    private TabPage _tabStartup = null!;
    private TabPage _tabAppx = null!;
    private TabPage _tabTray = null!;
    private TabPage _tabHistory = null!;

    // Overview hardware cards
    private readonly Dictionary<string, (Label Title, Label Value, Label Sub)> _hwCards = new();

    // Overview mode cards
    private readonly Dictionary<OptimizationMode, (Panel Card, Label Badge, Label Title, Label Desc, Button Btn)> _modeCards = new();
    private GroupBox _grpDesktopTimers = null!;
    private Label _lblMonitorTimeout = null!;
    private Label _lblSleepTimeout = null!;
    private NumericUpDown _numMonitorTimeout = null!;
    private NumericUpDown _numSleepTimeout = null!;
    private CheckBox _chkCreateRestorePoint = null!;
    private CheckBox _chkDryRun = null!;
    private Button _btnApply = null!;
    private Button _btnPreview = null!;
    private GroupBox _grpLog = null!;
    private TextBox _txtLog = null!;

    // Tweaks tab
    private ListView _lvTweaks = null!;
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
    private ProgressBar _pbCpu = null!;
    private Label _lblRamLive = null!;
    private ProgressBar _pbRam = null!;
    private Button _btnCleanNow = null!;
    private Label _lblLastClean = null!;
    private Label _lblHighRamAdvisory = null!;
    private Label _lblTrayDisplayMode = null!;
    private ComboBox _cmbTrayDisplayMode = null!;
    private CheckBox _chkEnableScheduled = null!;
    private Label _lblIntervalMin = null!;
    private NumericUpDown _numIntervalMin = null!;
    private CheckBox _chkEnableThreshold = null!;
    private Label _lblThresholdPct = null!;
    private NumericUpDown _numThresholdPct = null!;
    private Label _lblCooldownMin = null!;
    private NumericUpDown _numCooldownMin = null!;
    private CheckBox _chkCleanStandby = null!;
    private CheckBox _chkAutostartHidden = null!;
    private CheckBox _chkMinimizeOnClose = null!;
    private CheckBox _chkLaptopAutoPower = null!;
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
        IBackupStore backupStore,
        ISettingsStore settingsStore,
        IStartupManager startupManager,
        IAppxManager appxManager,
        IAutostartTaskService autostartTask,
        ILocalizationService localization,
        AppSettings settings,
        bool initialDryRun)
    {
        _trayContext = trayContext;
        _hardwareDetector = hardwareDetector;
        _engine = engine;
        _backupStore = backupStore;
        _settingsStore = settingsStore;
        _startupManager = startupManager;
        _appxManager = appxManager;
        _autostartTask = autostartTask;
        _loc = localization;
        _settings = settings;
        _isAdmin = ElevationHelper.IsAdministrator();

        if (initialDryRun)
        {
            _settings.DryRunMode = true;
        }

        BuildLayout();
        ApplyFontForLocale(_loc.CurrentLanguage);
        ApplyLocalization();
        LoadSettingsIntoControls();
        UpdateLiveMetrics(_hardwareDetector.GetCurrentCpuUsagePercent(), _hardwareDetector.GetCurrentRamInfo());
        LoadHistoryList();

        _loc.LanguageChanged += (_, _) =>
        {
            if (IsDisposed) return;
            ApplyFontForLocale(_loc.CurrentLanguage);
            ApplyLocalization();
            RefreshHardwareDisplay();
            RebuildTweakListView();
            RebuildStartupListView();
            RebuildAppxListView();
            LoadHistoryList();
        };

        FormClosing += OnMainFormClosing;
        Shown += async (_, _) =>
        {
            await RefreshHardwareAsync(applyRecommendedMode: true);
            await RefreshStartupAsync();
            await SyncAutostartCheckboxAsync();
        };
    }

    public void UpdateLiveMetrics(int cpuPercent, RamInfo ram)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            if (IsDisposed) return;
            int clampedCpu = Math.Clamp(cpuPercent, 0, 100);
            _pbCpu.Value = clampedCpu;
            _lblCpuLive.Text = _loc.T("tray.cpu_live", clampedCpu);

            _pbRam.Value = Math.Clamp(ram.UsedPercent, 0, 100);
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

    private void OnMainFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_trayContext.IsExiting && _settings.Tray.MinimizeToTrayOnClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private void BuildLayout()
    {
        Text = "WinOptSuite";
        Size = new Size(1060, 760);
        MinimumSize = new Size(920, 660);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(245, 247, 250);
        AutoScaleMode = AutoScaleMode.Dpi;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 3,
            ColumnCount = 1,
            Padding = new Padding(12, 10, 12, 10)
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        // Header bar
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            BackColor = Color.FromArgb(24, 49, 83),
            Padding = new Padding(16, 12, 16, 12),
            Margin = new Padding(0, 0, 0, 8)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));

        var titleStack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0) };
        _lblTitle = new Label { AutoSize = true, ForeColor = Color.White, Font = new Font("Microsoft JhengHei UI", 16f, FontStyle.Bold), Margin = new Padding(0) };
        _lblSubtitle = new Label { AutoSize = true, ForeColor = Color.FromArgb(204, 219, 238), Font = new Font("Microsoft JhengHei UI", 9f), Margin = new Padding(0, 2, 0, 0) };
        titleStack.Controls.Add(_lblTitle);
        titleStack.Controls.Add(_lblSubtitle);
        header.Controls.Add(titleStack, 0, 0);

        var rightControls = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = true,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };

        _cmbLang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Margin = new Padding(4, 6, 4, 4) };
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

        _lblLang = new Label { AutoSize = true, ForeColor = Color.White, TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(6, 10, 2, 4) };
        _btnRefreshHw = new Button { AutoSize = true, BackColor = Color.FromArgb(46, 86, 138), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Padding = new Padding(8, 3, 8, 3), Margin = new Padding(4, 5, 4, 4) };
        _btnRefreshHw.FlatAppearance.BorderSize = 0;
        _btnRefreshHw.Click += async (_, _) => await RefreshHardwareAsync(applyRecommendedMode: false);

        _btnRelaunchAdmin = new Button { AutoSize = true, BackColor = Color.FromArgb(216, 134, 0), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Padding = new Padding(8, 3, 8, 3), Margin = new Padding(4, 5, 4, 4), Visible = !_isAdmin };
        _btnRelaunchAdmin.FlatAppearance.BorderSize = 0;
        _btnRelaunchAdmin.Click += (_, _) =>
        {
            if (ElevationHelper.RestartAsAdministrator(_settings.DryRunMode ? "--dry-run" : ""))
            {
                _trayContext.ExitCompletely();
            }
        };

        _lblAdminBadge = new Label
        {
            AutoSize = true,
            ForeColor = Color.White,
            BackColor = _isAdmin ? Color.FromArgb(16, 137, 62) : Color.FromArgb(100, 116, 139),
            Padding = new Padding(8, 5, 8, 5),
            Margin = new Padding(4, 6, 4, 4)
        };

        rightControls.Controls.Add(_cmbLang);
        rightControls.Controls.Add(_lblLang);
        rightControls.Controls.Add(_btnRefreshHw);
        rightControls.Controls.Add(_btnRelaunchAdmin);
        rightControls.Controls.Add(_lblAdminBadge);
        header.Controls.Add(rightControls, 1, 0);
        root.Controls.Add(header, 0, 0);

        // Banners
        var bannerStack = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 3, Margin = new Padding(0, 0, 0, 6) };
        _lblRecommendBanner = CreateBannerLabel(Color.FromArgb(224, 242, 254), Color.FromArgb(3, 105, 161));
        _lblCpuAdvisory = CreateBannerLabel(Color.FromArgb(236, 253, 245), Color.FromArgb(6, 95, 70));
        _lblAdminWarnBanner = CreateBannerLabel(Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14));
        _lblAdminWarnBanner.Visible = !_isAdmin;
        bannerStack.Controls.Add(_lblRecommendBanner, 0, 0);
        bannerStack.Controls.Add(_lblCpuAdvisory, 0, 1);
        bannerStack.Controls.Add(_lblAdminWarnBanner, 0, 2);
        root.Controls.Add(bannerStack, 0, 1);

        // Tabs
        _tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(12, 6) };
        _tabOverview = new TabPage { BackColor = Color.FromArgb(245, 247, 250), Padding = new Padding(8) };
        _tabTweaks = new TabPage { BackColor = Color.FromArgb(245, 247, 250), Padding = new Padding(8) };
        _tabStartup = new TabPage { BackColor = Color.FromArgb(245, 247, 250), Padding = new Padding(8) };
        _tabAppx = new TabPage { BackColor = Color.FromArgb(245, 247, 250), Padding = new Padding(8) };
        _tabTray = new TabPage { BackColor = Color.FromArgb(245, 247, 250), Padding = new Padding(8) };
        _tabHistory = new TabPage { BackColor = Color.FromArgb(245, 247, 250), Padding = new Padding(8) };

        BuildOverviewTab();
        BuildTweaksTab();
        BuildStartupTab();
        BuildAppxTab();
        BuildTrayTab();
        BuildHistoryTab();

        _tabs.TabPages.AddRange(new[] { _tabOverview, _tabTweaks, _tabStartup, _tabAppx, _tabTray, _tabHistory });
        root.Controls.Add(_tabs, 0, 2);
    }

    private void BuildOverviewTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 146));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 148));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Hardware cards (3x2 grid)
        var hwGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Margin = new Padding(0, 0, 0, 6) };
        for (int c = 0; c < 3; c++) hwGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        for (int r = 0; r < 2; r++) hwGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

        string[] cardKeys = { "os", "cpu", "ram", "disk", "power", "gpu" };
        for (int i = 0; i < cardKeys.Length; i++)
        {
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(10, 6, 10, 6), Margin = new Padding(4) };
            var lblT = new Label { Dock = DockStyle.Top, Height = 18, ForeColor = Color.FromArgb(100, 116, 139), Font = new Font(Font.FontFamily, 8.5f, FontStyle.Bold) };
            var lblV = new Label { Dock = DockStyle.Top, Height = 22, ForeColor = Color.FromArgb(15, 23, 42), Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold), AutoEllipsis = true };
            var lblS = new Label { Dock = DockStyle.Fill, ForeColor = Color.FromArgb(71, 85, 105), Font = new Font(Font.FontFamily, 8.2f), AutoEllipsis = true };
            card.Controls.Add(lblS);
            card.Controls.Add(lblV);
            card.Controls.Add(lblT);
            _hwCards[cardKeys[i]] = (lblT, lblV, lblS);
            hwGrid.Controls.Add(card, i % 3, i / 3);
        }
        layout.Controls.Add(hwGrid, 0, 0);

        // 3 Mode cards
        var modeGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 0, 0, 6) };
        for (int c = 0; c < 3; c++) modeGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));

        OptimizationMode[] modes = { OptimizationMode.Laptop8Gb, OptimizationMode.DesktopPerformance, OptimizationMode.Safe };
        for (int i = 0; i < modes.Length; i++)
        {
            var mode = modes[i];
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(10, 8, 10, 8), Margin = new Padding(4) };
            var badge = new Label { Dock = DockStyle.Top, Height = 18, ForeColor = Color.FromArgb(2, 132, 199), Font = new Font(Font.FontFamily, 8.2f, FontStyle.Bold), Visible = false };
            var title = new Label { Dock = DockStyle.Top, Height = 24, ForeColor = Color.FromArgb(15, 23, 42), Font = new Font(Font.FontFamily, 10.5f, FontStyle.Bold) };
            var desc = new Label { Dock = DockStyle.Fill, ForeColor = Color.FromArgb(71, 85, 105), Font = new Font(Font.FontFamily, 8.4f) };
            var btn = new Button { Dock = DockStyle.Bottom, Height = 28, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(226, 232, 240), ForeColor = Color.FromArgb(15, 23, 42) };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += (_, _) => SelectMode(mode, logChange: true);

            card.Controls.Add(desc);
            card.Controls.Add(title);
            card.Controls.Add(badge);
            card.Controls.Add(btn);
            _modeCards[mode] = (card, badge, title, desc, btn);
            modeGrid.Controls.Add(card, i, 0);
        }
        layout.Controls.Add(modeGrid, 0, 1);

        // Action / options strip
        var optRow = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Margin = new Padding(4, 2, 4, 6) };
        optRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        optRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));

        var leftOpts = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        _grpDesktopTimers = new GroupBox { AutoSize = true, Padding = new Padding(8, 4, 8, 6), Margin = new Padding(0, 0, 0, 4) };
        var timerFlow = new FlowLayoutPanel { AutoSize = true, WrapContents = true };
        _lblMonitorTimeout = new Label { AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
        _numMonitorTimeout = new NumericUpDown { Minimum = 0, Maximum = 1440, Width = 68, Value = 15 };
        _lblSleepTimeout = new Label { AutoSize = true, Margin = new Padding(12, 6, 4, 0) };
        _numSleepTimeout = new NumericUpDown { Minimum = 0, Maximum = 1440, Width = 68, Value = 0 };
        _numMonitorTimeout.ValueChanged += (_, _) => SaveOverviewSettings();
        _numSleepTimeout.ValueChanged += (_, _) => SaveOverviewSettings();
        timerFlow.Controls.AddRange(new Control[] { _lblMonitorTimeout, _numMonitorTimeout, _lblSleepTimeout, _numSleepTimeout });
        _grpDesktopTimers.Controls.Add(timerFlow);

        _chkCreateRestorePoint = new CheckBox { AutoSize = true, Margin = new Padding(2, 4, 2, 2) };
        _chkDryRun = new CheckBox { AutoSize = true, Margin = new Padding(2, 2, 2, 2) };
        _chkCreateRestorePoint.CheckedChanged += (_, _) => SaveOverviewSettings();
        _chkDryRun.CheckedChanged += (_, _) => SaveOverviewSettings();
        leftOpts.Controls.AddRange(new Control[] { _grpDesktopTimers, _chkCreateRestorePoint, _chkDryRun });
        optRow.Controls.Add(leftOpts, 0, 0);

        var rightBtns = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 18, 0, 0) };
        _btnApply = new Button { Height = 38, AutoSize = true, Padding = new Padding(16, 4, 16, 4), BackColor = Color.FromArgb(14, 116, 144), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold) };
        _btnApply.FlatAppearance.BorderSize = 0;
        _btnApply.Click += async (_, _) => await RunApplyAsync(forceDryRun: false);

        _btnPreview = new Button { Height = 38, AutoSize = true, Padding = new Padding(12, 4, 12, 4), BackColor = Color.FromArgb(71, 85, 105), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        _btnPreview.FlatAppearance.BorderSize = 0;
        _btnPreview.Click += async (_, _) => await RunApplyAsync(forceDryRun: true);

        rightBtns.Controls.Add(_btnApply);
        rightBtns.Controls.Add(_btnPreview);
        optRow.Controls.Add(rightBtns, 1, 0);
        layout.Controls.Add(optRow, 0, 2);

        // Execution log
        _grpLog = new GroupBox { Dock = DockStyle.Fill, Padding = new Padding(6) };
        _txtLog = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Consolas", 9f)
        };
        _grpLog.Controls.Add(_txtLog);
        layout.Controls.Add(_grpLog, 0, 3);

        _tabOverview.Controls.Add(layout);
    }

    private void BuildTweaksTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
        _btnTweaksReset = MakeToolbarButton(Color.FromArgb(14, 116, 144));
        _btnTweaksSelectSafe = MakeToolbarButton(Color.FromArgb(22, 163, 74));
        _btnTweaksUnselectAll = MakeToolbarButton(Color.FromArgb(100, 116, 139));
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
        bar.Controls.AddRange(new Control[] { _btnTweaksReset, _btnTweaksSelectSafe, _btnTweaksUnselectAll });
        layout.Controls.Add(bar, 0, 0);

        _lvTweaks = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            CheckBoxes = true,
            FullRowSelect = true,
            GridLines = true
        };
        _lvTweaks.Columns.Add("", 265);
        _lvTweaks.Columns.Add("", 110);
        _lvTweaks.Columns.Add("", 72);
        _lvTweaks.Columns.Add("", 82);
        _lvTweaks.Columns.Add("", 430);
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

        layout.Controls.Add(_lvTweaks, 0, 1);
        _tabTweaks.Controls.Add(layout);
    }

    private void BuildStartupTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblStartupInfo = new Label { AutoSize = true, ForeColor = Color.FromArgb(51, 65, 85), Margin = new Padding(2, 2, 2, 6) };
        layout.Controls.Add(_lblStartupInfo, 0, 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
        _btnStartupEnable = MakeToolbarButton(Color.FromArgb(22, 163, 74));
        _btnStartupDisable = MakeToolbarButton(Color.FromArgb(217, 119, 6));
        _btnStartupRefresh = MakeToolbarButton(Color.FromArgb(71, 85, 105));
        _btnStartupEnable.Click += async (_, _) => await ToggleSelectedStartupAsync(true);
        _btnStartupDisable.Click += async (_, _) => await ToggleSelectedStartupAsync(false);
        _btnStartupRefresh.Click += async (_, _) => await RefreshStartupAsync();
        bar.Controls.AddRange(new Control[] { _btnStartupEnable, _btnStartupDisable, _btnStartupRefresh });
        layout.Controls.Add(bar, 0, 1);

        _lvStartup = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, MultiSelect = false };
        _lvStartup.Columns.Add("", 200);
        _lvStartup.Columns.Add("", 90);
        _lvStartup.Columns.Add("", 150);
        _lvStartup.Columns.Add("", 510);
        layout.Controls.Add(_lvStartup, 0, 2);

        _tabStartup.Controls.Add(layout);
    }

    private void BuildAppxTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblAppxInfo = new Label { AutoSize = true, ForeColor = Color.FromArgb(51, 65, 85), Margin = new Padding(2, 2, 2, 6) };
        layout.Controls.Add(_lblAppxInfo, 0, 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
        _btnAppxScan = MakeToolbarButton(Color.FromArgb(14, 116, 144));
        _btnAppxSelectRec = MakeToolbarButton(Color.FromArgb(71, 85, 105));
        _btnAppxRemove = MakeToolbarButton(Color.FromArgb(209, 52, 56));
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

        _lvAppx = new ListView { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, GridLines = true };
        _lvAppx.Columns.Add("", 260);
        _lvAppx.Columns.Add("", 100);
        _lvAppx.Columns.Add("", 130);
        _lvAppx.Columns.Add("", 460);
        layout.Controls.Add(_lvAppx, 0, 2);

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
            Padding = new Padding(12)
        };

        var ramBox = new Panel { Width = 860, Height = 186, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(16) };
        _lblCpuLive = new Label { Dock = DockStyle.Top, Height = 24, Font = new Font(Font.FontFamily, 10.5f, FontStyle.Bold), ForeColor = Color.FromArgb(2, 132, 199) };
        _pbCpu = new ProgressBar { Dock = DockStyle.Top, Height = 18, Minimum = 0, Maximum = 100, Style = ProgressBarStyle.Continuous };
        var spacer = new Panel { Dock = DockStyle.Top, Height = 8 };
        _lblRamLive = new Label { Dock = DockStyle.Top, Height = 24, Font = new Font(Font.FontFamily, 10.5f, FontStyle.Bold), ForeColor = Color.FromArgb(15, 23, 42) };
        _pbRam = new ProgressBar { Dock = DockStyle.Top, Height = 18, Minimum = 0, Maximum = 100, Style = ProgressBarStyle.Continuous };
        var cleanRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(0, 6, 0, 0) };
        _btnCleanNow = MakeToolbarButton(Color.FromArgb(14, 116, 144));
        _btnCleanNow.Height = 32;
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
        _lblLastClean = new Label { AutoSize = true, ForeColor = Color.FromArgb(71, 85, 105), Margin = new Padding(14, 8, 0, 0) };
        cleanRow.Controls.AddRange(new Control[] { _btnCleanNow, _lblLastClean });
        ramBox.Controls.Add(cleanRow);
        ramBox.Controls.Add(_pbRam);
        ramBox.Controls.Add(_lblRamLive);
        ramBox.Controls.Add(spacer);
        ramBox.Controls.Add(_pbCpu);
        ramBox.Controls.Add(_lblCpuLive);
        panel.Controls.Add(ramBox);

        _lblHighRamAdvisory = CreateBannerLabel(Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14));
        _lblHighRamAdvisory.Width = 860;
        _lblHighRamAdvisory.MaximumSize = new Size(860, 0);
        _lblHighRamAdvisory.Margin = new Padding(0, 8, 0, 4);
        _lblHighRamAdvisory.Visible = false;
        panel.Controls.Add(_lblHighRamAdvisory);

        var settingsBox = new Panel { Width = 860, AutoSize = true, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(16), Margin = new Padding(0, 6, 0, 8) };
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };

        var displayModeRow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 2, 0, 8) };
        _lblTrayDisplayMode = new Label { AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
        _cmbTrayDisplayMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 360 };
        displayModeRow.Controls.AddRange(new Control[] { _lblTrayDisplayMode, _cmbTrayDisplayMode });

        var schedRow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 2, 0, 6) };
        _chkEnableScheduled = new CheckBox { AutoSize = true, Margin = new Padding(0, 4, 14, 0) };
        _lblIntervalMin = new Label { AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
        _numIntervalMin = new NumericUpDown { Minimum = 5, Maximum = 1440, Width = 68, Value = 30 };
        schedRow.Controls.AddRange(new Control[] { _chkEnableScheduled, _lblIntervalMin, _numIntervalMin });

        var threshRow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 2, 0, 6) };
        _chkEnableThreshold = new CheckBox { AutoSize = true, Margin = new Padding(0, 4, 14, 0) };
        _lblThresholdPct = new Label { AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
        _numThresholdPct = new NumericUpDown { Minimum = 50, Maximum = 98, Width = 64, Value = 80 };
        _lblCooldownMin = new Label { AutoSize = true, Margin = new Padding(14, 6, 4, 0) };
        _numCooldownMin = new NumericUpDown { Minimum = 1, Maximum = 120, Width = 64, Value = 5 };
        threshRow.Controls.AddRange(new Control[] { _chkEnableThreshold, _lblThresholdPct, _numThresholdPct, _lblCooldownMin, _numCooldownMin });

        _chkCleanStandby = new CheckBox { AutoSize = true, Margin = new Padding(0, 6, 0, 4) };
        _chkAutostartHidden = new CheckBox { AutoSize = true, Margin = new Padding(0, 6, 0, 4) };
        _chkMinimizeOnClose = new CheckBox { AutoSize = true, Margin = new Padding(0, 6, 0, 4) };
        _chkLaptopAutoPower = new CheckBox { AutoSize = true, Margin = new Padding(0, 6, 0, 8) };

        _btnSaveTray = MakeToolbarButton(Color.FromArgb(16, 137, 62));
        _btnSaveTray.Height = 34;
        _btnSaveTray.Click += async (_, _) => await SaveTraySettingsAsync();

        stack.Controls.AddRange(new Control[] { displayModeRow, schedRow, threshRow, _chkCleanStandby, _chkAutostartHidden, _chkMinimizeOnClose, _chkLaptopAutoPower, _btnSaveTray });
        settingsBox.Controls.Add(stack);
        panel.Controls.Add(settingsBox);

        _tabTray.Controls.Add(panel);
    }

    private void BuildHistoryTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblHistoryInfo = new Label { AutoSize = true, ForeColor = Color.FromArgb(51, 65, 85), Margin = new Padding(2, 2, 2, 6) };
        layout.Controls.Add(_lblHistoryInfo, 0, 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
        _btnRevertSelected = MakeToolbarButton(Color.FromArgb(217, 119, 6));
        _btnRevertBatch = MakeToolbarButton(Color.FromArgb(209, 52, 56));
        _btnOpenRstrui = MakeToolbarButton(Color.FromArgb(14, 116, 144));
        _btnHistoryRefresh = MakeToolbarButton(Color.FromArgb(71, 85, 105));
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

        _lvHistory = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, MultiSelect = false };
        _lvHistory.Columns.Add("", 130);
        _lvHistory.Columns.Add("", 95);
        _lvHistory.Columns.Add("", 105);
        _lvHistory.Columns.Add("", 210);
        _lvHistory.Columns.Add("", 310);
        _lvHistory.Columns.Add("", 95);
        layout.Controls.Add(_lvHistory, 0, 2);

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
        Text = _loc.T("app.title");
        _lblTitle.Text = _loc.T("app.title");
        _lblSubtitle.Text = _loc.T("app.subtitle");
        _lblAdminBadge.Text = _isAdmin ? _loc.T("app.admin_yes") : _loc.T("app.admin_no");
        _btnRelaunchAdmin.Text = _loc.T("app.relaunch_admin");
        _btnRefreshHw.Text = _loc.T("app.refresh_hw");
        _lblLang.Text = _loc.T("app.language");
        _lblAdminWarnBanner.Text = _loc.T("overview.need_admin_warn");

        _tabOverview.Text = _loc.T("tab.overview");
        _tabTweaks.Text = _loc.T("tab.tweaks");
        _tabStartup.Text = _loc.T("tab.startup");
        _tabAppx.Text = _loc.T("tab.appx");
        _tabTray.Text = _loc.T("tab.tray");
        _tabHistory.Text = _loc.T("tab.history");

        _hwCards["os"].Title.Text = _loc.T("hw.os");
        _hwCards["cpu"].Title.Text = _loc.T("hw.cpu");
        _hwCards["ram"].Title.Text = _loc.T("hw.ram");
        _hwCards["disk"].Title.Text = _loc.T("hw.disk");
        _hwCards["power"].Title.Text = _loc.T("hw.power");
        _hwCards["gpu"].Title.Text = _loc.T("hw.gpu");

        _modeCards[OptimizationMode.Laptop8Gb].Title.Text = _loc.T("mode.laptop8gb.title");
        _modeCards[OptimizationMode.Laptop8Gb].Desc.Text = _loc.T("mode.laptop8gb.desc");
        _modeCards[OptimizationMode.DesktopPerformance].Title.Text = _loc.T("mode.desktop.title");
        _modeCards[OptimizationMode.DesktopPerformance].Desc.Text = _loc.T("mode.desktop.desc");
        _modeCards[OptimizationMode.Safe].Title.Text = _loc.T("mode.safe.title");
        _modeCards[OptimizationMode.Safe].Desc.Text = _loc.T("mode.safe.desc");
        UpdateModeCardVisuals();

        _grpDesktopTimers.Text = _loc.T("overview.desktop_timers");
        _lblMonitorTimeout.Text = _loc.T("overview.monitor_timeout");
        _lblSleepTimeout.Text = _loc.T("overview.sleep_timeout");
        _chkCreateRestorePoint.Text = _loc.T("overview.create_restore");
        _chkDryRun.Text = _loc.T("overview.dry_run");
        _btnApply.Text = _loc.T("overview.apply_btn");
        _btnPreview.Text = _loc.T("overview.preview_btn");
        _grpLog.Text = _loc.T("overview.log_title");

        _lvTweaks.Columns[0].Text = _loc.T("tweaks.col_name");
        _lvTweaks.Columns[1].Text = _loc.T("tweaks.col_category");
        _lvTweaks.Columns[2].Text = _loc.T("tweaks.col_risk");
        _lvTweaks.Columns[3].Text = _loc.T("tweaks.col_reversible");
        _lvTweaks.Columns[4].Text = _loc.T("tweaks.col_reason");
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

        _numMonitorTimeout.Value = Math.Clamp(_settings.DesktopMonitorTimeoutMinutes, 0, 1440);
        _numSleepTimeout.Value = Math.Clamp(_settings.DesktopSleepTimeoutMinutes, 0, 1440);
        _chkCreateRestorePoint.Checked = _settings.CreateRestorePointBeforeApply;
        _chkDryRun.Checked = _settings.DryRunMode;

        SelectTrayDisplayModeItem(_settings.Tray.DisplayMode);
        _chkEnableScheduled.Checked = _settings.Tray.EnableScheduledClean;
        _numIntervalMin.Value = Math.Clamp(_settings.Tray.ScheduledIntervalMinutes, 5, 1440);
        _chkEnableThreshold.Checked = _settings.Tray.EnableThresholdAutoClean;
        _numThresholdPct.Value = Math.Clamp(_settings.Tray.ThresholdPercent, 50, 98);
        _numCooldownMin.Value = Math.Clamp(_settings.Tray.CooldownMinutes, 1, 120);
        _chkCleanStandby.Checked = _settings.Tray.CleanStandbyList;
        _chkMinimizeOnClose.Checked = _settings.Tray.MinimizeToTrayOnClose;
        _chkLaptopAutoPower.Checked = _settings.Tray.AutoSwitchLaptopPowerOnAcChange;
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

        var gpu = _profile.Gpus.FirstOrDefault();
        _hwCards["gpu"].Value.Text = gpu?.Name ?? "—";
        _hwCards["gpu"].Sub.Text = gpu is not null && !string.IsNullOrEmpty(gpu.DriverVersion) ? $"Driver {gpu.DriverVersion}" : "";

        string modeName = GetModeDisplayName(_recommendedMode);
        string reasonSummary = $"{(isLaptop ? _loc.T("hw.laptop") : _loc.T("hw.desktop"))} · {_profile.Ram.TotalGb:F0}GB · {diskTypeLabel}";
        _lblRecommendBanner.Text = _loc.T("app.recommend_banner", modeName, reasonSummary);

        string cpuAdvisoryKey = HardwareAdvisor.GetCpuAdvisoryKey(_profile.Cpu.ArchitectureClass) ?? "advisory.cpu_standard";
        _lblCpuAdvisory.Text = _loc.T(cpuAdvisoryKey);
        UpdateModeCardVisuals();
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
        foreach (var (mode, ui) in _modeCards)
        {
            bool isSelected = mode == _selectedMode;
            bool isRec = mode == _recommendedMode;
            ui.Badge.Visible = isRec;
            ui.Badge.Text = _loc.T("mode.recommended_badge");
            ui.Card.BackColor = isSelected ? Color.FromArgb(240, 249, 255) : Color.White;
            ui.Btn.Text = isSelected ? _loc.T("mode.selected_btn") : _loc.T("mode.select_btn");
            ui.Btn.BackColor = isSelected ? Color.FromArgb(14, 116, 144) : Color.FromArgb(226, 232, 240);
            ui.Btn.ForeColor = isSelected ? Color.White : Color.FromArgb(15, 23, 42);
        }
    }

    private void RebuildTweakListView()
    {
        _suppressUiEvents = true;
        _lvTweaks.BeginUpdate();
        _lvTweaks.Items.Clear();

        foreach (var eval in _evaluatedTweaks)
        {
            string title = _loc.T(eval.Definition.TitleKey);
            if (!eval.IsApplicable) title = _loc.T("tweaks.na_prefix") + title;

            string reason = eval.ReasonKey is not null ? _loc.T(eval.ReasonKey) : _loc.T(eval.Definition.DescriptionKey);
            if (eval.WarningKey is not null) reason = $"{_loc.T(eval.WarningKey)} {reason}";

            var item = new ListViewItem(title)
            {
                Checked = _tweakCheckedState.TryGetValue(eval.Definition.Id, out bool ck) && ck,
                Tag = eval,
                ForeColor = eval.IsApplicable ? Color.FromArgb(15, 23, 42) : Color.FromArgb(148, 163, 184)
            };
            item.SubItems.Add(_loc.T($"cat.{eval.Definition.Category}"));
            item.SubItems.Add(_loc.T($"risk.{eval.Definition.Risk}"));
            item.SubItems.Add(eval.Definition.Reversible ? _loc.T("tweaks.yes") : _loc.T("tweaks.no"));
            item.SubItems.Add(reason);
            _lvTweaks.Items.Add(item);
        }

        _lvTweaks.EndUpdate();
        _suppressUiEvents = false;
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

        var progress = new Progress<ExecutionLogEntry>(entry => AppendLog($"[{entry.TimestampUtc.ToLocalTime():HH:mm:ss}] {entry.Message}"));
        try
        {
            await _engine.ApplyAsync(_selectedMode, selectedDefs, _settings, effectiveDryRun, progress);
            LoadHistoryList();
            if (!effectiveDryRun)
            {
                await RefreshHardwareAsync(applyRecommendedMode: false);
            }
        }
        finally
        {
            _isBusy = false;
            _btnApply.Enabled = true;
            _btnPreview.Enabled = true;
        }
    }

    private async Task RefreshStartupAsync()
    {
        _startupItems = await _startupManager.GetItemsAsync();
        if (IsDisposed) return;
        RebuildStartupListView();
    }

    private void RebuildStartupListView()
    {
        _lvStartup.BeginUpdate();
        _lvStartup.Items.Clear();
        foreach (var s in _startupItems)
        {
            var item = new ListViewItem(s.Name) { Tag = s };
            item.SubItems.Add(s.IsEnabled ? _loc.T("startup.enabled") : _loc.T("startup.disabled"));
            item.SubItems.Add(s.Location.ToString());
            item.SubItems.Add(s.Command);
            item.ForeColor = s.IsEnabled ? Color.FromArgb(15, 23, 42) : Color.FromArgb(148, 163, 184);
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

        _settingsStore.Save(_settings);
        _trayContext.ResetScheduledClock();
        _trayContext.RefreshTrayLabels();

        string? exePath = Environment.ProcessPath;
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
            item.ForeColor = rec.IsReverted ? Color.FromArgb(148, 163, 184) : Color.FromArgb(15, 23, 42);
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
    }

    private string GetModeDisplayName(OptimizationMode mode) => mode switch
    {
        OptimizationMode.Laptop8Gb => _loc.T("mode.laptop8gb.title"),
        OptimizationMode.DesktopPerformance => _loc.T("mode.desktop.title"),
        _ => _loc.T("mode.safe.title")
    };

    private static Label CreateBannerLabel(Color back, Color fore) => new()
    {
        Dock = DockStyle.Top,
        AutoSize = true,
        BackColor = back,
        ForeColor = fore,
        Padding = new Padding(10, 5, 10, 5),
        Margin = new Padding(0, 0, 0, 3)
    };

    private static Button MakeToolbarButton(Color back)
    {
        var btn = new Button
        {
            AutoSize = true,
            BackColor = back,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Padding = new Padding(10, 4, 10, 4),
            Margin = new Padding(0, 0, 6, 0)
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    private sealed record LangOption(string Code, string Label)
    {
        public override string ToString() => Label;
    }

    private sealed record TrayDisplayOption(TrayDisplayMode Mode, string Label)
    {
        public override string ToString() => Label;
    }
}
