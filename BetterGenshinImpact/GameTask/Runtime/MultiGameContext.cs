using System;
using System.IO;
using System.Text.Json;

namespace BetterGenshinImpact.GameTask.Runtime;

/// <summary>
/// 当前目标游戏的持久化选择。值对应 Games/&lt;id&gt;/adapter.json 或 User/Games/&lt;id&gt;/adapter.json 的 id，
/// 不再为每款游戏修改枚举。
/// </summary>
public static class MultiGameContext
{
    public const string DefaultGameId = "genshin";

    private sealed class PersistedSettings
    {
        public string ActiveGame { get; set; } = DefaultGameId;
    }

    private static readonly object Sync = new();
    private static string? _activeGameId;

    /// <summary>测试时可指定临时配置文件，避免改动真实 User 目录。</summary>
    internal static string? ConfigPathOverride { get; set; }

    private static string ConfigPath => ConfigPathOverride
        ?? Path.Combine(Core.Config.Global.StartUpPath, "User", "multigame.json");

    public static string ActiveGameId
    {
        get
        {
            lock (Sync)
            {
                _activeGameId ??= Load();
                return _activeGameId;
            }
        }
    }

    /// <summary>把旧版枚举值/常见别名统一成适配器 id。</summary>
    public static string NormalizeId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return DefaultGameId;
        }

        return id.Trim().ToLowerInvariant() switch
        {
            "genshin" or "原神" => "genshin",
            "starrail" or "star-rail" or "star_rail" or "星穹铁道" or "崩坏：星穹铁道" => "star-rail",
            "arknights" or "明日方舟" => "arknights",
            var other => other,
        };
    }

    /// <summary>切换目标游戏。已有运行环境时应由调用方先停止运行环境。</summary>
    public static void Select(string gameId)
    {
        var normalized = NormalizeId(gameId);
        lock (Sync)
        {
            if (string.Equals(_activeGameId, normalized, StringComparison.OrdinalIgnoreCase) &&
                File.Exists(ConfigPath))
            {
                return;
            }

            _activeGameId = normalized;
            try
            {
                var directory = Path.GetDirectoryName(ConfigPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(ConfigPath,
                    JsonSerializer.Serialize(new PersistedSettings { ActiveGame = normalized },
                        new JsonSerializerOptions { WriteIndented = true }));
            }
            catch
            {
                // 选择只影响下一次绑定；持久化失败不应中断当前操作。
            }
        }
    }

    /// <summary>游戏运行环境的载体是否仍走原神适配逻辑（Win32 窗口或网页版）。</summary>
    public static bool IsGenshinRuntime(GameRuntimeKind kind) =>
        kind is GameRuntimeKind.Win32Window or GameRuntimeKind.WebPage;

    private static string Load()
    {
        try
        {
            if (!File.Exists(ConfigPath))
            {
                return DefaultGameId;
            }

            var settings = JsonSerializer.Deserialize<PersistedSettings>(File.ReadAllText(ConfigPath));
            return NormalizeId(settings?.ActiveGame);
        }
        catch
        {
            return DefaultGameId;
        }
    }
}
