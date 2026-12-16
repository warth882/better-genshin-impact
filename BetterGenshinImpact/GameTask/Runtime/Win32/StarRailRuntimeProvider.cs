using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Core.Input.Backends.Win32;
using BetterGenshinImpact.Core.Mask;
using BetterGenshinImpact.GameTask.Model;
using BetterGenshinImpact.Helpers;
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
/// 《崩坏：星穹铁道》PC 客户端的 Win32 运行环境。
/// 只使用原神运行时中与游戏无关的窗口、截屏、输入设施，不执行原神初始化（HDR/窗口化优化/联动启动等）。
/// </summary>
public sealed class StarRailRuntimeProvider(
    IConfigService configService,
    IMaskWindowDrawingBoard maskWindowDrawingBoard,
    IMaskWindowMapState maskWindowMapState,
    ILogger<StarRailRuntimeProvider> logger)
    : IGameRuntimeProvider
{
    public const string ProcessName = "StarRail";

    public GameRuntimeKind Kind => GameRuntimeKind.StarRailWin32;

    public async Task<GameRuntime?> AcquireAsync(CancellationToken ct)
    {
        var hWnd = FindWindow();
        if (hWnd == IntPtr.Zero)
        {
            await ThemedMessageBox.ErrorAsync(
                "未找到《崩坏：星穹铁道》窗口。请先启动游戏并进入可操作的界面，再点击启动。");
            return null;
        }

        ct.ThrowIfCancellationRequested();
        return AttachTo(hWnd);
    }

    /// <summary>找到星铁主窗口。找不到返回 0。</summary>
    public static nint FindWindow()
    {
        // 星铁 PC 客户端进程名是 StarRail。用当前会话的 MainWindowHandle，
        // 避免在别的桌面会话中误选进程。
        return SystemControl.FindHandleByProcessName(ProcessName);
    }

    public GameRuntime AttachTo(nint hWnd)
    {
        SystemControl.ActivateWindow(hWnd);

        var window = new Win32GameWindow(hWnd);
        IGameCapture? capture = null;
        try
        {
            if (window.IsMinimized)
            {
                throw new ArgumentException("《崩坏：星穹铁道》窗口不能最小化，请先还原窗口。");
            }

            var viewport = window.Viewport;
            if (viewport.Width < 1280 || viewport.Height < 720)
            {
                throw new ArgumentException(
                    $"《崩坏：星穹铁道》窗口分辨率过低（{viewport.Width}x{viewport.Height}），请设置为 1920x1080 无边框或窗口模式。");
            }

            // 复用与游戏无关的分辨率/遮罩上下文。
            var systemInfo = new SystemInfo(viewport, maskWindowDrawingBoard);
            var config = configService.Get();
            var settings = GameCaptureSettings.From(config);
            var preferred = GetConfiguredCaptureMode(config);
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
                        "星穹铁道运行环境已附着：窗口 {Width}x{Height}，截图模式 {Mode}",
                        viewport.Width, viewport.Height, mode);
                    return new GameRuntime(GameRuntimeKind.StarRailWin32, window, capture,
                        new Win32InputBackend(hWnd), systemInfo, maskWindowDrawingBoard, maskWindowMapState);
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    capture?.Dispose();
                    capture = null;
                    logger.LogWarning(ex, "星穹铁道截图模式 {Mode} 不可用，尝试下一种", mode);
                }
            }

            throw new InvalidOperationException("《崩坏：星穹铁道》截图器启动失败，请尝试把游戏设为无边框窗口模式，或在首页切换截图模式。", lastError);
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
                logger.LogWarning(ex, "关闭《崩坏：星穹铁道》失败");
            }
        }
    }

    private static CaptureModes GetConfiguredCaptureMode(AllConfig config)
    {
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
    /// 优先用用户当前选择的截图模式；失败后依次尝试其它同源底层设施可用的模式。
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
