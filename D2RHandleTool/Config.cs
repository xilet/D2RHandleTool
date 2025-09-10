using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

public sealed class AppConfig
{
    // 新模型：每个目录可配置自定义标题
    public List<GameEntry> Games { get; set; } = new List<GameEntry>();

    // 向后兼容旧字段：仅目录列表
    public List<string>? GameDirectories { get; set; }

    public string? HandleExePath { get; set; }

    public static string GetConfigPath()
    {
        var exeDir = AppContext.BaseDirectory;
        return Path.Combine(exeDir, "config.json");
    }

    public static AppConfig LoadOrCreate()
    {
        var path = GetConfigPath();
        if (!File.Exists(path))
        {
            var cfg = new AppConfig();
            File.WriteAllText(path, JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }));
            return cfg;
        }
        try
        {
            var json = File.ReadAllText(path);
            var cfg = JsonSerializer.Deserialize<AppConfig>(json, new JsonSerializerOptions
            {
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            }) ?? new AppConfig();

            if ((cfg.Games == null || cfg.Games.Count == 0) && cfg.GameDirectories != null && cfg.GameDirectories.Count > 0)
            {
                cfg.Games = cfg.GameDirectories
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Select(s => new GameEntry { Directory = s.Trim() })
                    .ToList();
            }
            cfg.Games ??= new List<GameEntry>();
            return cfg;
        }
        catch
        {
            return new AppConfig();
        }
    }
}

public sealed class GameEntry
{
    public string Directory { get; set; } = string.Empty;
    public string? CustomTitle { get; set; }
    public FirefoxProfileInfo? FirefoxProfile { get; set; }
}


public sealed class FirefoxProfileInfo
{
    public string SectionName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
}


