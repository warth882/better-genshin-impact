using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Core.Input.Backends.Win32;
using BetterGenshinImpact.Core.Mask;
using BetterGenshinImpact.GameTask.Games;
using BetterGenshinImpact.GameTask.Model;
using BetterGenshinImpact.Service.Interface;
using BetterGenshinImpact.View.Windows;
using Fischless.GameCapture;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BetterGenshinImpact.GameTask.Runtime.Win32;

/// <summary>
/// 清单驱动的通用 Win32 运行环境（runtime = win32-profile）。
/// 游戏信息来自 Games/&lt;id&gt;/adapter.json 或 User/Games/&lt;id&gt;/adapter.json；
/// 添加同平台新游戏时不需要修改或重新编译核心代码。
/// 不执行原神 HDR/窗口化优化/联动启动等私有初始化。
/// </summary>
public sealed class ProfileWin32RuntimeProvider(
    IConfigService configService,
    IMaskWindowDrawingBoard maskWindowDrawingBoard,
    IMaskWindowMapState maskWindowMapState,
    ILogger<ProfileWin32RuntimeProvider> logger)
    : IGameRuntimeProvider
{
    public GameRuntimeKind Kind => GameRuntimeKind.Win32Profile;

    public async Task<GameRuntime?> AcquireAsync(CancellationToken ct)
    {
        var adapter = ResolveActiveAdapter();
        var hWnd = FindWindow(adapter);
        if (hWnd == IntPtr.Zero)
        {
            await ThemedMessageBox.ErrorAsync(
                $"未找到《{adapter.DisplayName}》窗口。请先启动游戏并进入可操作的界面，再点击启动。" +
                "若窗口已打开，请检查 Games 适配器中的 window.processNames 是否与任务管理器里的进程名一致。");
            return null;
        }

        ct.ThrowIfCancellationRequested();
        return AttachTo(hWnd, adapter);
    }

    /// <summary>当前选择的游戏适配器；不可用时抛出带原因的异常。</summary>
    public static GameAdapter ResolveActiveAdapter()
    {
        var adapter = GameAdapterRegistry.Instance.FindAvailable(MultiGameContext.ActiveGameId);
        if (adapter is null)
        {
            var saved = MultiGameContext.ActiveGameId;
            throw new InvalidOperationException(
                $"未找到可用的游戏适配器“{saved}”。请在首页重新选择目标游戏，或检查 Games/<id>/adapter.json。");
        }

        return adapter;
    }

    /// <summary>按适配清单的进程名和可选标题查找游戏主窗口。找不到返回 0。</summary>
    public static nint FindWindow(GameAdapter adapter)
    {
        var spec = adapter.Manifest.Window;
        if (spec.ProcessNames.Count == 0)
        {
            return 0;
        }

        var currentSessionId = Process.GetCurrentProcess().SessionId;
        foreach (var name in spec.ProcessNames.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var process in Process.GetProcessesByName(name))
            {
                try
                {
                    if (process.SessionId != currentSessionId)
                    {
                        continue;
                    }

                    var hWnd = process.MainWindowHandle;
                    if (hWnd == IntPtr.Zero)
                    {
                        continue;
                    }

                    if (spec.TitleContains.Count > 0)
                    {
                        var title = process.MainWindowTitle;
                        if (!spec.TitleContains.Any(t =>
                                !string.IsNullOrWhiteSpace(t) &&
                                title.Contains(t, StringComparison.OrdinalIgnoreCase)))
                        {
                            continue;
                        }
                    }

                    return hWnd;
                }
                catch (InvalidOperationException)
                {
                    // 进程刚好退出。
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    // 无权限读取该进程信息。
                }
                finally
                {
                    process.Dispose();
                }
            }
        }

        return 0;
    }

    public GameRuntime AttachTo(nint hWnd, GameAdapter adapter)
    {
        SystemControl.ActivateWindow(hWnd);

        var window = new Win32GameWindow(hWnd);
        IGameCapture? capture = null;
        try
        {
            if (window.IsMinimized)
            {
                throw new ArgumentException($"《{adapter.DisplayName}》窗口不能最小化，请先还原窗口。");
            }

            var viewport = window.Viewport;
            var limits = adapter.Manifest.Limits;
            if (viewport.Width < limits.MinWidth || viewport.Height < limits.MinHeight)
            {
                throw new ArgumentException(
                    $"《{adapter.DisplayName}》窗口分辨率过低（{viewport.Width}x{viewport.Height}），请设置为 {limits.RecommendedWidth}x{limits.RecommendedHeight} 无边框或窗口模式。");
            }

            // 复用与游戏无关的分辨率/遮罩上下文。
            var systemInfo = new SystemInfo(viewport, maskWindowDrawingBoard);
            var config = configService.Get();
            var settings = GameCaptureSettings.From(config);
            var preferred = GetPreferredCaptureMode(adapter, config);
            var candidates = CandidateCaptureModes(preferred);

            Exception? lastError = null;
            foreach (var mode in candidates)
            {
                try
                {
                    capture = GameCaptureFactory.Create(mode);
                    capture.Start(hWnd, settings);

                    // 有些模式 Start 不抛异常但永远拿不到首帧。绑定前先实际取一帧。
                    using var probe = capture.Capture();
                    if (probe?.Frame is null || probe.Frame.Empty())
                    {
                        throw new InvalidOperationException($"截图模式 {mode} 未返回画面");
                    }

                    logger.LogInformation(
                        "{Game} 运行环境已附着：窗口 {Width}x{Height}，截图模式 {Mode}",
                        adapter.DisplayName, viewport.Width, viewport.Height, mode);
                    return new GameRuntime(GameRuntimeKind.Win32Profile, window, capture,
                        new Win32InputBackend(hWnd), systemInfo, maskWindowDrawingBoard, maskWindowMapState);
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    capture?.Dispose();
                    capture = null;
                    logger.LogWarning(ex, "{Game} 截图模式 {Mode} 不可用，尝试下一种", adapter.DisplayName, mode);
                }
            }

            throw new InvalidOperationException(
                $"《{adapter.DisplayName}》截图器启动失败，请尝试把游戏设为无边框窗口模式，或在首页切换截图模式。", lastError);
        }
        catch
        {
            capture?.Dispose();
            window.Dispose();
            throw;
        }
    }

    public void CloseGame(GameRuntime? current)
    {
        if (current?.Window is Win32GameWindow window)
        {
            try
            {
                using var process = Process.GetProcessById(window.ProcessId);
                process.CloseMainWindow();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "关闭游戏窗口失败");
            }
        }
    }

    private static CaptureModes GetPreferredCaptureMode(GameAdapter adapter, AllConfig config)
    {
        if (!string.IsNullOrWhiteSpace(adapter.Manifest.PreferredCaptureMode) &&
            Enum.TryParse<CaptureModes>(adapter.Manifest.PreferredCaptureMode, true, out var preferred))
        {
            return preferred;
        }

        try
        {
            return config.CaptureMode.ToCaptureMode();
        }
        catch
        {
            return CaptureModes.BitBlt;
        }
    }

    /// <summary>
    /// 优先用适配清单/用户当前的截图模式；失败后依次尝试其它同源底层设施可用的模式。
    /// </summary>
    private static IEnumerable<CaptureModes> CandidateCaptureModes(CaptureModes preferred)
    {
        var modes = new List<CaptureModes> { preferred };
        foreach (var mode in new[]
                 {
                     CaptureModes.WindowsGraphicsCaptureV2,
                     CaptureModes.WindowsGraphicsCapture,
                     CaptureModes.BitBlt,
                     CaptureModes.DwmGetDxSharedSurface,
                 })
        {
            if (!modes.Contains(mode))
            {
                modes.Add(mode);
            }
        }

        return modes;
    }
}
