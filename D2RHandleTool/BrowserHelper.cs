using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;

/// <summary>
/// 全新的浏览器辅助类 - 专注于 Firefox profile 管理
/// </summary>
internal static class BrowserHelper
{
    public static string? GetFirefoxExePath()
    {
        try
        {
            var candidates = new[]
            {
                Environment.ExpandEnvironmentVariables("%ProgramFiles%\\Mozilla Firefox\\firefox.exe"),
                Environment.ExpandEnvironmentVariables("%ProgramFiles(x86)%\\Mozilla Firefox\\firefox.exe")
            };
            return candidates.FirstOrDefault(File.Exists);
        }
        catch { return null; }
    }

    public static void KillFirefoxProcesses()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("firefox"))
            {
                try { if (!p.HasExited) p.Kill(); } catch { }
            }
        }
        catch { }
    }

    /// <summary>
    /// 使用 Firefox 原生命令行参数管理配置文件 - 最可靠的方法
    /// </summary>
    public static void EnsureFirefoxProfileAndSetDefault(string profileName)
    {
        try
        {
            var firefoxExe = GetFirefoxExePath();
            if (string.IsNullOrEmpty(firefoxExe) || !File.Exists(firefoxExe))
            {
                Console.WriteLine("Firefox 未找到，跳过配置文件设置");
                return;
            }

            Console.WriteLine($"开始设置 Firefox 配置文件: {profileName}");

            // 1. 完全关闭 Firefox
            KillFirefoxProcesses();
            WaitWhileFirefoxAlive(TimeSpan.FromSeconds(3));

            // 2. 使用 Firefox 原生命令创建配置文件（如果不存在）
            CreateProfileUsingFirefoxCommand(firefoxExe, profileName);

            // 3. 设置为默认配置文件（使用 Firefox 原生方法）
            SetAsDefaultProfileUsingFirefoxCommand(firefoxExe, profileName);

            // 4. 将 Firefox 设为系统默认浏览器（尽量无界面）
            SetFirefoxAsDefaultBrowser(firefoxExe);

            Console.WriteLine($"Firefox 配置文件 '{profileName}' 设置完成");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"设置 Firefox 配置文件时出错: {ex.Message}");
        }
    }

    private static string GetFirefoxProfilesIniPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "Mozilla", "Firefox", "profiles.ini");
    }

    private static string GetFirefoxProfilesRoot()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "Mozilla", "Firefox", "Profiles");
    }

    private static string GetFirefoxInstallsIniPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "Mozilla", "Firefox", "installs.ini");
    }

    private static bool FirefoxProfileExists(string profileName)
    {
        try
        {
            var path = GetFirefoxProfilesIniPath();
            if (!File.Exists(path)) return false;
            var lines = File.ReadAllLines(path);
            bool inProfile = false;
            string? currentName = null;
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.StartsWith("[Profile", StringComparison.OrdinalIgnoreCase))
                {
                    inProfile = true; currentName = null; continue;
                }
                if (line.StartsWith("[")) { inProfile = false; continue; }
                if (inProfile && line.StartsWith("Name=", StringComparison.OrdinalIgnoreCase))
                {
                    currentName = line.Substring(5).Trim();
                    if (string.Equals(currentName, profileName, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
        }
        catch { }
        return false;
    }

    private static string? GetFirefoxProfileRelativePath(string profileName)
    {
        try
        {
            var path = GetFirefoxProfilesIniPath();
            if (!File.Exists(path)) return null;
            bool inProfile = false; string? name = null; string? relPath = null; bool isRel = true;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.StartsWith("[Profile", StringComparison.OrdinalIgnoreCase))
                { inProfile = true; name = null; relPath = null; isRel = true; continue; }
                if (line.StartsWith("[")) { inProfile = false; continue; }
                if (!inProfile) continue;
                if (line.StartsWith("Name=", StringComparison.OrdinalIgnoreCase)) name = line.Substring(5).Trim();
                else if (line.StartsWith("IsRelative=", StringComparison.OrdinalIgnoreCase)) isRel = line.Substring(11).Trim() == "1";
                else if (line.StartsWith("Path=", StringComparison.OrdinalIgnoreCase)) relPath = line.Substring(5).Trim();
                if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(relPath))
                {
                    if (string.Equals(name, profileName, StringComparison.OrdinalIgnoreCase))
                    {
                        if (isRel) return relPath;
                        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                        var baseDir = Path.Combine(appData, "Mozilla", "Firefox");
                        if (relPath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
                            return relPath.Substring(baseDir.Length + 1).Replace('\\', '/');
                        return relPath;
                    }
                }
            }
        }
        catch { }
        return null;
    }

    private static bool ProfilesIniHasPath(string relativePath)
    {
        try
        {
            var path = GetFirefoxProfilesIniPath();
            if (!File.Exists(path)) return false;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.StartsWith("Path=", StringComparison.OrdinalIgnoreCase))
                {
                    var p = line.Substring(5).Trim();
                    if (string.Equals(p.Replace('\\','/'), relativePath, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
        }
        catch { }
        return false;
    }

    private static void SetFirefoxDefaultInstallProfile(string relativePath)
    {
        // 同时处理 installs.ini 和 profiles.ini 中的 Install 段
        var installsPath = GetFirefoxInstallsIniPath();
        var profilesPath = GetFirefoxProfilesIniPath();
        
        // 处理独立的 installs.ini 文件
        if (File.Exists(installsPath))
        {
            UpdateInstallsFile(installsPath, relativePath);
        }
        
        // 处理 profiles.ini 中的 Install 段（更重要）
        if (File.Exists(profilesPath))
        {
            UpdateProfilesInstallSections(profilesPath, relativePath);
        }
    }

    private static void UpdateInstallsFile(string installsPath, string relativePath)
    {
        var src = File.ReadAllLines(installsPath).ToList();
        var outLines = new List<string>();
        bool inInstall = false;
        var buffer = new List<string>();
        bool wroteDefault = false;
        bool wroteLocked = false;

        void Flush()
        {
            if (inInstall)
            {
                if (!wroteDefault) buffer.Add($"Default={relativePath}");
                if (!wroteLocked) buffer.Add("Locked=1");
                outLines.AddRange(buffer);
                buffer.Clear();
            }
            inInstall = false; wroteDefault = false; wroteLocked = false;
        }

        foreach (var raw in src.Concat(new[] { "[END]" }))
        {
            if (raw.TrimStart().StartsWith("["))
            {
                Flush();
                inInstall = raw.TrimStart().StartsWith("[Install", StringComparison.OrdinalIgnoreCase);
                buffer.Add(raw);
                continue;
            }

            if (!inInstall)
            {
                outLines.Add(raw);
                continue;
            }

            if (raw.TrimStart().StartsWith("Default=", StringComparison.OrdinalIgnoreCase))
            {
                buffer.Add($"Default={relativePath}");
                wroteDefault = true;
                continue;
            }
            if (raw.TrimStart().StartsWith("Locked=", StringComparison.OrdinalIgnoreCase))
            {
                buffer.Add("Locked=1");
                wroteLocked = true;
                continue;
            }
            buffer.Add(raw);
        }

        SafeWriteAllLines(installsPath, outLines);
    }

    private static void UpdateProfilesInstallSections(string profilesPath, string relativePath)
    {
        var src = File.ReadAllLines(profilesPath).ToList();
        var outLines = new List<string>();
        bool inInstall = false;
        bool inProfile = false;
        var buffer = new List<string>();
        bool wroteDefault = false;
        bool wroteLocked = false;

        void Flush()
        {
            if (inInstall)
            {
                if (!wroteDefault) buffer.Add($"Default={relativePath}");
                if (!wroteLocked) buffer.Add("Locked=1");
                outLines.AddRange(buffer);
                buffer.Clear();
            }
            else if (inProfile)
            {
                // 清理 Profile 段中的无效 Default 属性（只应该是 0 或 1）
                var cleanedBuffer = new List<string>();
                foreach (var line in buffer)
                {
                    var trimmed = line.TrimStart();
                    if (trimmed.StartsWith("Default=", StringComparison.OrdinalIgnoreCase))
                    {
                        var defaultValue = trimmed.Substring(8).Trim();
                        // 只保留有效的 Default 值（0 或 1）
                        if (defaultValue == "0" || defaultValue == "1")
                        {
                            cleanedBuffer.Add(line);
                        }
                        // 跳过无效的 Default 值（如 "Default=Profiles/..."）
                    }
                    else
                    {
                        cleanedBuffer.Add(line);
                    }
                }
                outLines.AddRange(cleanedBuffer);
                buffer.Clear();
            }
            inInstall = false; inProfile = false; wroteDefault = false; wroteLocked = false;
        }

        foreach (var raw in src.Concat(new[] { "[END]" }))
        {
            if (raw.TrimStart().StartsWith("["))
            {
                Flush();
                var sectionName = raw.TrimStart();
                inInstall = sectionName.StartsWith("[Install", StringComparison.OrdinalIgnoreCase);
                inProfile = sectionName.StartsWith("[Profile", StringComparison.OrdinalIgnoreCase);
                buffer.Add(raw);
                continue;
            }

            if (inInstall)
            {
                if (raw.TrimStart().StartsWith("Default=", StringComparison.OrdinalIgnoreCase))
                {
                    buffer.Add($"Default={relativePath}");
                    wroteDefault = true;
                    continue;
                }
                if (raw.TrimStart().StartsWith("Locked=", StringComparison.OrdinalIgnoreCase))
                {
                    buffer.Add("Locked=1");
                    wroteLocked = true;
                    continue;
                }
                buffer.Add(raw);
            }
            else
            {
                buffer.Add(raw);
            }
        }

        SafeWriteAllLines(profilesPath, outLines);
    }

    private static void SetProfilesIniDefault(string profileName, string relativePath)
    {
        var iniPath = GetFirefoxProfilesIniPath();
        if (!File.Exists(iniPath)) return;
        var src = File.ReadAllLines(iniPath).ToList();
        var outLines = new List<string>();
        bool inProfile = false;
        string currentName = string.Empty;
        string currentPath = string.Empty;
        bool seenDefault = false;
        bool seenPath = false;
        bool seenIsRel = false;
        var buffer = new List<string>();
        bool foundTarget = false;

        void Flush()
        {
            if (inProfile)
            {
                bool isTarget = string.Equals(currentName, profileName, StringComparison.OrdinalIgnoreCase)
                                || string.Equals(currentPath.Replace('\\','/'), relativePath, StringComparison.OrdinalIgnoreCase);
                if (isTarget)
                {
                    foundTarget = true;
                    if (!seenPath) buffer.Add($"Path={relativePath}");
                    if (!seenIsRel) buffer.Add("IsRelative=1");
                    if (!seenDefault) buffer.Add("Default=1");
                }
                else
                {
                    if (!seenDefault) buffer.Add("Default=0");
                }
                outLines.AddRange(buffer);
                buffer.Clear();
            }
            inProfile = false; currentName = string.Empty; currentPath = string.Empty; seenDefault = false; seenPath = false; seenIsRel = false;
        }

        foreach (var raw in src.Concat(new[] { "[END]" }))
        {
            var line = raw;
            if (line.TrimStart().StartsWith("["))
            {
                Flush();
                inProfile = line.TrimStart().StartsWith("[Profile", StringComparison.OrdinalIgnoreCase);
                buffer.Add(line);
                continue;
            }
            if (!inProfile)
            {
                outLines.Add(line);
                continue;
            }

            var trimmed = line.TrimStart();
            if (trimmed.StartsWith("Name=", StringComparison.OrdinalIgnoreCase)) currentName = trimmed.Substring(5).Trim();
            else if (trimmed.StartsWith("Path=", StringComparison.OrdinalIgnoreCase)) { currentPath = trimmed.Substring(5).Trim(); seenPath = true; }
            else if (trimmed.StartsWith("IsRelative=", StringComparison.OrdinalIgnoreCase)) { seenIsRel = true; }
            else if (trimmed.StartsWith("Default=", StringComparison.OrdinalIgnoreCase))
            {
                bool isTarget = string.Equals(currentName, profileName, StringComparison.OrdinalIgnoreCase)
                                || string.Equals(currentPath.Replace('\\','/'), relativePath, StringComparison.OrdinalIgnoreCase);
                buffer.Add(isTarget ? "Default=1" : "Default=0");
                seenDefault = true;
                continue;
            }
            buffer.Add(line);
        }

        if (!foundTarget)
        {
            outLines.Add("[ProfileAuto]");
            outLines.Add($"Name={profileName}");
            outLines.Add("IsRelative=1");
            outLines.Add($"Path={relativePath}");
            outLines.Add("Default=1");
        }

        SafeWriteAllLines(iniPath, outLines);
    }

    private static void EnsureStartWithLastProfile()
    {
        try
        {
            var iniPath = GetFirefoxProfilesIniPath();
            if (!File.Exists(iniPath)) return;
            var lines = File.ReadAllLines(iniPath).ToList();

            // 定位 [General] 段
            int idxGeneral = lines.FindIndex(l => l.Trim().Equals("[General]", StringComparison.OrdinalIgnoreCase));
            if (idxGeneral < 0)
            {
                // 若没有，直接追加，不改动其他内容
                lines.Add("[General]");
                lines.Add("StartWithLastProfile=1");
                SafeWriteAllLines(iniPath, lines);
                return;
            }

            // 查找 General 段范围
            int idxNext = lines.FindIndex(idxGeneral + 1, l => l.TrimStart().StartsWith("["));
            if (idxNext < 0) idxNext = lines.Count;

            int idxSetting = lines.FindIndex(idxGeneral + 1, idxNext - (idxGeneral + 1),
                l => l.TrimStart().StartsWith("StartWithLastProfile=", StringComparison.OrdinalIgnoreCase));

            if (idxSetting >= 0)
            {
                lines[idxSetting] = "StartWithLastProfile=1";
            }
            else
            {
                lines.Insert(idxGeneral + 1, "StartWithLastProfile=1");
            }

            SafeWriteAllLines(iniPath, lines);
        }
        catch { }
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        // 去掉空格，保持与配置校验一致
        name = new string(name.Where(ch => !char.IsWhiteSpace(ch)).ToArray());
        return name;
    }

    private static void ForceUpdateAllInstallSections(string relativePath)
    {
        var profilesPath = GetFirefoxProfilesIniPath();
        var installsPath = GetFirefoxInstallsIniPath();
        
        // 强制更新 profiles.ini 中的所有 Install 段
        if (File.Exists(profilesPath))
        {
            try
            {
                var lines = File.ReadAllLines(profilesPath).ToList();
                var updatedLines = new List<string>();
                bool inInstallSection = false;
                
                foreach (var line in lines)
                {
                    if (line.TrimStart().StartsWith("[Install", StringComparison.OrdinalIgnoreCase))
                    {
                        inInstallSection = true;
                        updatedLines.Add(line);
                    }
                    else if (line.TrimStart().StartsWith("[") && inInstallSection)
                    {
                        inInstallSection = false;
                        updatedLines.Add(line);
                    }
                    else if (inInstallSection && line.TrimStart().StartsWith("Default=", StringComparison.OrdinalIgnoreCase))
                    {
                        updatedLines.Add($"Default={relativePath}");
                    }
                    else
                    {
                        updatedLines.Add(line);
                    }
                }
                
                SafeWriteAllLines(profilesPath, updatedLines);
            }
            catch { }
        }
        
        // 强制更新 installs.ini 中的所有 Install 段
        if (File.Exists(installsPath))
        {
            try
            {
                var lines = File.ReadAllLines(installsPath).ToList();
                var updatedLines = new List<string>();
                bool inInstallSection = false;
                
                foreach (var line in lines)
                {
                    if (line.TrimStart().StartsWith("[", StringComparison.OrdinalIgnoreCase) && 
                        (line.Contains("Install") || line.Contains("install")))
                    {
                        inInstallSection = true;
                        updatedLines.Add(line);
                    }
                    else if (line.TrimStart().StartsWith("[") && inInstallSection)
                    {
                        inInstallSection = false;
                        updatedLines.Add(line);
                    }
                    else if (inInstallSection && line.TrimStart().StartsWith("Default=", StringComparison.OrdinalIgnoreCase))
                    {
                        updatedLines.Add($"Default={relativePath}");
                    }
                    else
                    {
                        updatedLines.Add(line);
                    }
                }
                
                SafeWriteAllLines(installsPath, updatedLines);
            }
            catch { }
        }
    }

    private static void SafeWriteAllLines(string path, IEnumerable<string> lines)
    {
        var tmp = path + ".tmp";
        File.WriteAllLines(tmp, lines);
        File.Copy(tmp, path, overwrite: true);
        File.Delete(tmp);
    }

    private static void WaitWhileFirefoxAlive(TimeSpan timeout)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (Process.GetProcessesByName("firefox").Length == 0) break;
            System.Threading.Thread.Sleep(200);
        }
    }

    /// <summary>
    /// 新的简化方法：创建或确保配置文件存在
    /// </summary>
    private static bool CreateOrEnsureProfile(string profileName)
    {
        try
        {
            var exe = GetFirefoxExePath();
            if (string.IsNullOrEmpty(exe)) return false;

            var sanitizedName = SanitizeFileName(profileName);
            var profilesRoot = GetFirefoxProfilesRoot();
            var profileDir = Path.Combine(profilesRoot, sanitizedName);

            // 确保配置文件目录存在
            Directory.CreateDirectory(profileDir);
            
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 强制设置指定配置文件为默认 - 简化版本
    /// </summary>
    private static void ForceSetAsDefaultProfile(string profileName)
    {
        var sanitizedName = SanitizeFileName(profileName);
        var profilesIniPath = GetFirefoxProfilesIniPath();
        var installsIniPath = GetFirefoxInstallsIniPath();
        
        // 备份现有配置
        BackupExistingConfigs();
        
        // 创建新的简化配置文件
        CreateSimpleProfilesIni(profileName, sanitizedName);
        
        // 删除可能导致冲突的 installs.ini
        try
        {
            if (File.Exists(installsIniPath))
            {
                File.Delete(installsIniPath);
            }
        }
        catch { }
    }

    private static void BackupExistingConfigs()
    {
        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var firefoxDataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), 
            "Mozilla", "Firefox");
        var backupDir = Path.Combine(firefoxDataPath, $"backup_{timestamp}");
        
        try
        {
            Directory.CreateDirectory(backupDir);
            
            var profilesIni = GetFirefoxProfilesIniPath();
            var installsIni = GetFirefoxInstallsIniPath();
            
            if (File.Exists(profilesIni))
            {
                File.Copy(profilesIni, Path.Combine(backupDir, "profiles.ini"));
            }
            
            if (File.Exists(installsIni))
            {
                File.Copy(installsIni, Path.Combine(backupDir, "installs.ini"));
            }
        }
        catch { }
    }

    private static void CreateSimpleProfilesIni(string profileName, string sanitizedName)
    {
        var profilesIniPath = GetFirefoxProfilesIniPath();
        var relPath = $"Profiles/{sanitizedName}";
        
        var content = new[]
        {
            "[Profile0]",
            $"Name={profileName}",
            "IsRelative=1",
            $"Path={relPath}",
            "Default=1",
            "",
            "[General]",
            "StartWithLastProfile=1",
            "Version=2"
        };
        
        File.WriteAllLines(profilesIniPath, content);
    }

    /// <summary>
    /// 使用 Firefox 原生 -CreateProfile 命令创建配置文件
    /// </summary>
    private static void CreateProfileUsingFirefoxCommand(string firefoxExe, string profileName)
    {
        try
        {
            Console.WriteLine($"检查配置文件 '{profileName}' 是否存在...");
            
            // 先检查配置文件是否已存在
            if (IsProfileExists(profileName))
            {
                Console.WriteLine($"配置文件 '{profileName}' 已存在，跳过创建");
                return;
            }

            Console.WriteLine($"创建新的配置文件: {profileName}");

            // 使用 Firefox 原生命令创建配置文件
            var createProcess = new ProcessStartInfo
            {
                FileName = firefoxExe,
                Arguments = $"-CreateProfile \"{profileName}\" -headless",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using (var process = Process.Start(createProcess))
            {
                if (process != null)
                {
                    process.WaitForExit(10000); // 等待最多 10 秒
                    Console.WriteLine($"创建配置文件命令执行完成，退出代码: {process.ExitCode}");
                }
            }

            // 等待配置文件创建完成
            System.Threading.Thread.Sleep(1000);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"创建配置文件时出错: {ex.Message}");
        }
    }

    /// <summary>
    /// 使用 Firefox 的 ProfileManager 设置默认配置文件
    /// </summary>
    private static void SetAsDefaultProfileUsingFirefoxCommand(string firefoxExe, string profileName)
    {
        try
        {
            Console.WriteLine($"设置 '{profileName}' 为默认配置文件...");

            // 方法1: 使用 -P 参数启动指定配置文件，让 Firefox 记住这个选择
            var setDefaultProcess = new ProcessStartInfo
            {
                FileName = firefoxExe,
                Arguments = $"-P \"{profileName}\" -new-instance -headless -no-remote",
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using (var process = Process.Start(setDefaultProcess))
            {
                if (process != null)
                {
                    // 让 Firefox 启动并记住配置文件选择
                    System.Threading.Thread.Sleep(3000);
                    
                    // 关闭这个 Firefox 实例
                    if (!process.HasExited)
                    {
                        process.CloseMainWindow();
                        process.WaitForExit(5000);
                        if (!process.HasExited)
                        {
                            process.Kill();
                        }
                    }
                }
            }

            // 方法2: 修改 profiles.ini 让指定配置文件成为默认
            UpdateProfilesIniForDefault(profileName);

            Console.WriteLine($"默认配置文件设置完成");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"设置默认配置文件时出错: {ex.Message}");
        }
    }

    /// <summary>
    /// 检查指定的配置文件是否已存在
    /// </summary>
    private static bool IsProfileExists(string profileName)
    {
        try
        {
            var profilesIniPath = GetFirefoxProfilesIniPath();
            if (!File.Exists(profilesIniPath))
            {
                return false;
            }

            var content = File.ReadAllText(profilesIniPath);
            return content.Contains($"Name={profileName}");
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 更新 profiles.ini 设置指定配置文件为默认
    /// </summary>
    private static void UpdateProfilesIniForDefault(string profileName)
    {
        try
        {
            var profilesIniPath = GetFirefoxProfilesIniPath();
            if (!File.Exists(profilesIniPath))
            {
                Console.WriteLine("profiles.ini 文件不存在，无法设置默认配置文件");
                return;
            }

            var lines = File.ReadAllLines(profilesIniPath).ToList();
            var updatedLines = new List<string>();
            bool inTargetProfile = false;
            bool inOtherProfile = false;
            string currentProfileName = "";

            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();

                if (trimmedLine.StartsWith("[Profile"))
                {
                    inTargetProfile = false;
                    inOtherProfile = false;
                    currentProfileName = "";
                    updatedLines.Add(line);
                }
                else if (trimmedLine.StartsWith("Name="))
                {
                    currentProfileName = trimmedLine.Substring(5).Trim();
                    inTargetProfile = currentProfileName.Equals(profileName, StringComparison.OrdinalIgnoreCase);
                    inOtherProfile = !inTargetProfile;
                    updatedLines.Add(line);
                }
                else if (trimmedLine.StartsWith("Default="))
                {
                    if (inTargetProfile)
                    {
                        updatedLines.Add("Default=1");
                    }
                    else if (inOtherProfile)
                    {
                        updatedLines.Add("Default=0");
                    }
                    else
                    {
                        updatedLines.Add(line);
                    }
                }
                else
                {
                    updatedLines.Add(line);
                }
            }

            File.WriteAllLines(profilesIniPath, updatedLines);
            Console.WriteLine("profiles.ini 更新完成");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"更新 profiles.ini 时出错: {ex.Message}");
        }
    }

    /// <summary>
    /// 启动 Firefox 并强制使用指定配置文件
    /// </summary>
    public static void LaunchFirefoxWithProfile(string profileName)
    {
        try
        {
            var firefoxExe = GetFirefoxExePath();
            if (string.IsNullOrEmpty(firefoxExe) || !File.Exists(firefoxExe))
            {
                Console.WriteLine("Firefox 未找到，无法启动");
                return;
            }

            Console.WriteLine($"启动 Firefox 使用配置文件: {profileName}");

            var startInfo = new ProcessStartInfo
            {
                FileName = firefoxExe,
                Arguments = $"-P \"{profileName}\"",
                UseShellExecute = true
            };

            Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"启动 Firefox 时出错: {ex.Message}");
        }
    }

    /// <summary>
    /// 将 Firefox 设为系统默认浏览器（尽量使用无界面模式）。
    /// </summary>
    public static void SetFirefoxAsDefaultBrowser(string firefoxExe)
    {
        try
        {
            if (string.IsNullOrEmpty(firefoxExe) || !File.Exists(firefoxExe))
            {
                Console.WriteLine("未找到 Firefox 可执行文件，无法设为默认浏览器");
                return;
            }

            var psi = new ProcessStartInfo
            {
                FileName = firefoxExe,
                Arguments = "-setDefaultBrowser -headless",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using (var p = Process.Start(psi))
            {
                if (p != null)
                {
                    p.WaitForExit(10000);
                    Console.WriteLine($"设默认浏览器命令退出代码: {p.ExitCode}");
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"设为默认浏览器时出错: {ex.Message}");
        }
    }
}


