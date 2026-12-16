using BetterGenshinImpact.GameTask.Games;
using BetterGenshinImpact.GameTask.Runtime;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace BetterGenshinImpact.UnitTest.GameTaskTests;

public class MultiGameTests
{
    [Theory]
    [InlineData("原神", "genshin")]
    [InlineData("genshin", "genshin")]
    [InlineData("崩坏：星穹铁道", "star-rail")]
    [InlineData("StarRail", "star-rail")]
    [InlineData("star-rail", "star-rail")]
    [InlineData("明日方舟", "arknights")]
    [InlineData("my-custom-game", "my-custom-game")]
    public void NormalizeId_MapsLegacyAndCustomIds(string input, string expected)
    {
        Assert.Equal(expected, MultiGameContext.NormalizeId(input));
    }

    [Theory]
    [InlineData("genshin-win32", true)]
    [InlineData("win32-profile", true)]
    [InlineData("arknights-adb", false)]
    [InlineData("unknown", false)]
    public void RuntimeAvailability_IsDeclaredInOnePlace(string runtime, bool expected)
    {
        Assert.Equal(expected, GameAdapterRegistry.IsRuntimeAvailable(runtime));
    }

    [Theory]
    [InlineData(GameRuntimeKind.Win32Window, true)]
    [InlineData(GameRuntimeKind.WebPage, true)]
    [InlineData(GameRuntimeKind.Win32Profile, false)]
    [InlineData(GameRuntimeKind.ArknightsAdb, false)]
    public void OnlyGenshinRuntimeKindsRunGenshinTriggers(GameRuntimeKind kind, bool expected)
    {
        Assert.Equal(expected, MultiGameContext.IsGenshinRuntime(kind));
    }

    private sealed class TempAdapters : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "bgi-adapter-tests-" + Guid.NewGuid().ToString("N"));
        public TempAdapters() => Directory.CreateDirectory(Root);
        public void Add(string folder, string json)
        {
            var dir = Path.Combine(Root, folder);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "adapter.json"), json);
        }
        public void Dispose()
        {
            try { Directory.Delete(Root, true); } catch { }
        }
    }

    [Fact]
    public void Registry_LoadsCustomWin32AdapterWithoutRecompilingCore()
    {
        using var temp = new TempAdapters();
        temp.Add("my-game", """
        {
          "id": "my-game",
          "displayName": "我的新 PC 游戏",
          "runtime": "win32-profile",
          "enabled": true,
          "window": { "processNames": ["MyGame"] },
          "ui": { "hint": "当前目标：我的新 PC 游戏。" }
        }
        """);

        var registry = GameAdapterRegistry.LoadFromDirectories(temp.Root);

        var adapter = Assert.Single(registry.Available);
        Assert.Equal("my-game", adapter.Id);
        Assert.Equal("我的新 PC 游戏", adapter.DisplayName);
        Assert.Equal("win32-profile", adapter.Runtime);
        Assert.Equal("当前目标：我的新 PC 游戏。", adapter.Hint);
        Assert.Equal(Path.Combine(adapter.FolderPath, "scripts"), adapter.ScriptsPath);
        Assert.Equal(Path.Combine(adapter.FolderPath, "models"), adapter.ModelsPath);
        Assert.Same(adapter, registry.FindAvailable("MY-GAME"));
    }

    [Fact]
    public void Registry_SkipsDisabledUnsupportedMalformedAndDuplicateAdapters()
    {
        using var temp = new TempAdapters();
        temp.Add("ok", """{"id":"ok","displayName":"OK","runtime":"win32-profile","window":{"processNames":["OkGame"]}}""");
        temp.Add("disabled", """{"id":"disabled","displayName":"Disabled","runtime":"win32-profile","enabled":false,"window":{"processNames":["X"]}}""");
        temp.Add("adb", """{"id":"adb-only","displayName":"ADB","runtime":"arknights-adb","window":{"processNames":["X"]}}""");
        temp.Add("bad-json", "{ not valid json");
        temp.Add("missing-process", """{"id":"no-process","displayName":"No process","runtime":"win32-profile"}""");
        temp.Add("zz-duplicate", """{"id":"ok","displayName":"Duplicate","runtime":"win32-profile","window":{"processNames":["Y"]}}""");

        var registry = GameAdapterRegistry.LoadFromDirectories(temp.Root);

        Assert.Equal(3, registry.Adapters.Count);
        var available = Assert.Single(registry.Available);
        Assert.Equal("ok", available.Id);
        Assert.Equal("OK", available.DisplayName);
    }

    [Fact]
    public void HomePageAddWriter_CreatesLoadableAdapterAndAvoidsDuplicateIds()
    {
        using var temp = new TempAdapters();
        var userGamesRoot = Path.Combine(temp.Root, "UserGames");

        var created = UserGameAdapterWriter.Create(userGamesRoot, "我的新游戏", "\"MyGame.exe\"", ["mygame"]);

        Assert.Equal("mygame-2", created.Id);
        Assert.Equal("MyGame", created.Manifest.Window.ProcessNames.Single());
        Assert.True(File.Exists(Path.Combine(created.FolderPath, "adapter.json")));
        Assert.True(Directory.Exists(created.ScriptsPath));
        Assert.True(Directory.Exists(created.ModelsPath));

        var registry = GameAdapterRegistry.LoadFromDirectories(userGamesRoot);
        var loaded = Assert.Single(registry.Available);
        Assert.Equal("我的新游戏", loaded.DisplayName);
        Assert.Equal("MyGame", loaded.Manifest.Window.ProcessNames.Single());
        Assert.Equal("win32-profile", loaded.Runtime);

        var second = UserGameAdapterWriter.Create(userGamesRoot, "我的新游戏", "MyGame.exe");
        Assert.Equal("mygame", second.Id);
        Assert.Equal(2, GameAdapterRegistry.LoadFromDirectories(userGamesRoot).Available.Count);
    }

    [Theory]
    [InlineData("", "MyGame")]
    [InlineData("游戏", "")]
    [InlineData("游戏", "bad/path")]
    public void HomePageAddWriter_RejectsMissingOrInvalidInput(string displayName, string processName)
    {
        using var temp = new TempAdapters();
        Assert.Throws<ArgumentException>(() =>
            UserGameAdapterWriter.Create(Path.Combine(temp.Root, "UserGames"), displayName, processName));
    }
}
