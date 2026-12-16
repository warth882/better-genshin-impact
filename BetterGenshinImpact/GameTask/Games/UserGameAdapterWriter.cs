using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BetterGenshinImpact.GameTask.Games;

/// <summary>
/// 把首页“添加游戏”表单的输入写入 User/Games/&lt;id&gt;/adapter.json。
/// 仅支持通用的 PC 窗口运行环境；不触碰已有适配器目录。
/// </summary>
public static class UserGameAdapterWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
    };

    public static GameAdapter Create(string userGamesRoot, string? displayName, string? processName,
        IEnumerable<string>? reservedIds = null)
    {
        displayName = (displayName ?? string.Empty).Trim();
        processName = (processName ?? string.Empty).Trim().Trim('"');
        if (processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            processName = processName[..^4].Trim();
        }

        if (string.IsNullOrWhiteSpace(displayName))
        {
            throw new ArgumentException("请填写游戏名称。");
        }

        if (displayName.Length > 60)
        {
            throw new ArgumentException("游戏名称过长，请控制在 60 个字符以内。");
        }

        if (string.IsNullOrWhiteSpace(processName) ||
            processName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            processName.IndexOfAny(['\\', '/']) >= 0 ||
            processName.Length > 100)
        {
            throw new ArgumentException("进程名无效。请打开任务管理器 → 详细信息，填写游戏的进程名（例如 StarRail，不要带 .exe 或路径）。");
        }

        var idBase = BuildId(processName);
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var reservedId in reservedIds ?? Enumerable.Empty<string>())
        {
            reserved.Add(reservedId);
        }
        if (Directory.Exists(userGamesRoot))
        {
            foreach (var existing in Directory.GetDirectories(userGamesRoot))
            {
                reserved.Add(Path.GetFileName(existing));
            }
        }
        var id = idBase;
        for (var suffix = 2; reserved.Contains(id) || Directory.Exists(Path.Combine(userGamesRoot, id)); suffix++)
        {
            id = $"{idBase}-{suffix}";
        }

        var folder = Path.Combine(userGamesRoot, id);
        var manifest = new GameAdapterManifest
        {
            Id = id,
            DisplayName = displayName,
            Version = "0.1.0",
            Runtime = GameAdapterRegistry.RuntimeWin32Profile,
            Enabled = true,
            Window = new GameWindowSpec { ProcessNames = [processName], TitleContains = [] },
            Limits = new GameLimits(),
            PreferredCaptureMode = string.Empty,
            ScriptsDir = "scripts",
            ModelsDir = "models",
            Ui = new GameUiSpec
            {
                Hint = $"当前目标：{displayName}。请先启动游戏并停在主界面，再点击下方“启动”；游戏分辨率建议 1920×1080、无边框或窗口模式。",
            },
        };

        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(Path.Combine(folder, manifest.ScriptsDir));
        Directory.CreateDirectory(Path.Combine(folder, manifest.ModelsDir));
        var jsonPath = Path.Combine(folder, "adapter.json");
        var json = JsonSerializer.Serialize(manifest, JsonOptions);
        File.WriteAllText(jsonPath, json, new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(folder, "README.txt"),
            $"此文件夹由 BetterGI 首页“添加游戏”创建。\r\n" +
            $"游戏名称：{displayName}\r\n进程名：{processName}\r\n" +
            $"脚本放 scripts\\，模型放 models\\。\r\n" +
            "如需修改进程名或其它高级项，可编辑 adapter.json 后重启 BetterGI。\r\n",
            new UTF8Encoding(true));
        File.WriteAllText(Path.Combine(folder, manifest.ScriptsDir, "README.txt"),
            "把该游戏的 BetterGI JS 脚本（manifest.json + main.js）放在这里。\r\n", new UTF8Encoding(true));
        File.WriteAllText(Path.Combine(folder, manifest.ModelsDir, "README.txt"),
            "把该游戏的 YOLO ONNX 模型放在这里。\r\n", new UTF8Encoding(true));

        return new GameAdapter(manifest, Path.GetFullPath(folder));
    }

    private static string BuildId(string processName)
    {
        var builder = new StringBuilder();
        foreach (var ch in processName.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch) && ch < 128)
            {
                builder.Append(ch);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        var id = builder.ToString().Trim('-');
        if (id.Length > 40)
        {
            id = id[..40].TrimEnd('-');
        }

        return string.IsNullOrEmpty(id) ? "game" : id;
    }
}
