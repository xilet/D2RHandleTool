using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

public sealed partial class ConfigForm : Form
{
    private AppConfig _config;

    public ConfigForm()
    {
        InitializeComponent();
        if (IsInDesignMode())
        {
            _config = new AppConfig();
            return;
        }
        _config = new AppConfig();
    }

    public ConfigForm(AppConfig config)
    {
        InitializeComponent();
        _config = config;
    }

    private void LoadData()
    {
        _grid.Rows.Clear();
        foreach (var g in _config.Games)
        {
            _grid.Rows.Add(g.Directory, g.CustomTitle ?? string.Empty);
        }
        _txtHandle.Text = _config.HandleExePath ?? string.Empty;
    }

    private void BrowseHandle()
    {
        using var ofd = new OpenFileDialog
        {
            Filter = "handle64.exe|handle64.exe|所有文件|*.*",
            FileName = "handle64.exe"
        };
        if (ofd.ShowDialog(this) == DialogResult.OK)
        {
            _txtHandle.Text = ofd.FileName;
        }
    }

    private void SaveAndClose()
    {
        _config.HandleExePath = string.IsNullOrWhiteSpace(_txtHandle.Text) ? null : _txtHandle.Text.Trim();
        _config.Games.Clear();
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.IsNewRow) continue;
            var dir = (row.Cells["colDir"].Value?.ToString() ?? string.Empty).Trim();
            var title = (row.Cells["colTitle"].Value?.ToString() ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(title))
            {
                if (title.Any(char.IsWhiteSpace))
                {
                    MessageBox.Show(this, "自定义标题不能包含空格", "校验失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                foreach (var c in System.IO.Path.GetInvalidFileNameChars())
                {
                    if (title.Contains(c))
                    {
                        MessageBox.Show(this, $"自定义标题包含非法字符: {c}", "校验失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
            }
            if (!string.IsNullOrWhiteSpace(dir))
            {
                var entry = new GameEntry
                {
                    Directory = dir,
                    CustomTitle = string.IsNullOrWhiteSpace(title) ? null : title
                };

                // 扫描 Firefox 配置，必要时创建并设为默认，带进度
                var profileDisplayName = entry.CustomTitle ?? new DirectoryInfo(dir).Name;
                var profileInfo = TryDiscoverOrCreateFirefoxProfile(profileDisplayName);
                entry.FirefoxProfile = profileInfo;

                // 写入 user.js 与 userChrome.css 以在 Firefox 标题栏上方显示 Profile 名称
                TryEnsureFirefoxTitleCustomization(profileInfo, profileDisplayName);

                _config.Games.Add(entry);
            }
        }

        var path = AppConfig.GetConfigPath();
        File.WriteAllText(path, JsonSerializer.Serialize(_config, new JsonSerializerOptions { WriteIndented = true }));
        DialogResult = DialogResult.OK;
        Close();
    }

    private FirefoxProfileInfo TryDiscoverOrCreateFirefoxProfile(string desiredName)
    {
        UpdateProgress(5, $"扫描 Firefox profiles.ini 中的配置: {desiredName}");
        var info = new FirefoxProfileInfo();
        try
        {
            var profilesIni = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Mozilla", "Firefox", "profiles.ini");
            if (File.Exists(profilesIni))
            {
                var lines = File.ReadAllLines(profilesIni);
                string currentSection = string.Empty;
                string name = string.Empty;
                string path = string.Empty;
                bool inProfile = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    var raw = lines[i];
                    var line = raw.Trim();
                    if (line.StartsWith("[Profile", StringComparison.OrdinalIgnoreCase))
                    {
                        currentSection = line.Trim('[', ']');
                        name = string.Empty; path = string.Empty; inProfile = true;
                        continue;
                    }
                    if (line.StartsWith("[")) { inProfile = false; continue; }
                    if (!inProfile) continue;
                    if (line.StartsWith("Name=", StringComparison.OrdinalIgnoreCase)) name = line.Substring(5).Trim();
                    else if (line.StartsWith("Path=", StringComparison.OrdinalIgnoreCase)) path = line.Substring(5).Trim();
                    if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(path))
                    {
                        if (string.Equals(name, desiredName, StringComparison.OrdinalIgnoreCase))
                        {
                            info.SectionName = currentSection;
                            info.Name = name;
                            info.Path = path.Replace('\\','/');
                            UpdateProgress(35, $"找到现有配置: {info.SectionName} -> {info.Path}");
                            goto FINALIZE;
                        }
                    }
                }
            }

            // 未找到则创建
            UpdateProgress(40, $"未找到，创建配置: {desiredName}");
            BrowserHelper.KillFirefoxProcesses();
            var exe = BrowserHelper.GetFirefoxExePath();
            if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
            {
                // 创建配置
                RunProcessSilent(exe, $"-CreateProfile \"{desiredName}\" -headless", 10000);
                UpdateProgress(60, "创建完成，读取 profiles.ini");
                // 用指定配置启动一次，便于写入默认标记
                RunProcessSilent(exe, $"-P \"{desiredName}\" -new-instance -headless -no-remote", 8000, killAfterWait: true);
                UpdateProgress(70, "尝试读取新配置信息");

                // 重新读取
                var profilesIni2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Mozilla", "Firefox", "profiles.ini");
                if (File.Exists(profilesIni2))
                {
                    var lines = File.ReadAllLines(profilesIni2);
                    string currentSection = string.Empty;
                    string name = string.Empty;
                    string path = string.Empty;
                    bool inProfile = false;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        var raw = lines[i];
                        var line = raw.Trim();
                        if (line.StartsWith("[Profile", StringComparison.OrdinalIgnoreCase))
                        {
                            currentSection = line.Trim('[', ']');
                            name = string.Empty; path = string.Empty; inProfile = true;
                            continue;
                        }
                        if (line.StartsWith("[")) { inProfile = false; continue; }
                        if (!inProfile) continue;
                        if (line.StartsWith("Name=", StringComparison.OrdinalIgnoreCase)) name = line.Substring(5).Trim();
                        else if (line.StartsWith("Path=", StringComparison.OrdinalIgnoreCase)) path = line.Substring(5).Trim();
                        if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(path))
                        {
                            if (string.Equals(name, desiredName, StringComparison.OrdinalIgnoreCase))
                            {
                                info.SectionName = currentSection;
                                info.Name = name;
                                info.Path = path.Replace('\\','/');
                                UpdateProgress(90, $"新配置创建完成: {info.SectionName} -> {info.Path}");
                                goto FINALIZE;
                            }
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"处理 Firefox 配置失败: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

FINALIZE:
        UpdateProgress(100, "完成");
        return info;
    }

    private void UpdateProgress(int percent, string text)
    {
        try
        {
            _progress.Value = Math.Max(_progress.Minimum, Math.Min(_progress.Maximum, percent));
            _progress.Refresh();
        }
        catch { }
        this.Text = $"配置编辑 - {text}";
    }

    private static void RunProcessSilent(string file, string args, int waitMs, bool killAfterWait = false)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = file,
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            using var p = System.Diagnostics.Process.Start(psi);
            if (p != null)
            {
                p.WaitForExit(waitMs);
                if (!p.HasExited && killAfterWait)
                {
                    try { p.Kill(); } catch { }
                }
            }
        }
        catch { }
    }

    private void TryEnsureFirefoxTitleCustomization(FirefoxProfileInfo info, string profileDisplayName)
    {
        try
        {
            if (info == null) return;
            var path = info.Path ?? string.Empty;
            if (string.IsNullOrWhiteSpace(path)) return;

            string profileRoot;
            if (System.IO.Path.IsPathRooted(path))
            {
                profileRoot = path;
            }
            else
            {
                var baseDir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Mozilla", "Firefox");
                profileRoot = System.IO.Path.Combine(baseDir, path.Replace('/', System.IO.Path.DirectorySeparatorChar));
            }

            // 1) user.js: 启用 userChrome.css 支持
            var userJs = System.IO.Path.Combine(profileRoot, "user.js");
            Directory.CreateDirectory(profileRoot);
            var desiredPref = "user_pref(\"toolkit.legacyUserProfileCustomizations.stylesheets\", true);";
            if (File.Exists(userJs))
            {
                var lines = File.ReadAllLines(userJs).ToList();
                bool found = false;
                for (int i = 0; i < lines.Count; i++)
                {
                    if (lines[i].Contains("toolkit.legacyUserProfileCustomizations.stylesheets", StringComparison.OrdinalIgnoreCase))
                    {
                        lines[i] = desiredPref;
                        found = true;
                    }
                }
                if (!found) lines.Add(desiredPref);
                File.WriteAllLines(userJs, lines);
            }
            else
            {
                File.WriteAllText(userJs, desiredPref + "\n");
            }

            // 2) chrome/userChrome.css: 显示 PROFILE 名称横条
            var chromeDir = System.IO.Path.Combine(profileRoot, "chrome");
            Directory.CreateDirectory(chromeDir);
            var cssPath = System.IO.Path.Combine(chromeDir, "userChrome.css");
            var css = new string[]
            {
                "/* 在导航栏最上方显示 Profile 名称 */",
                "#navigator-toolbox::before {",
                $"    content: \"当前配置: {profileDisplayName}\";",
                "    display: block;",
                "    background-color: red;",
                "    color: white;",
                "    font-weight: bold;",
                "    text-align: center;",
                "    padding: 3px;",
                "    font-size: 14px;",
                "}"
            };
            File.WriteAllLines(cssPath, css);
        }
        catch { }
    }

    private void ConfigForm_Load(object? sender, EventArgs e)
    {
        if (IsInDesignMode()) return;
        LoadData();
    }

    private void Grid_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex >= 0 && _grid.Columns[e.ColumnIndex].Name == "colDir")
        {
            using var fbd = new FolderBrowserDialog();
            if (fbd.ShowDialog(this) == DialogResult.OK)
            {
                _grid.Rows[e.RowIndex].Cells["colDir"].Value = fbd.SelectedPath;
            }
        }
    }

    private void BtnBrowseHandle_Click(object? sender, EventArgs e)
    {
        BrowseHandle();
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        SaveAndClose();
    }

    private bool IsInDesignMode()
    {
        try
        {
            return System.ComponentModel.LicenseManager.UsageMode == System.ComponentModel.LicenseUsageMode.Designtime || System.Diagnostics.Process.GetCurrentProcess().ProcessName.Equals("devenv", StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
}
