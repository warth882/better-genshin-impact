using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace BetterGenshinImpact.GameTask.Runtime;

/// <summary>
/// 当前由 BetterGI 多游戏模式接管的游戏。
/// 原神保持原有行为；其余游戏的运行环境由各自的 IGameRuntimeProvider 提供。
/// </summary>
public enum SupportedGame
{
    Genshin,
    StarRail,
    Arknights,
}

/// <summary>
/// 多游戏模式的最小持久化配置。配置保存在启动目录的 User/multigame.json 中，
/// 这样未接入 UI 的后续游戏也能沿用同一选择。
/// </summary>
public static class MultiGameContext
{
    private sealed class PersistedSettings
    {
        public string ActiveGame { get; set; } = nameof(SupportedGame.Genshin);
    }

    private static readonly object Sync = new();
    private static SupportedGame? _activeGame;

    /// <summary>测试时可指定临时配置文件，避免改动真实 User 目录。</summary>
    internal static string? ConfigPathOverride { get; set; }

    private static string ConfigPath => ConfigPathOverride
        ?? Path.Combine(Core.Config.Global.StartUpPath, "User", "multigame.json");

    public static SupportedGame ActiveGame
    {
        get
        {
            lock (Sync)
            {
                _activeGame ??= Load();
                return _activeGame.Value;
            }
        }
    }

    public static bool IsGenshin => ActiveGame == SupportedGame.Genshin;

    public static bool IsStarRail => ActiveGame == SupportedGame.StarRail;

    public static string DisplayName(SupportedGame game) => game switch
    {
        SupportedGame.Genshin => "原神",
        SupportedGame.StarRail => "崩坏：星穹铁道",
        SupportedGame.Arknights => "明日方舟",
        _ => game.ToString(),
    };

    public static SupportedGame ParseDisplayName(string? name) => name switch
    {
        "崩坏：星穹铁道" or "星穹铁道" or "StarRail" => SupportedGame.StarRail,
        "明日方舟" or "Arknights" => SupportedGame.Arknights,
        _ => SupportedGame.Genshin,
    };

    /// <summary>切换目标游戏。已有运行环境时应由调用方先停止运行环境。</summary>
    public static void Select(SupportedGame game)
    {
        lock (Sync)
        {
            if (_activeGame == game && File.Exists(ConfigPath))
            {
                return;
            }

            _activeGame = game;
            try
            {
                var directory = Path.GetDirectoryName(ConfigPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(ConfigPath,
                    JsonSerializer.Serialize(new PersistedSettings { ActiveGame = game.ToString() },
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

    private static SupportedGame Load()
    {
        try
        {
            if (!File.Exists(ConfigPath))
            {
                return SupportedGame.Genshin;
            }

            var settings = JsonSerializer.Deserialize<PersistedSettings>(File.ReadAllText(ConfigPath));
            return Enum.TryParse<SupportedGame>(settings?.ActiveGame, true, out var game)
                ? game
                : SupportedGame.Genshin;
        }
        catch
        {
            return SupportedGame.Genshin;
        }
    }

    /// <summary>供单元测试清理缓存。</summary>
    internal static void ResetForTests()
    {
        lock (Sync)
        {
            _activeGame = null;
        }
    }
}
