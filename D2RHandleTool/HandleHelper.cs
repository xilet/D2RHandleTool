using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

internal static class HandleHelper
{
    public static string HandleExePath(AppConfig cfg)
    {
        if (!string.IsNullOrWhiteSpace(cfg.HandleExePath) && File.Exists(cfg.HandleExePath))
            return cfg.HandleExePath!;
        var local = Path.Combine(AppContext.BaseDirectory, "handle64.exe");
        return local;
    }

    public static bool IsDetectionPresent(Process process, AppConfig cfg)
    {
        try
        {
            var handleExe = HandleExePath(cfg);
            var procNameQuoted = '"' + process.ProcessName + ".exe" + '"';
            var listArgs = $"-a -p {procNameQuoted} Instances";
            var list = ExecAndRead(handleExe, listArgs);
            if (string.IsNullOrWhiteSpace(list)) return false;

            var lines = list.Replace('\r', ' ').Split('\n');
            string? targetLine = lines.FirstOrDefault(x =>
                x.Contains("D2R", StringComparison.OrdinalIgnoreCase) ||
                x.Contains("DiabloII Check For Other Instances", StringComparison.OrdinalIgnoreCase));
            return !string.IsNullOrEmpty(targetLine);
        }
        catch { return false; }
    }

    public static bool CloseMultiProcessHandle(Process process, AppConfig cfg)
    {
        try
        {
            var handleExe = HandleExePath(cfg);
            var procNameQuoted = '"' + process.ProcessName + ".exe" + '"';
            var listArgs = $"-a -p {procNameQuoted} Instances";
            var list = ExecAndRead(handleExe, listArgs);
            if (string.IsNullOrWhiteSpace(list)) return true; // 视为未检测到

            var lines = list.Replace('\r', ' ').Split('\n');
            string? targetLine = lines.FirstOrDefault(x =>
                x.Contains("D2R", StringComparison.OrdinalIgnoreCase) ||
                x.Contains("DiabloII Check For Other Instances", StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrEmpty(targetLine)) return true; // 未检测到即关闭

            var parts = targetLine.Split(new string[] { ": " }, StringSplitOptions.None);
            if (parts.Length < 3) return false;

            string handleStr = parts[2];
            if (handleStr.Length >= 8) handleStr = handleStr[^8..];
            handleStr = handleStr.Trim();
            if (string.IsNullOrWhiteSpace(handleStr)) return false;

            var closeArgs = $"-c {handleStr} -p \"{process.Id}\" -y";
            ExecAndRead(handleExe, closeArgs);

            // 再次检查
            var list2 = ExecAndRead(handleExe, listArgs) ?? string.Empty;
            var present = list2.Replace('\r', ' ').Split('\n').Any(x =>
                x.Contains("D2R", StringComparison.OrdinalIgnoreCase) ||
                x.Contains("DiabloII Check For Other Instances", StringComparison.OrdinalIgnoreCase));
            return !present;
        }
        catch { return false; }
    }

    private static string? ExecAndRead(string fileName, string arguments)
    {
        using var p = new Process();
        p.StartInfo.FileName = fileName;
        p.StartInfo.Arguments = arguments;
        p.StartInfo.UseShellExecute = false;
        p.StartInfo.RedirectStandardOutput = true;
        p.StartInfo.CreateNoWindow = true;
        p.Start();
        var output = p.StandardOutput.ReadToEnd();
        p.WaitForExit(5000);
        return output;
    }
}


