using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;

internal static class ProcessHelpers
{
    public static IEnumerable<Process> GetD2RProcessesForDir(string dir)
    {
        dir = NormalizeDir(dir);
        foreach (var p in Process.GetProcessesByName("D2R"))
        {
            bool match = false;
            try
            {
                if (p.HasExited) continue;
                var path = p.MainModule?.FileName;
                if (string.IsNullOrEmpty(path)) continue;
                var pDir = NormalizeDir(Path.GetDirectoryName(path) ?? "");
                match = string.Equals(pDir, dir, StringComparison.OrdinalIgnoreCase);
            }
            catch { }
            if (match)
                yield return p;
        }
    }

    public static bool IsDirRunning(string dir)
    {
        return GetD2RProcessesForDir(dir).Any();
    }

    public static void KillBattleNetRelated()
    {
        var names = new[] { "Battle.net Launcher", "Battle.net", "Diablo II Resurrected Launcher" };
        foreach (var name in names)
        {
            try
            {
                foreach (var p in Process.GetProcessesByName(name))
                {
                    try { if (!p.HasExited) p.Kill(); } catch { }
                }
            }
            catch { }
        }
    }

    public static void KillAllD2R()
    {
        foreach (var p in Process.GetProcessesByName("D2R"))
        {
            try { if (!p.HasExited) p.Kill(); } catch { }
        }
    }

    public static void StartLauncherUnelevated(string workingDir)
    {
        var exe = Path.Combine(workingDir, "Diablo II Resurrected Launcher.exe");
        if (!File.Exists(exe))
            throw new FileNotFoundException("未找到 Diablo II Resurrected Launcher.exe", exe);

        // 通过 Shell.Application 的 ShellExecute 在资源管理器上下文中启动（非提权）
        var shellType = Type.GetTypeFromProgID("Shell.Application")!;
        object shell = Activator.CreateInstance(shellType)!;
        try
        {
            shellType.InvokeMember(
                "ShellExecute",
                BindingFlags.InvokeMethod,
                binder: null,
                target: shell,
                args: new object?[] { exe, null, workingDir, "open", 1 }
            );
        }
        finally
        {
            try { (shell as IDisposable)?.Dispose(); } catch { }
        }
    }

    public static string NormalizeDir(string dir)
    {
        return Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }
}


