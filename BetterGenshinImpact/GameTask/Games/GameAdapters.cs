using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace BetterGenshinImpact.GameTask.Games;

/// <summary>
/// 一个游戏的适配声明。内置适配器在启动目录 Games/&lt;id&gt;/adapter.json，
/// 用户自定义适配器在 User/Games/&lt;id&gt;/adapter.json，不需要重新编译。
/// </summary>
public sealed class GameAdapterManifest
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Version { get; set; } = "0.1.0";

    /// <summary>
    /// genshin-win32：原神原有运行环境；
    /// win32-profile：通用 PC 窗口运行环境，按本清单的 window/limits 查找与验证；
    /// arknights-adb：已预留，ADB 后端接入前不可用。
    /// </summary>
    public string Runtime { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;
    public GameWindowSpec Window { get; set; } = new();
    public GameLimits Limits { get; set; } = new();
    public string? PreferredCaptureMode { get; set; }
    public string ScriptsDir { get; set; } = "scripts";
    public string ModelsDir { get; set; } = "models";
    public GameUiSpec Ui { get; set; } = new();
    public string? Notes { get; set; }
}

public sealed class GameWindowSpec
{
    /// <summary>Process.GetProcessesByName 使用的进程名（不带 .exe）。</summary>
    public List<string> ProcessNames { get; set; } = [];

    /// <summary>可选：窗口标题必须包含其中任意一项；为空表示只按进程名匹配。</summary>
    public List<string> TitleContains { get; set; } = [];
}

public sealed class GameLimits
{
    public int MinWidth { get; set; } = 1280;
    public int MinHeight { get; set; } = 720;
    public int RecommendedWidth { get; set; } = 1920;
    public int RecommendedHeight { get; set; } = 1080;
}

public sealed class GameUiSpec
{
    public string? Hint { get; set; }
}

public sealed class GameAdapter
{
    public GameAdapter(GameAdapterManifest manifest, string folderPath)
    {
        Manifest = manifest;
        FolderPath = folderPath;
    }

    public GameAdapterManifest Manifest { get; }
    public string FolderPath { get; }
    public string Id => Manifest.Id;
    public string DisplayName => Manifest.DisplayName;
    public string Runtime => Manifest.Runtime;
    public bool Enabled => Manifest.Enabled;

    public bool IsRuntimeAvailable => GameAdapterRegistry.IsRuntimeAvailable(Runtime);

    public string ScriptsPath => Path.GetFullPath(Path.Combine(FolderPath, Manifest.ScriptsDir));
    public string ModelsPath => Path.GetFullPath(Path.Combine(FolderPath, Manifest.ModelsDir));
    public string Hint => string.IsNullOrWhiteSpace(Manifest.Ui.Hint)
        ? $"当前目标：{DisplayName}。"
        : Manifest.Ui.Hint!;
}

/// <summary>
/// 游戏适配器注册表。按目录约定发现 adapter.json，核心代码不再写死游戏列表。
/// 同一个 Id 以内置 Games 目录优先，用户目录不覆盖内置项。
/// </summary>
public sealed class GameAdapterRegistry
{
    public const string RuntimeGenshinWin32 = "genshin-win32";
    public const string RuntimeWin32Profile = "win32-profile";
    public const string RuntimeArknightsAdb = "arknights-adb";

    private static readonly Lazy<GameAdapterRegistry> LazyInstance = new(LoadDefault,
        LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly object _sync = new();
    private List<GameAdapter> _adapters;
    private Dictionary<string, GameAdapter> _byId;

    public GameAdapterRegistry(IEnumerable<GameAdapter> adapters)
    {
        _adapters = adapters.ToList();
        _byId = new Dictionary<string, GameAdapter>(StringComparer.OrdinalIgnoreCase);
        foreach (var adapter in _adapters)
        {
            _byId.TryAdd(adapter.Id, adapter);
        }
    }

    public static GameAdapterRegistry Instance => LazyInstance.Value;

    public IReadOnlyList<GameAdapter> Adapters
    {
        get
        {
            lock (_sync)
            {
                return _adapters.ToList();
            }
        }
    }

    /// <summary>首页可选的游戏：启用且当前版本有对应运行环境。</summary>
    public IReadOnlyList<GameAdapter> Available =>
        Adapters.Where(a => a.Enabled && a.IsRuntimeAvailable).ToList();

    public static bool IsRuntimeAvailable(string? runtime) =>
        runtime is RuntimeGenshinWin32 or RuntimeWin32Profile;

    public GameAdapter? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        lock (_sync)
        {
            return _byId.GetValueOrDefault(id);
        }
    }

    public GameAdapter? FindAvailable(string? id)
    {
        var adapter = Find(id);
        return adapter is { Enabled: true, IsRuntimeAvailable: true } ? adapter : null;
    }

    public GameAdapter? FindByDisplayName(string? displayName) =>
        Adapters.FirstOrDefault(a => a.Enabled && a.IsRuntimeAvailable &&
                                     string.Equals(a.DisplayName, displayName, StringComparison.OrdinalIgnoreCase));

    /// <summary>重新扫描内置 Games/ 与 User/Games/，供首页刷新和新增适配器后立即生效。</summary>
    public void Reload()
    {
        var fresh = LoadFromDirectories(GetDefaultRoots());
        lock (_sync)
        {
            _adapters = fresh._adapters;
            _byId = fresh._byId;
        }
    }

    /// <summary>
    /// 在首页“添加游戏”表单中创建一个通用 Win32 适配器（User/Games/&lt;id&gt;/adapter.json）。
    /// 不覆盖已有适配器；id 冲突时自动追加 -2、-3 等后缀。
    /// </summary>
    public GameAdapter AddUserWin32Adapter(string displayName, string processName)
    {
        var adapter = UserGameAdapterWriter.Create(
            Path.Combine(Core.Config.Global.StartUpPath, "User", "Games"),
            displayName,
            processName,
            Adapters.Select(a => a.Id));
        Reload();
        return adapter;
    }

    private static GameAdapterRegistry LoadDefault()
    {
        return LoadFromDirectories(GetDefaultRoots());
    }

    private static string[] GetDefaultRoots() =>
    [
        Path.Combine(Core.Config.Global.StartUpPath, "Games"),
        Path.Combine(Core.Config.Global.StartUpPath, "User", "Games"),
    ];

    /// <summary>
    /// 从若干游戏根目录加载（每个子目录里应有 adapter.json）。坏清单会被跳过而不是影响应用启动。
    /// </summary>
    public static GameAdapterRegistry LoadFromDirectories(params string[] roots)
    {
        var adapters = new List<GameAdapter>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                continue;
            }

            foreach (var folder in Directory.GetDirectories(root).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var adapter = TryLoadAdapter(folder);
                if (adapter is null || !ids.Add(adapter.Id))
                {
                    continue;
                }

                adapters.Add(adapter);
            }
        }

        return new GameAdapterRegistry(adapters);
    }

    private static GameAdapter? TryLoadAdapter(string folder)
    {
        var manifestPath = Path.Combine(folder, "adapter.json");
        if (!File.Exists(manifestPath))
        {
            return null;
        }

        try
        {
            var manifest = JsonSerializer.Deserialize<GameAdapterManifest>(
                File.ReadAllText(manifestPath),
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    ReadCommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true,
                });
            if (manifest is null || string.IsNullOrWhiteSpace(manifest.Id) ||
                string.IsNullOrWhiteSpace(manifest.DisplayName) || string.IsNullOrWhiteSpace(manifest.Runtime))
            {
                return null;
            }

            if (manifest.Runtime == RuntimeWin32Profile &&
                (manifest.Window.ProcessNames.Count == 0 ||
                 manifest.Window.ProcessNames.Any(string.IsNullOrWhiteSpace)))
            {
                return null;
            }

            manifest.Id = manifest.Id.Trim();
            manifest.DisplayName = manifest.DisplayName.Trim();
            return new GameAdapter(manifest, Path.GetFullPath(folder));
        }
        catch (Exception)
        {
            return null;
        }
    }
}
