using System.Diagnostics;
using System.Drawing;
using System.Runtime.Versioning;
using System.Windows.Forms;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.App.UI;

[SupportedOSPlatform("windows")]
public sealed class ITClinicPanel : UserControl
{
    private readonly IITClinicService _clinic;
    private readonly ILocalizationService _loc;
    private readonly Func<bool> _isAdmin;
    private readonly Func<Task<(HardwareProfile? Hardware, LiveSystemSnapshot Live, int StartupCount, string Version)>> _getReportContextAsync;
    private readonly Action _onExportProfile;
    private readonly Action _onImportProfile;
    private readonly Action? _onJumpToForceHibernate;

    private bool _isBusy;

    private Panel _subHost = null!;
    private readonly Dictionary<string, IosButton> _segButtons = new();
    private readonly Dictionary<string, Panel> _subPages = new();
    private string _activeSubKey = "report";
    private Panel _subReport = null!;
    private Panel _subWinget = null!;
    private Panel _subDriverData = null!;
    private Panel _subSlimming = null!;
    private Panel _subDiagTools = null!;
    private GroupBox _grpLog = null!;
    private TextBox _txtLog = null!;

    // Sub 1: Report & Net
    private GroupBox _grpReport = null!;
    private Button _btnExportReport = null!;
    private Button _btnExportProfile = null!;
    private Button _btnImportProfile = null!;
    private GroupBox _grpNet = null!;
    private TextBox _txtPingHost = null!;
    private Button _btnPing = null!;
    private Button _btnPingBench = null!;
    private Button _btnWifiScan = null!;
    private Button _btnWifiCopy = null!;
    private Button _btnWifiExport = null!;
    private Button _btnWifiImport = null!;
    private ListView _lvWifi = null!;

    // Sub 2: Winget
    private Label _lblWingetInfo = null!;
    private Button _btnWingetInstall = null!;
    private Button _btnWingetUpgrade = null!;
    private ListView _lvWinget = null!;

    // Sub 3: Drivers & User Folders
    private GroupBox _grpDrivers = null!;
    private Button _btnDriverBackup = null!;
    private Button _btnDriverRestore = null!;
    private Button _btnDriverScanOld = null!;
    private Button _btnDriverDelOld = null!;
    private ListView _lvDrivers = null!;

    private GroupBox _grpFolders = null!;
    private Button _btnFolderRefresh = null!;
    private Button _btnFolderBackup = null!;
    private Button _btnFolderRelocate = null!;
    private ListView _lvFolders = null!;

    // Sub 4: Slimming
    private GroupBox _grpSlim = null!;
    private Button _btnSlimScan = null!;
    private Button _btnSlimWinSxS = null!;
    private Button _btnSlimBrowser = null!;
    private Button _btnSlimShader = null!;
    private ListView _lvLargeFolders = null!;

    // Sub 5: Crash Diagnostics, File Locksmith & Hosts
    private GroupBox _grpCrash = null!;
    private Button _btnCrashScan = null!;
    private Button _btnSleepStudy = null!;
    private Button _btnQuickHibernate = null!;
    private ListView _lvCrashes = null!;
    private GroupBox _grpFileLock = null!;
    private TextBox _txtLockFile = null!;
    private Button _btnLockBrowse = null!;
    private Button _btnLockScan = null!;
    private Button _btnLockKill = null!;
    private ListView _lvLockProcs = null!;
    private GroupBox _grpHosts = null!;
    private Button _btnHostsLoad = null!;
    private Button _btnHostsSave = null!;
    private Button _btnHostsRestore = null!;
    private TextBox _txtHosts = null!;

    public ITClinicPanel(
        IITClinicService clinic,
        ILocalizationService loc,
        Func<bool> isAdmin,
        Func<Task<(HardwareProfile? Hardware, LiveSystemSnapshot Live, int StartupCount, string Version)>> getReportContextAsync,
        Action onExportProfile,
        Action onImportProfile,
        Action? onJumpToForceHibernate = null)
    {
        _clinic = clinic;
        _loc = loc;
        _isAdmin = isAdmin;
        _getReportContextAsync = getReportContextAsync;
        _onExportProfile = onExportProfile;
        _onImportProfile = onImportProfile;
        _onJumpToForceHibernate = onJumpToForceHibernate;

        Dock = DockStyle.Fill;
        BuildUi();
        ApplyLocalization();
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 74));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 26));

        // iOS Segmented Control bar
        var segTrack = new FlowLayoutPanel
        {
            Tag = "segment_track",
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            BackColor = IosPalette.SegmentTrack(false),
            Padding = new Padding(4),
            Margin = new Padding(0, 0, 0, 6)
        };

        string[] segKeys = { "report", "winget", "driver_data", "slimming", "diag_tools" };
        foreach (var k in segKeys)
        {
            var sb = new IosButton
            {
                CornerRadius = 8,
                Height = 30,
                Padding = new Padding(10, 4, 10, 4),
                Margin = new Padding(2, 2, 2, 2)
            };
            string captured = k;
            sb.Click += (_, _) => SwitchSubPage(captured);
            _segButtons[k] = sb;
            segTrack.Controls.Add(sb);
        }
        root.Controls.Add(segTrack, 0, 0);

        _subHost = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        _subReport = CreateSubPage("report");
        _subWinget = CreateSubPage("winget");
        _subDriverData = CreateSubPage("driver_data");
        _subSlimming = CreateSubPage("slimming");
        _subDiagTools = CreateSubPage("diag_tools");

        BuildReportNetSubTab();
        BuildWingetSubTab();
        BuildDriverDataSubTab();
        BuildSlimmingSubTab();
        BuildDiagToolsSubTab();

        foreach (var p in _subPages.Values)
        {
            p.Visible = false;
            _subHost.Controls.Add(p);
        }
        SwitchSubPage("report");
        root.Controls.Add(_subHost, 0, 1);

        _grpLog = new GroupBox { Dock = DockStyle.Fill, Padding = new Padding(6) };
        _txtLog = new TextBox
        {
            Tag = "console_log",
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(20, 20, 24),
            ForeColor = Color.FromArgb(235, 235, 240),
            Font = new Font("Consolas", 8.8f)
        };
        _grpLog.Controls.Add(_txtLog);
        root.Controls.Add(_grpLog, 0, 2);

        Controls.Add(root);
    }

    private Panel CreateSubPage(string key)
    {
        var p = new Panel { Dock = DockStyle.Fill, Padding = new Padding(2) };
        _subPages[key] = p;
        return p;
    }

    private void SwitchSubPage(string key)
    {
        _activeSubKey = key;
        foreach (var (k, p) in _subPages) p.Visible = k == key;
        foreach (var (k, btn) in _segButtons)
        {
            bool active = k == key;
            btn.PillBackColor = active ? IosPalette.Blue(false) : Color.FromArgb(142, 142, 147);
            btn.PillForeColor = Color.White;
            btn.Invalidate();
        }
    }

    private void BuildReportNetSubTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _grpReport = new GroupBox { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8) };
        var rBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        _btnExportReport = MakeBtn(Color.FromArgb(14, 116, 144));
        _btnExportProfile = MakeBtn(Color.FromArgb(16, 137, 62));
        _btnImportProfile = MakeBtn(Color.FromArgb(71, 85, 105));
        _btnExportReport.Click += async (_, _) => await GenerateHealthReportAsync();
        _btnExportProfile.Click += (_, _) => _onExportProfile();
        _btnImportProfile.Click += (_, _) => _onImportProfile();
        rBar.Controls.AddRange(new Control[] { _btnExportReport, _btnExportProfile, _btnImportProfile });
        _grpReport.Controls.Add(rBar);
        layout.Controls.Add(_grpReport, 0, 0);

        _grpNet = new GroupBox { Dock = DockStyle.Fill, Padding = new Padding(8) };
        var nLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        nLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        nLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var nBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        _txtPingHost = new TextBox { Width = 120, Text = "1.1.1.1", Margin = new Padding(0, 4, 6, 0) };
        _btnPing = MakeBtn(Color.FromArgb(2, 132, 199));
        _btnPingBench = MakeBtn(Color.FromArgb(14, 116, 144));
        _btnWifiScan = MakeBtn(Color.FromArgb(71, 85, 105));
        _btnWifiCopy = MakeBtn(Color.FromArgb(22, 163, 74));
        _btnWifiExport = MakeBtn(Color.FromArgb(217, 119, 6));
        _btnWifiImport = MakeBtn(Color.FromArgb(124, 58, 237));
        _btnPing.Click += async (_, _) => await RunPingAsync();
        _btnPingBench.Click += async (_, _) => await RunMultiNodePingAsync();
        _btnWifiScan.Click += async (_, _) => await LoadWifiAsync();
        _btnWifiCopy.Click += (_, _) =>
        {
            if (_lvWifi.SelectedItems.Count > 0)
            {
                string pwd = _lvWifi.SelectedItems[0].SubItems[2].Text;
                if (!string.IsNullOrEmpty(pwd))
                {
                    Clipboard.SetText(pwd);
                    AppendLog($"[Wi-Fi] Copied password for {_lvWifi.SelectedItems[0].Text}");
                }
            }
        };
        _btnWifiExport.Click += async (_, _) => await ExportWifiAsync();
        _btnWifiImport.Click += async (_, _) => await ImportWifiAsync();
        nBar.Controls.AddRange(new Control[] { _txtPingHost, _btnPing, _btnPingBench, _btnWifiScan, _btnWifiCopy, _btnWifiExport, _btnWifiImport });
        nLayout.Controls.Add(nBar, 0, 0);

        _lvWifi = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        _lvWifi.Columns.Add("", 240);
        _lvWifi.Columns.Add("", 180);
        _lvWifi.Columns.Add("", 320);
        nLayout.Controls.Add(_lvWifi, 0, 1);

        _grpNet.Controls.Add(nLayout);
        layout.Controls.Add(_grpNet, 0, 1);
        _subReport.Controls.Add(layout);
    }

    private void BuildWingetSubTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblWingetInfo = new Label { AutoSize = true, Margin = new Padding(2, 2, 2, 6) };
        layout.Controls.Add(_lblWingetInfo, 0, 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
        _btnWingetInstall = MakeBtn(Color.FromArgb(14, 116, 144));
        _btnWingetUpgrade = MakeBtn(Color.FromArgb(16, 137, 62));
        _btnWingetInstall.Click += async (_, _) => await InstallSelectedWingetAsync();
        _btnWingetUpgrade.Click += async (_, _) => await RunActionAsync(false, p => _clinic.UpgradeAllWingetAppsAsync(p));
        bar.Controls.AddRange(new Control[] { _btnWingetInstall, _btnWingetUpgrade });
        layout.Controls.Add(bar, 0, 1);

        _lvWinget = new ListView { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, GridLines = true };
        _lvWinget.Columns.Add("", 200);
        _lvWinget.Columns.Add("", 110);
        _lvWinget.Columns.Add("", 240);
        _lvWinget.Columns.Add("", 360);
        foreach (var app in WingetCatalog.CommonApps)
        {
            var lvi = new ListViewItem(app.DisplayName) { Tag = app };
            lvi.SubItems.Add(app.Category);
            lvi.SubItems.Add(app.WingetId);
            lvi.SubItems.Add(app.Description);
            _lvWinget.Items.Add(lvi);
        }
        layout.Controls.Add(_lvWinget, 0, 2);
        _subWinget.Controls.Add(layout);
    }

    private void BuildDriverDataSubTab()
    {
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 46));

        // Top: Driver Backup / Restore / Old DriverStore Cleanup
        _grpDrivers = new GroupBox { Dock = DockStyle.Fill, Padding = new Padding(8) };
        var dLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        dLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        dLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var dBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        _btnDriverBackup = MakeBtn(Color.FromArgb(14, 116, 144));
        _btnDriverRestore = MakeBtn(Color.FromArgb(16, 137, 62));
        _btnDriverScanOld = MakeBtn(Color.FromArgb(71, 85, 105));
        _btnDriverDelOld = MakeBtn(Color.FromArgb(217, 119, 6));
        _btnDriverBackup.Click += async (_, _) => await BackupDriversAsync();
        _btnDriverRestore.Click += async (_, _) => await RestoreDriversAsync();
        _btnDriverScanOld.Click += async (_, _) => await ScanOldDriversAsync();
        _btnDriverDelOld.Click += async (_, _) => await DeleteSelectedOldDriversAsync();
        dBar.Controls.AddRange(new Control[] { _btnDriverBackup, _btnDriverRestore, _btnDriverScanOld, _btnDriverDelOld });
        dLayout.Controls.Add(dBar, 0, 0);

        _lvDrivers = new ListView { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, GridLines = true };
        _lvDrivers.Columns.Add("", 110);
        _lvDrivers.Columns.Add("", 190);
        _lvDrivers.Columns.Add("", 190);
        _lvDrivers.Columns.Add("", 140);
        _lvDrivers.Columns.Add("", 200);
        dLayout.Controls.Add(_lvDrivers, 0, 1);
        _grpDrivers.Controls.Add(dLayout);
        split.Controls.Add(_grpDrivers, 0, 0);

        // Bottom: Desktop / Documents / Pictures Backup & Safe Relocate
        _grpFolders = new GroupBox { Dock = DockStyle.Fill, Padding = new Padding(8) };
        var fLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        fLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var fBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        _btnFolderRefresh = MakeBtn(Color.FromArgb(71, 85, 105));
        _btnFolderBackup = MakeBtn(Color.FromArgb(14, 116, 144));
        _btnFolderRelocate = MakeBtn(Color.FromArgb(217, 119, 6));
        _btnFolderRefresh.Click += async (_, _) => await RefreshUserFoldersAsync();
        _btnFolderBackup.Click += async (_, _) => await BackupUserFoldersAsync();
        _btnFolderRelocate.Click += async (_, _) => await RelocateSelectedFolderAsync();
        fBar.Controls.AddRange(new Control[] { _btnFolderRefresh, _btnFolderBackup, _btnFolderRelocate });
        fLayout.Controls.Add(fBar, 0, 0);

        _lvFolders = new ListView { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, GridLines = true };
        _lvFolders.Columns.Add("", 180);
        _lvFolders.Columns.Add("", 120);
        _lvFolders.Columns.Add("", 540);
        fLayout.Controls.Add(_lvFolders, 0, 1);
        _grpFolders.Controls.Add(fLayout);
        split.Controls.Add(_grpFolders, 0, 1);

        _subDriverData.Controls.Add(split);
    }

    private void BuildSlimmingSubTab()
    {
        _grpSlim = new GroupBox { Dock = DockStyle.Fill, Padding = new Padding(8) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        _btnSlimScan = MakeBtn(Color.FromArgb(14, 116, 144));
        _btnSlimWinSxS = MakeBtn(Color.FromArgb(217, 119, 6));
        _btnSlimBrowser = MakeBtn(Color.FromArgb(16, 137, 62));
        _btnSlimShader = MakeBtn(Color.FromArgb(124, 58, 237));
        _btnSlimScan.Click += async (_, _) => await ScanLargeFoldersAsync();
        _btnSlimWinSxS.Click += async (_, _) => await RunActionAsync(true, p => _clinic.RunWinSxSCleanupAsync(p));
        _btnSlimBrowser.Click += async (_, _) => await RunActionAsync(false, p => _clinic.CleanBrowserCachesAsync(p));
        _btnSlimShader.Click += async (_, _) => await RunActionAsync(false, p => _clinic.CleanGpuShaderCacheAsync(p));
        bar.Controls.AddRange(new Control[] { _btnSlimScan, _btnSlimWinSxS, _btnSlimBrowser, _btnSlimShader });
        layout.Controls.Add(bar, 0, 0);

        _lvLargeFolders = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        _lvLargeFolders.Columns.Add("", 650);
        _lvLargeFolders.Columns.Add("", 150);
        layout.Controls.Add(_lvLargeFolders, 0, 1);

        _grpSlim.Controls.Add(layout);
        _subSlimming.Controls.Add(_grpSlim);
    }

    private void BuildDiagToolsSubTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 48));

        // Top-Left + Top-Right span: BSOD / Crash Analyzer
        _grpCrash = new GroupBox { Dock = DockStyle.Fill, Padding = new Padding(6) };
        var cLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        cLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var cBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        _btnCrashScan = MakeBtn(Color.FromArgb(220, 38, 38));
        _btnSleepStudy = MakeBtn(Color.FromArgb(14, 116, 144));
        _btnQuickHibernate = MakeBtn(Color.FromArgb(88, 86, 214));
        _btnCrashScan.Click += async (_, _) => await ScanCrashesAsync();
        _btnSleepStudy.Click += async (_, _) => await RunSleepStudyAsync();
        _btnQuickHibernate.Click += (_, _) => _onJumpToForceHibernate?.Invoke();
        _btnQuickHibernate.Visible = _onJumpToForceHibernate is not null;
        cBar.Controls.AddRange(new Control[] { _btnCrashScan, _btnSleepStudy, _btnQuickHibernate });
        cLayout.Controls.Add(cBar, 0, 0);

        _lvCrashes = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        _lvCrashes.Columns.Add("", 125);
        _lvCrashes.Columns.Add("", 110);
        _lvCrashes.Columns.Add("", 90);
        _lvCrashes.Columns.Add("", 460);
        cLayout.Controls.Add(_lvCrashes, 0, 1);
        _grpCrash.Controls.Add(cLayout);
        layout.Controls.Add(_grpCrash, 0, 0);
        layout.SetColumnSpan(_grpCrash, 2);

        // Bottom-Left: File Locksmith
        _grpFileLock = new GroupBox { Dock = DockStyle.Fill, Padding = new Padding(6) };
        var fLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        fLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var fBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        _txtLockFile = new TextBox { Width = 170, Margin = new Padding(0, 4, 6, 0) };
        _btnLockBrowse = MakeBtn(Color.FromArgb(71, 85, 105));
        _btnLockScan = MakeBtn(Color.FromArgb(14, 116, 144));
        _btnLockKill = MakeBtn(Color.FromArgb(220, 38, 38));
        _btnLockBrowse.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog { CheckFileExists = true };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                _txtLockFile.Text = ofd.FileName;
            }
        };
        _btnLockScan.Click += async (_, _) => await ScanFileLockAsync();
        _btnLockKill.Click += async (_, _) => await KillLockingProcessAsync();
        fBar.Controls.AddRange(new Control[] { _txtLockFile, _btnLockBrowse, _btnLockScan, _btnLockKill });
        fLayout.Controls.Add(fBar, 0, 0);

        _lvLockProcs = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        _lvLockProcs.Columns.Add("", 65);
        _lvLockProcs.Columns.Add("", 150);
        _lvLockProcs.Columns.Add("", 190);
        fLayout.Controls.Add(_lvLockProcs, 0, 1);
        _grpFileLock.Controls.Add(fLayout);
        layout.Controls.Add(_grpFileLock, 0, 1);

        // Bottom-Right: Hosts Editor
        _grpHosts = new GroupBox { Dock = DockStyle.Fill, Padding = new Padding(6) };
        var hLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        hLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        hLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var hBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        _btnHostsLoad = MakeBtn(Color.FromArgb(71, 85, 105));
        _btnHostsSave = MakeBtn(Color.FromArgb(22, 163, 74));
        _btnHostsRestore = MakeBtn(Color.FromArgb(217, 119, 6));
        _btnHostsLoad.Click += async (_, _) => await LoadHostsAsync();
        _btnHostsSave.Click += async (_, _) => await SaveHostsAsync();
        _btnHostsRestore.Click += async (_, _) => await RestoreHostsAsync();
        hBar.Controls.AddRange(new Control[] { _btnHostsLoad, _btnHostsSave, _btnHostsRestore });
        hLayout.Controls.Add(hBar, 0, 0);

        _txtHosts = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            Font = new Font("Consolas", 8.5f)
        };
        hLayout.Controls.Add(_txtHosts, 0, 1);
        _grpHosts.Controls.Add(hLayout);
        layout.Controls.Add(_grpHosts, 1, 1);

        _subDiagTools.Controls.Add(layout);
    }

    public void ApplyLocalization()
    {
        _segButtons["report"].Text = _loc.T("clinic.sub_report");
        _segButtons["winget"].Text = _loc.T("clinic.sub_winget");
        _segButtons["driver_data"].Text = _loc.T("clinic.sub_driver_data");
        _segButtons["slimming"].Text = _loc.T("clinic.sub_slimming");
        _segButtons["diag_tools"].Text = _loc.T("clinic.sub_diag_tools");
        foreach (var b in _segButtons.Values) b.Invalidate();
        _grpLog.Text = _loc.T("clinic.log_title");

        _grpReport.Text = _loc.T("clinic.report_group");
        _btnExportReport.Text = _loc.T("clinic.export_report_btn");
        _btnExportProfile.Text = _loc.T("clinic.export_profile_btn");
        _btnImportProfile.Text = _loc.T("clinic.import_profile_btn");

        _grpNet.Text = _loc.T("clinic.net_group");
        _btnPing.Text = _loc.T("clinic.ping_btn");
        _btnPingBench.Text = _loc.T("clinic.ping_bench_btn");
        _btnWifiScan.Text = _loc.T("clinic.wifi_btn");
        _btnWifiCopy.Text = _loc.T("clinic.wifi_copy_btn");
        _btnWifiExport.Text = _loc.T("clinic.wifi_export_btn");
        _btnWifiImport.Text = _loc.T("clinic.wifi_import_btn");
        _lvWifi.Columns[0].Text = _loc.T("clinic.wifi_col_ssid");
        _lvWifi.Columns[1].Text = _loc.T("clinic.wifi_col_sec");
        _lvWifi.Columns[2].Text = _loc.T("clinic.wifi_col_pwd");

        _lblWingetInfo.Text = _loc.T("clinic.winget_info");
        _btnWingetInstall.Text = _loc.T("clinic.winget_install_btn");
        _btnWingetUpgrade.Text = _loc.T("clinic.winget_upgrade_btn");
        _lvWinget.Columns[0].Text = _loc.T("clinic.winget_col_name");
        _lvWinget.Columns[1].Text = _loc.T("clinic.winget_col_cat");
        _lvWinget.Columns[2].Text = _loc.T("clinic.winget_col_id");
        _lvWinget.Columns[3].Text = _loc.T("clinic.winget_col_desc");

        _grpDrivers.Text = _loc.T("clinic.driver_group");
        _btnDriverBackup.Text = _loc.T("clinic.driver_backup_btn");
        _btnDriverRestore.Text = _loc.T("clinic.driver_restore_btn");
        _btnDriverScanOld.Text = _loc.T("clinic.driver_scan_old_btn");
        _btnDriverDelOld.Text = _loc.T("clinic.driver_del_old_btn");
        _lvDrivers.Columns[0].Text = _loc.T("clinic.driver_col_pub");
        _lvDrivers.Columns[1].Text = _loc.T("clinic.driver_col_orig");
        _lvDrivers.Columns[2].Text = _loc.T("clinic.driver_col_prov");
        _lvDrivers.Columns[3].Text = _loc.T("clinic.driver_col_ver");
        _lvDrivers.Columns[4].Text = _loc.T("clinic.driver_col_status");

        _grpFolders.Text = _loc.T("clinic.folder_group");
        _btnFolderRefresh.Text = _loc.T("clinic.folder_refresh_btn");
        _btnFolderBackup.Text = _loc.T("clinic.folder_backup_btn");
        _btnFolderRelocate.Text = _loc.T("clinic.folder_relocate_btn");
        _lvFolders.Columns[0].Text = _loc.T("clinic.folder_col_name");
        _lvFolders.Columns[1].Text = _loc.T("clinic.folder_col_size");
        _lvFolders.Columns[2].Text = _loc.T("clinic.folder_col_path");

        _grpSlim.Text = _loc.T("clinic.slim_group");
        _btnSlimScan.Text = _loc.T("clinic.slim_scan_btn");
        _btnSlimWinSxS.Text = _loc.T("clinic.slim_winsxs_btn");
        _btnSlimBrowser.Text = _loc.T("clinic.slim_browser_btn");
        _btnSlimShader.Text = _loc.T("clinic.slim_shader_btn");
        _lvLargeFolders.Columns[0].Text = _loc.T("clinic.slim_col_path");
        _lvLargeFolders.Columns[1].Text = _loc.T("clinic.slim_col_size");

        _grpCrash.Text = _loc.T("clinic.crash_group");
        _btnCrashScan.Text = _loc.T("clinic.crash_scan_btn");
        _btnSleepStudy.Text = _loc.T("clinic.sleep_study_btn");
        _btnQuickHibernate.Text = _loc.T("clinic.quick_hibernate_btn");
        _lvCrashes.Columns[0].Text = _loc.T("clinic.crash_col_time");
        _lvCrashes.Columns[1].Text = _loc.T("clinic.crash_col_src");
        _lvCrashes.Columns[2].Text = _loc.T("clinic.crash_col_code");
        _lvCrashes.Columns[3].Text = _loc.T("clinic.crash_col_diag");

        _grpFileLock.Text = _loc.T("clinic.lock_group");
        _btnLockBrowse.Text = _loc.T("clinic.lock_browse_btn");
        _btnLockScan.Text = _loc.T("clinic.lock_scan_btn");
        _btnLockKill.Text = _loc.T("clinic.lock_kill_btn");
        _lvLockProcs.Columns[0].Text = "PID";
        _lvLockProcs.Columns[1].Text = _loc.T("clinic.lock_col_proc");
        _lvLockProcs.Columns[2].Text = _loc.T("clinic.lock_col_desc");

        _grpHosts.Text = _loc.T("clinic.hosts_group");
        _btnHostsLoad.Text = _loc.T("clinic.hosts_load_btn");
        _btnHostsSave.Text = _loc.T("clinic.hosts_save_btn");
        _btnHostsRestore.Text = _loc.T("clinic.hosts_restore_btn");
    }

    public async Task OnTabActivatedAsync()
    {
        if (_lvFolders.Items.Count == 0)
        {
            await RefreshUserFoldersAsync();
        }
    }

    private async Task GenerateHealthReportAsync()
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            AppendLog("[Report] Collecting hardware, SSD health, BSOD minidumps, and critical events...");
            var (hw, live, startups, ver) = await _getReportContextAsync();
            if (hw is null) return;

            var report = await _clinic.CollectHealthReportAsync(hw, live, startups, ver);
            string html = HealthReportBuilder.BuildHtml(report);

            using var sfd = new SaveFileDialog
            {
                Filter = "HTML Report (*.html)|*.html",
                FileName = $"WinOptSuite_HealthReport_{Environment.MachineName}_{DateTime.Now:yyyyMMdd_HHmm}.html"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            File.WriteAllText(sfd.FileName, html);
            AppendLog($"[Report] ✓ Saved: {sfd.FileName}");
            Process.Start(new ProcessStartInfo { FileName = sfd.FileName, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppendLog($"[Report] ✗ {ex.Message}");
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task RunPingAsync()
    {
        string host = _txtPingHost.Text.Trim();
        AppendLog($"[Ping] Testing {host}...");
        var res = await _clinic.RunPingTestAsync(host, 4);
        if (!string.IsNullOrEmpty(res.ErrorMessage))
        {
            AppendLog($"[Ping] ✗ {res.Host}: {res.ErrorMessage}");
        }
        else
        {
            AppendLog($"[Ping] ✓ {res.Host} — {res.Received}/{res.Sent} ok | Min {res.MinMs}ms / Avg {res.AvgMs}ms / Max {res.MaxMs}ms");
        }
    }

    private async Task LoadWifiAsync()
    {
        AppendLog("[Wi-Fi] Reading saved WLAN profiles...");
        var items = await _clinic.GetSavedWifiProfilesAsync();
        _lvWifi.BeginUpdate();
        _lvWifi.Items.Clear();
        foreach (var w in items)
        {
            var lvi = new ListViewItem(w.Ssid);
            lvi.SubItems.Add(w.Security);
            lvi.SubItems.Add(w.Password);
            _lvWifi.Items.Add(lvi);
        }
        _lvWifi.EndUpdate();
        AppendLog($"[Wi-Fi] Found {items.Count} saved profile(s).");
    }

    private async Task InstallSelectedWingetAsync()
    {
        var ids = _lvWinget.CheckedItems.Cast<ListViewItem>()
            .Select(i => (i.Tag as WingetAppEntry)?.WingetId ?? "")
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();
        if (ids.Count == 0) return;

        await RunActionAsync(false, p => _clinic.InstallWingetAppsAsync(ids, p));
    }

    private async Task BackupDriversAsync()
    {
        if (!EnsureAdmin()) return;
        using var fbd = new FolderBrowserDialog { Description = _loc.T("clinic.driver_backup_btn") };
        if (fbd.ShowDialog(this) != DialogResult.OK) return;

        string target = Path.Combine(fbd.SelectedPath, $"DriversBackup_{Environment.MachineName}_{DateTime.Now:yyyyMMdd}");
        await RunActionAsync(true, p => _clinic.BackupDriversAsync(target, p));
    }

    private async Task RestoreDriversAsync()
    {
        if (!EnsureAdmin()) return;
        using var fbd = new FolderBrowserDialog { Description = _loc.T("clinic.driver_restore_btn") };
        if (fbd.ShowDialog(this) != DialogResult.OK) return;

        await RunActionAsync(true, p => _clinic.RestoreDriversAsync(fbd.SelectedPath, p));
    }

    private async Task ScanOldDriversAsync()
    {
        AppendLog("[DriverStore] Scanning 3rd-party driver packages...");
        var list = await _clinic.ScanOldDriverPackagesAsync();
        _lvDrivers.BeginUpdate();
        _lvDrivers.Items.Clear();
        foreach (var d in list)
        {
            var lvi = new ListViewItem(d.PublishedName) { Tag = d, Checked = d.IsSupersededOlder };
            lvi.SubItems.Add(d.OriginalName);
            lvi.SubItems.Add(d.Provider);
            lvi.SubItems.Add(d.Version);
            lvi.SubItems.Add(d.IsSupersededOlder ? _loc.T("clinic.driver_status_old") : _loc.T("clinic.driver_status_cur"));
            _lvDrivers.Items.Add(lvi);
        }
        _lvDrivers.EndUpdate();
        AppendLog($"[DriverStore] Found {list.Count} packages ({list.Count(x => x.IsSupersededOlder)} superseded old versions).");
    }

    private async Task DeleteSelectedOldDriversAsync()
    {
        var infs = _lvDrivers.CheckedItems.Cast<ListViewItem>()
            .Select(i => (i.Tag as DriverPackageInfo)?.PublishedName ?? "")
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();
        if (infs.Count == 0) return;

        await RunActionAsync(true, p => _clinic.DeleteOldDriverPackagesAsync(infs, p));
        await ScanOldDriversAsync();
    }

    private async Task RefreshUserFoldersAsync()
    {
        var folders = await _clinic.GetUserFoldersInfoAsync();
        if (IsDisposed) return;

        _lvFolders.BeginUpdate();
        _lvFolders.Items.Clear();
        foreach (var f in folders)
        {
            string label = f.Kind switch
            {
                UserFolderKind.Desktop => _loc.T("clinic.folder_desktop"),
                UserFolderKind.Documents => _loc.T("clinic.folder_documents"),
                _ => _loc.T("clinic.folder_pictures")
            };
            var lvi = new ListViewItem(label) { Tag = f, Checked = true };
            lvi.SubItems.Add(f.SizeMb >= 1024 ? $"{f.SizeMb / 1024.0:F2} GB" : $"{f.SizeMb:F1} MB");
            lvi.SubItems.Add(f.CurrentPath);
            _lvFolders.Items.Add(lvi);
        }
        _lvFolders.EndUpdate();
    }

    private async Task BackupUserFoldersAsync()
    {
        var kinds = _lvFolders.CheckedItems.Cast<ListViewItem>()
            .Select(i => i.Tag as UserFolderInfo)
            .Where(x => x is not null)
            .Select(x => x!.Kind)
            .ToList();
        if (kinds.Count == 0) return;

        using var fbd = new FolderBrowserDialog { Description = _loc.T("clinic.folder_backup_btn") };
        if (fbd.ShowDialog(this) != DialogResult.OK) return;

        string dest = Path.Combine(fbd.SelectedPath, $"UserBackup_{Environment.UserName}_{DateTime.Now:yyyyMMdd}");
        await RunActionAsync(false, p => _clinic.BackupUserFoldersAsync(kinds, dest, p));
    }

    private async Task RelocateSelectedFolderAsync()
    {
        if (_lvFolders.SelectedItems.Count == 0 || _lvFolders.SelectedItems[0].Tag is not UserFolderInfo info) return;

        using var fbd = new FolderBrowserDialog { Description = _loc.T("clinic.folder_relocate_btn") };
        if (fbd.ShowDialog(this) != DialogResult.OK) return;

        string targetPath = Path.Combine(fbd.SelectedPath, info.Kind.ToString());
        var confirm = MessageBox.Show(
            this,
            _loc.T("clinic.folder_relocate_confirm", info.Kind, targetPath),
            _loc.T("app.title"),
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        await RunActionAsync(false, p => _clinic.RelocateUserFolderAsync(info.Kind, targetPath, p));
        await RefreshUserFoldersAsync();
    }

    private async Task ScanLargeFoldersAsync()
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            string sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
            AppendLog($"[Slim] Scanning top 20 largest folders on {sysRoot}...");
            var items = await _clinic.ScanTopLargeFoldersAsync(sysRoot, 20);
            _lvLargeFolders.BeginUpdate();
            _lvLargeFolders.Items.Clear();
            foreach (var f in items)
            {
                var lvi = new ListViewItem(f.Path);
                lvi.SubItems.Add(f.SizeGb >= 1.0 ? $"{f.SizeGb:F2} GB" : $"{f.SizeMb:F0} MB");
                _lvLargeFolders.Items.Add(lvi);
            }
            _lvLargeFolders.EndUpdate();
            AppendLog($"[Slim] Scan complete ({items.Count} folders).");
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task RunMultiNodePingAsync()
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            AppendLog("[Ping Benchmark] Testing 5 major DNS / network nodes concurrently...");
            var results = await _clinic.RunMultiNodePingBenchmarkAsync();
            foreach (var r in results)
            {
                if (r.Result.Received == 0)
                {
                    AppendLog($"  ✗ {r.Label} ({r.Host}) — 100% loss ({r.Result.ErrorMessage})");
                }
                else
                {
                    int loss = (int)Math.Round((r.Result.Sent - r.Result.Received) * 100.0 / r.Result.Sent);
                    AppendLog($"  ✓ {r.Label} ({r.Host}) — Avg {r.Result.AvgMs} ms (Min {r.Result.MinMs} / Max {r.Result.MaxMs} ms, Loss {loss}%)");
                }
            }

            var best = results.FirstOrDefault(x => x.Result.Received > 0);
            if (best is not null)
            {
                AppendLog($"[Ping Benchmark] ★ Fastest node: {best.Label} ({best.Host}) — {best.Result.AvgMs} ms");
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task ExportWifiAsync()
    {
        using var fbd = new FolderBrowserDialog { Description = _loc.T("clinic.wifi_export_btn") };
        if (fbd.ShowDialog(this) != DialogResult.OK) return;
        string dest = Path.Combine(fbd.SelectedPath, $"WiFiBackup_{DateTime.Now:yyyyMMdd}");
        await RunActionAsync(false, p => _clinic.ExportWifiProfilesAsync(dest, p));
    }

    private async Task ImportWifiAsync()
    {
        using var fbd = new FolderBrowserDialog { Description = _loc.T("clinic.wifi_import_btn") };
        if (fbd.ShowDialog(this) != DialogResult.OK) return;
        await RunActionAsync(true, p => _clinic.ImportWifiProfilesAsync(fbd.SelectedPath, p));
        await LoadWifiAsync();
    }

    private async Task ScanCrashesAsync()
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            AppendLog("[Crash Diag] Scanning last 30 days of Minidump & System Event Log (BSOD / Kernel-Power 41 / WHEA)...");
            var items = await _clinic.AnalyzeRecentCrashesAsync(30);
            _lvCrashes.BeginUpdate();
            _lvCrashes.Items.Clear();
            foreach (var c in items)
            {
                var lvi = new ListViewItem(c.TimeLocal.ToString("yyyy-MM-dd HH:mm"));
                lvi.SubItems.Add(c.Category);
                lvi.SubItems.Add(c.Code);
                lvi.SubItems.Add(c.PlainDiagnosis);
                _lvCrashes.Items.Add(lvi);
            }
            _lvCrashes.EndUpdate();
            AppendLog(items.Count == 0
                ? "[Crash Diag] ✓ No BSOD / Kernel-Power 41 / WHEA crashes found in the last 30 days."
                : $"[Crash Diag] Found {items.Count} crash / critical event(s) in the last 30 days.");
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task RunSleepStudyAsync()
    {
        if (_isBusy) return;
        if (!EnsureAdmin()) return;

        _isBusy = true;
        var progress = new Progress<string>(line => AppendLog(line));
        try
        {
            var (ok, summary, reportPath) = await _clinic.RunSleepStudyReportAsync(progress);
            AppendLog($"{(ok ? "✓" : "✗")} {summary}");
            if (ok && !string.IsNullOrWhiteSpace(reportPath) && File.Exists(reportPath))
            {
                try
                {
                    Process.Start(new ProcessStartInfo { FileName = reportPath, UseShellExecute = true });
                }
                catch { }
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task ScanFileLockAsync()
    {
        if (_isBusy) return;
        string path = _txtLockFile.Text.Trim();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            AppendLog("[File Locksmith] Please select an existing file first.");
            return;
        }

        _isBusy = true;
        try
        {
            var procs = await _clinic.FindLockingProcessesAsync(path);
            _lvLockProcs.BeginUpdate();
            _lvLockProcs.Items.Clear();
            foreach (var p in procs)
            {
                var lvi = new ListViewItem(p.ProcessId.ToString()) { Tag = p };
                lvi.SubItems.Add(p.ProcessName + (p.IsSystemProtected ? " [Protected]" : ""));
                lvi.SubItems.Add(p.Description);
                _lvLockProcs.Items.Add(lvi);
            }
            _lvLockProcs.EndUpdate();
            AppendLog(procs.Count == 0
                ? $"[File Locksmith] No locking processes found for {Path.GetFileName(path)}."
                : $"[File Locksmith] Found {procs.Count} process(es) locking {Path.GetFileName(path)}.");
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task KillLockingProcessAsync()
    {
        if (_lvLockProcs.SelectedItems.Count == 0 || _lvLockProcs.SelectedItems[0].Tag is not FileLockProcessInfo info)
        {
            return;
        }

        if (info.IsSystemProtected)
        {
            AppendLog($"[File Locksmith] ✗ Protected Windows system process cannot be terminated: {info.ProcessName}");
            return;
        }

        var (ok, summary) = await _clinic.TerminateLockingProcessAsync(info.ProcessId);
        AppendLog($"[File Locksmith] {(ok ? "✓" : "✗")} {summary}");
        if (ok)
        {
            await ScanFileLockAsync();
        }
    }

    private async Task LoadHostsAsync()
    {
        var (ok, content, path) = await _clinic.ReadHostsFileAsync();
        if (ok)
        {
            _txtHosts.Text = content;
            AppendLog($"[Hosts] Loaded {path}");
        }
        else
        {
            AppendLog($"[Hosts] ✗ {content}");
        }
    }

    private async Task SaveHostsAsync()
    {
        if (!EnsureAdmin()) return;
        var (ok, summary) = await _clinic.SaveHostsFileAsync(_txtHosts.Text);
        AppendLog($"[Hosts] {(ok ? "✓" : "✗")} {summary}");
    }

    private async Task RestoreHostsAsync()
    {
        if (!EnsureAdmin()) return;
        var (ok, summary) = await _clinic.RestoreHostsBackupAsync();
        AppendLog($"[Hosts] {(ok ? "✓" : "✗")} {summary}");
        if (ok)
        {
            await LoadHostsAsync();
        }
    }

    private bool EnsureAdmin()
    {
        if (_isAdmin()) return true;
        MessageBox.Show(this, _loc.T("tools.admin_required"), _loc.T("app.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private async Task RunActionAsync(bool requireAdmin, Func<IProgress<string>, Task<(bool Succeeded, string Summary)>> action)
    {
        if (_isBusy) return;
        if (requireAdmin && !EnsureAdmin()) return;

        _isBusy = true;
        var progress = new Progress<string>(line => AppendLog(line));
        try
        {
            var (ok, summary) = await action(progress);
            AppendLog($"{(ok ? "✓" : "✗")} {summary}");
        }
        catch (Exception ex)
        {
            AppendLog($"✗ {ex.Message}");
        }
        finally
        {
            _isBusy = false;
        }
    }

    public void AppendLog(string line)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => AppendLog(line));
            return;
        }
        _txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}{Environment.NewLine}");
    }

    private static Button MakeBtn(Color back) => new IosButton
    {
        CornerRadius = 9,
        PillBackColor = back,
        PillForeColor = Color.White,
        Padding = new Padding(12, 5, 12, 5),
        Margin = new Padding(0, 0, 8, 4)
    };
}
