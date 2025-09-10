using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public sealed partial class MainForm : Form
{
    private readonly AppConfig _config;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetWindowTextW(IntPtr hWnd, string lpString);

    [DllImport("kernel32.dll")]
    private static extern bool AllocConsole();

    public MainForm()
    {
        InitializeComponent();
        if (IsInDesignMode())
        {
            _config = new AppConfig();
            return;
        }
        _config = AppConfig.LoadOrCreate();
        Load += (_, __) => RefreshList();
    }

    private void RefreshList()
    {
        _grid.Rows.Clear();
        var cfg = _config;
        foreach (var entry in cfg.Games)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Directory)) continue;
            var normalized = ProcessHelpers.NormalizeDir(entry.Directory);
            var exists = Directory.Exists(normalized);
            var running = exists && ProcessHelpers.IsDirRunning(normalized);
            var procs = exists ? ProcessHelpers.GetD2RProcessesForDir(normalized).ToList() : new List<Process>();
            string status = exists ? (running ? "运行中" : "已停止") : "目录不存在";
            string detectText = procs.Count == 0 ? "-" : (procs.Any(p => HandleHelper.IsDetectionPresent(p, cfg)) ? "开启" : "关闭");

            string title = procs.Count > 0 ? (procs[0]?.MainWindowTitle ?? "") : "";
            string pid = procs.Count > 0 ? procs[0].Id.ToString() : "";

            int rowIndex = _grid.Rows.Add(normalized, title, pid, status, detectText);
            var row = _grid.Rows[rowIndex];
            row.Tag = new RowData { Directory = normalized, Processes = procs, CustomTitle = entry.CustomTitle };
            
            var btnCell = (DataGridViewButtonCell)row.Cells["colAction"];
            btnCell.Value = running ? "停止" : "启动";
        }
    }

    private RowData? GetSelected()
    {
        if (_grid.SelectedRows.Count == 0) return null;
        return _grid.SelectedRows[0].Tag as RowData;
    }

    private void KillSelected()
    {
        var row = GetSelected();
        if (row == null) return;
        foreach (var p in ProcessHelpers.GetD2RProcessesForDir(row.Directory))
        {
            try { if (!p.HasExited) p.Kill(); } catch { }
        }
        RefreshList();
    }

    private void CloseDetectSelected()
    {
        var row = GetSelected();
        if (row == null) return;
        var cfg = _config;
        foreach (var p in ProcessHelpers.GetD2RProcessesForDir(row.Directory))
        {
            HandleHelper.CloseMultiProcessHandle(p, cfg);
            TryRenameWindow(p, row.Directory, row.CustomTitle);
        }
        RefreshList();
    }

    private void StartSelected()
    {
        var row = GetSelected();
        if (row == null) return;

        try
        {
            var profileName = string.IsNullOrWhiteSpace(row.CustomTitle) ? new DirectoryInfo(row.Directory).Name : row.CustomTitle!;
            
            BrowserHelper.EnsureFirefoxProfileAndSetDefault(profileName);

            ProcessHelpers.KillBattleNetRelated();
            ProcessHelpers.StartLauncherUnelevated(row.Directory);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Start Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 1500 };
            t.Tick += (_, __) => { t.Stop(); t.Dispose(); RefreshList(); };
            t.Start();
        }
    }

    private static void TryRenameWindow(Process p, string dir, string? custom)
    {
        try
        {
            string name = string.IsNullOrWhiteSpace(custom) ? new DirectoryInfo(dir).Name : custom!;
            if (p.MainWindowHandle != IntPtr.Zero)
            {
                SetWindowTextW(p.MainWindowHandle, name);
            }
        }
        catch { }
    }

    private sealed class RowData
    {
        public string Directory { get; set; } = string.Empty;
        public List<Process> Processes { get; set; } = new List<Process>();
        public string? CustomTitle { get; set; }
    }

    private void Grid_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0) return;
        if (_grid.Columns[e.ColumnIndex].Name != "colAction") return;

        var row = _grid.Rows[e.RowIndex];
        var data = row.Tag as RowData;
        if (data == null) return;
        bool running = data.Processes != null && data.Processes.Any();
        
        if (running)
        {
            foreach (var p in ProcessHelpers.GetD2RProcessesForDir(data.Directory))
            {
                try { if (!p.HasExited) p.Kill(); } catch { }
            }
        }
        else
        {
            try
            {
                var profileName = string.IsNullOrWhiteSpace(data.CustomTitle) ? new DirectoryInfo(data.Directory).Name : data.CustomTitle!;
                
                // 如果配置中已有已解析的 FirefoxProfile 信息，优先使用并在启动战网等待间隙设置默认浏览器
                var saved = _config.Games.FirstOrDefault(g => string.Equals(ProcessHelpers.NormalizeDir(g.Directory), data.Directory, StringComparison.OrdinalIgnoreCase));
                string? savedRelPath = saved?.FirefoxProfile?.Path;

                _lblHint.Text = "战网启动中，请稍候...";

                ProcessHelpers.KillBattleNetRelated();
                ProcessHelpers.StartLauncherUnelevated(data.Directory);
                
                // 在战网启动的几秒间隙执行浏览器相关设置
                System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        // 确保 Profile 存在并设为默认（无界面）
                        BrowserHelper.EnsureFirefoxProfileAndSetDefault(profileName);

                        // 如果已有相对路径信息，尽量同步到 profiles.ini / installs.ini 的 Install 段
                        if (!string.IsNullOrWhiteSpace(savedRelPath))
                        {
                            try
                            {
                                // 重用 BrowserHelper 的内部逻辑：强制更新 Install 段默认路径
                                // 这里通过公开的轻量流程：调用 UpdateProfilesIniForDefault + 自定义的 Install 段修正
                                ForceSetInstallDefaults(savedRelPath);
                            }
                            catch { }
                        }
                    }
                    catch { }
                });

                var btnCell = (DataGridViewButtonCell)row.Cells["colAction"];
                btnCell.Value = "启动中...";
                btnCell.FlatStyle = FlatStyle.Popup;
                
                StartLaunchMonitor(row, data);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Start Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        
        System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 1500 };
        t.Tick += (_, __) => { t.Stop(); t.Dispose(); RefreshList(); };
        t.Start();
    }

    private static void ForceSetInstallDefaults(string relativePath)
    {
        try
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var firefoxDir = Path.Combine(appData, "Mozilla", "Firefox");
            var profilesIni = Path.Combine(firefoxDir, "profiles.ini");
            var installsIni = Path.Combine(firefoxDir, "installs.ini");

            // 更新 profiles.ini 中 [Install....] 小节的 Default= 为指定路径，并 Locked=1
            if (File.Exists(profilesIni))
            {
                var lines = File.ReadAllLines(profilesIni).ToList();
                var outLines = new List<string>();
                bool inInstall = false;
                foreach (var line in lines)
                {
                    var trimmed = line.TrimStart();
                    if (trimmed.StartsWith("["))
                    {
                        if (inInstall)
                        {
                            if (!outLines.LastOrDefault()?.TrimStart().StartsWith("Locked=", StringComparison.OrdinalIgnoreCase) ?? true)
                                outLines.Add("Locked=1");
                        }
                        inInstall = trimmed.StartsWith("[Install", StringComparison.OrdinalIgnoreCase);
                        outLines.Add(line);
                        continue;
                    }
                    if (inInstall && trimmed.StartsWith("Default=", StringComparison.OrdinalIgnoreCase))
                    {
                        outLines.Add($"Default={relativePath}");
                        continue;
                    }
                    outLines.Add(line);
                }
                File.WriteAllLines(profilesIni, outLines);
            }

            // 更新 installs.ini 中 [......Install 或 GUID] 小节的 Default= 与 Locked=1
            if (File.Exists(installsIni))
            {
                var lines = File.ReadAllLines(installsIni).ToList();
                var outLines = new List<string>();
                bool inInstall = false;
                foreach (var line in lines)
                {
                    var trimmed = line.TrimStart();
                    if (trimmed.StartsWith("["))
                    {
                        if (inInstall)
                        {
                            if (!outLines.LastOrDefault()?.TrimStart().StartsWith("Locked=", StringComparison.OrdinalIgnoreCase) ?? true)
                                outLines.Add("Locked=1");
                        }
                        // Firefox 安装段一般为 [Install...] 或 [<GUID>]
                        inInstall = trimmed.StartsWith("[Install", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("[308046B0AF4A39CB", StringComparison.OrdinalIgnoreCase);
                        outLines.Add(line);
                        continue;
                    }
                    if (inInstall && trimmed.StartsWith("Default=", StringComparison.OrdinalIgnoreCase))
                    {
                        outLines.Add($"Default={relativePath}");
                        continue;
                    }
                    outLines.Add(line);
                }
                File.WriteAllLines(installsIni, outLines);
            }
        }
        catch { }
    }

    private void StartLaunchMonitor(DataGridViewRow row, RowData data)
    {
        var start = DateTime.UtcNow;
        var deadline = start.AddMinutes(3);
        System.Threading.Tasks.Task.Run(async () =>
        {
            while (DateTime.UtcNow < deadline)
            {
                await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(10));
                var procs = ProcessHelpers.GetD2RProcessesForDir(data.Directory).ToList();
                if (procs.Count > 0)
                {
                    foreach (var p in procs)
                    {
                        HandleHelper.CloseMultiProcessHandle(p, _config);
                        TryRenameWindow(p, data.Directory, data.CustomTitle);
                    }
                    
                    BeginInvoke(new Action(() =>
                    {
                        var targetRow = FindRowByDirectory(data.Directory) ?? row;
                        UpdateRowFromProcesses(targetRow, data, procs);
                        var btnCell = (DataGridViewButtonCell)targetRow.Cells["colAction"];
                        btnCell.Value = "停止";
                        btnCell.FlatStyle = FlatStyle.Standard;
                    }));
                    return;
                }
                else
                {
                    BeginInvoke(new Action(() =>
                    {
                        var targetRow = FindRowByDirectory(data.Directory) ?? row;
                        UpdateRowFromProcesses(targetRow, data, procs);
                    }));
                }
            }
            
            BeginInvoke(new Action(() =>
            {
                var targetRow = FindRowByDirectory(data.Directory) ?? row;
                var btnCell = (DataGridViewButtonCell)targetRow.Cells["colAction"];
                btnCell.Value = "启动";
                btnCell.FlatStyle = FlatStyle.Standard;
                RefreshList();
            }));
        });
    }

    private void UpdateRowFromProcesses(DataGridViewRow row, RowData data, List<Process> procs)
    {
        data.Processes = procs;
        bool exists = Directory.Exists(data.Directory);
        bool running = procs.Count > 0;
        string status = exists ? (running ? "Running" : "Stopped") : "Dir Not Found";
        string detectText = procs.Count == 0 ? "-" : (procs.Any(p => HandleHelper.IsDetectionPresent(p, _config)) ? "Open" : "Closed");
        string title = procs.Count > 0 ? (procs[0]?.MainWindowTitle ?? "") : "";
        string pid = procs.Count > 0 ? procs[0].Id.ToString() : "";
        
        TrySetRowCell(row, "colTitle", title);
        TrySetRowCell(row, "colPid", pid);
        TrySetRowCell(row, "colStatus", status);
        TrySetRowCell(row, "colCount", procs.Count.ToString());
        TrySetRowCell(row, "colDetect", detectText);
        TrySetRowCell(row, "colNote", exists ? "" : "Invalid Path");
    }

    private bool TrySetRowCell(DataGridViewRow row, string columnName, object value)
    {
        try
        {
            var col = _grid.Columns[columnName];
            if (col == null) return false;
            if (row == null) return false;
            if (row.DataGridView != _grid)
            {
                var r = FindRowByDirectory((row.Cells.Count > 0 ? row.Cells[0].Value?.ToString() : null) ?? string.Empty);
                if (r == null) return false;
                r.Cells[col.Index].Value = value;
                return true;
            }
            row.Cells[col.Index].Value = value;
            return true;
        }
        catch { return false; }
    }

    private DataGridViewRow? FindRowByDirectory(string directory)
    {
        foreach (DataGridViewRow r in _grid.Rows)
        {
            var dirVal = r.Cells["colDir"].Value?.ToString() ?? string.Empty;
            if (string.Equals(dirVal, directory, StringComparison.OrdinalIgnoreCase))
                return r;
        }
        return null;
    }

    private void OpenConfig()
    {
        using var dlg = new ConfigForm(_config);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            RefreshList();
        }
    }

    private void ShowFirefoxStatus()
    {
        try
        {
            var profilesIniPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Mozilla", "Firefox", "profiles.ini");
            if (File.Exists(profilesIniPath))
            {
                var content = File.ReadAllText(profilesIniPath);
                MessageBox.Show(this, content, "Firefox profiles.ini Content", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(this, "profiles.ini file not found", "Firefox Status", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to get Firefox status: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void TestFirefoxProfile()
    {
        try
        {
            var row = GetSelected();
            if (row == null)
            {
                MessageBox.Show(this, "Please select a directory first", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var profileName = string.IsNullOrWhiteSpace(row.CustomTitle) ? new DirectoryInfo(row.Directory).Name : row.CustomTitle!;
            
            var result = MessageBox.Show(this, $"Test setting Firefox profile: {profileName}?\n\nThis will:\n1. Close current Firefox\n2. Create/update profile\n3. Set as default\n4. Launch Firefox", 
                "Test Firefox Configuration", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            
            if (result == DialogResult.Yes)
            {
                AllocConsole();
                
                BrowserHelper.EnsureFirefoxProfileAndSetDefault(profileName);
                
                System.Threading.Thread.Sleep(2000);
                BrowserHelper.LaunchFirefoxWithProfile(profileName);
                
                MessageBox.Show(this, $"Firefox profile test completed!\nPlease check about:profiles page in Firefox to confirm '{profileName}' is the default profile.", 
                    "Test Completed", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to test Firefox profile: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private bool IsInDesignMode()
    {
        try
        {
            return LicenseManager.UsageMode == LicenseUsageMode.Designtime || Process.GetCurrentProcess().ProcessName.Equals("devenv", StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private void BtnRefresh_Click(object? sender, EventArgs e)
    {
        RefreshList();
    }

    private void BtnStart_Click(object? sender, EventArgs e)
    {
        StartSelected();
    }

    private void BtnKill_Click(object? sender, EventArgs e)
    {
        KillSelected();
    }

    private void BtnCloseDetect_Click(object? sender, EventArgs e)
    {
        CloseDetectSelected();
    }

    private void BtnKillAll_Click(object? sender, EventArgs e)
    {
        ProcessHelpers.KillAllD2R();
        RefreshList();
    }

    private void BtnKillFirefox_Click(object? sender, EventArgs e)
    {
        BrowserHelper.KillFirefoxProcesses();
    }

    private void BtnConfig_Click(object? sender, EventArgs e)
    {
        OpenConfig();
    }
}