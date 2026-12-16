namespace BetterGenshinImpact.GameTask.Runtime;

/// <summary>
/// 游戏运行环境的种类，按游戏画面的载体划分。由实例类型决定，进程内不变
/// </summary>
public enum GameRuntimeKind
{
    /// <summary>
    /// 本机 Win32 游戏窗口：本地原神、Windows 云原神
    /// </summary>
    Win32Window,

    /// <summary>
    /// WebView2 承载的云原神网页版
    /// </summary>
    WebPage,

    /// <summary>
    /// 清单驱动的通用 PC 窗口运行环境（runtime = win32-profile）。
    /// 新 PC 游戏只需增加 Games/&lt;id&gt;/adapter.json 或 User/Games/&lt;id&gt;/adapter.json。
    /// </summary>
    Win32Profile,

    /// <summary>
    /// 通过 ADB 驱动的安卓模拟器（明日方舟）。预留给方舟适配器。
    /// </summary>
    ArknightsAdb,
}
