using BetterGenshinImpact.GameTask.Runtime;
using System;
using Xunit;

namespace BetterGenshinImpact.UnitTest.GameTaskTests;

public class MultiGameTests
{
    [Theory]
    [InlineData("原神", SupportedGame.Genshin)]
    [InlineData("崩坏：星穹铁道", SupportedGame.StarRail)]
    [InlineData("星穹铁道", SupportedGame.StarRail)]
    [InlineData("StarRail", SupportedGame.StarRail)]
    [InlineData("明日方舟", SupportedGame.Arknights)]
    [InlineData("Arknights", SupportedGame.Arknights)]
    [InlineData("未知游戏", SupportedGame.Genshin)]
    public void ParseDisplayName_RecognizesKnownGames(string text, SupportedGame expected)
    {
        Assert.Equal(expected, MultiGameContext.ParseDisplayName(text));
    }

    [Theory]
    [InlineData(SupportedGame.Genshin, "原神")]
    [InlineData(SupportedGame.StarRail, "崩坏：星穹铁道")]
    [InlineData(SupportedGame.Arknights, "明日方舟")]
    public void DisplayName_IsStable(SupportedGame game, string expected)
    {
        Assert.Equal(expected, MultiGameContext.DisplayName(game));
    }

    [Theory]
    [InlineData(GameRuntimeKind.Win32Window, true)]
    [InlineData(GameRuntimeKind.WebPage, true)]
    [InlineData(GameRuntimeKind.StarRailWin32, false)]
    [InlineData(GameRuntimeKind.ArknightsAdb, false)]
    public void OnlyGenshinRuntimeKindsRunGenshinTriggers(GameRuntimeKind kind, bool expected)
    {
        Assert.Equal(expected, MultiGameContext.IsGenshinRuntime(kind));
    }
}
