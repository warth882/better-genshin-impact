# BetterGI 多游戏模式（线路 B）

本分支在 BetterGI 0.68.0 基础上增加非原神游戏的运行环境与流程。原神逻辑保持不变。

## 当前进度

- 首页新增「目标游戏」选择：原神 / 崩坏：星穹铁道。
- 选择保存在启动目录的 `User/multigame.json`（`{"ActiveGame":"StarRail"}`）。
- 新增 `StarRailRuntimeProvider`：
  - 通过 `StarRail` 进程查找星铁主窗口；
  - 要求窗口未最小化、分辨率至少 1280×720，推荐 1920×1080；
  - 复用 BetterGI 的 `Win32GameWindow`、`GameCaptureFactory`、`Win32InputBackend` 和 `SystemInfo`；
  - 实际取首帧确认截图可用；失败时依次尝试 WGC V2、WGC、BitBlt、DwmGetDxSharedSurface；
  - 不执行原神 HDR / 窗口化优化 / 联动启动等私有初始化。
- `GameRuntimeService` 按当前目标游戏解析 Provider；`Kind` 新增 `StarRailWin32` 与预留的 `ArknightsAdb`。
- 星铁运行环境下跳过：原神实时触发器、`WaitForGameReadyTask`、配置组里的月卡检测。
- 发布版为自包含 win-x64，位于 `artifacts/BetterGI-MultiGame/BetterGI.exe`。

## 已验证

- `dotnet build BetterGenshinImpact/BetterGenshinImpact.csproj -c Debug`：0 error。
- 多游戏选择单元测试（`MultiGameTests`）：14/14 通过。
- 自包含发布版可启动，首页可见「目标游戏」下拉框与「应用」按钮。

## 尚未完成

- 星铁每日任务 JS 脚本与脚本组打包（进行中）。
- 明日方舟 ADB 运行环境与任务。
- 真实星铁/方舟画面校准：机器上尚未安装/登录对应游戏。

## 实机试跑前置条件

1. Windows 桌面解锁并保持登录。
2. 《崩坏：星穹铁道》PC 客户端已安装并登录到主界面；窗口设为 1920×1080 无边框或窗口模式，不最小化。
3. 《明日方舟》已在 MuMu 模拟器中安装并登录到主界面（后续 ADB 阶段）。
4. 使用测试账号，自担在线游戏自动化的账号风险；本项目不做反作弊绕过。

## 开发备注

- 构建环境：`%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe`（.NET SDK 10.0.405，按用户安装）。
- 普通 debug 输出的 apphost 在非管理员启动时会经 `RuntimeHelper.RestartAsElevated` 尝试 UAC 提权；为避免运行时缺失，使用自包含发布目录验证界面。
- 发布目录不纳入 Git；需要重新生成时运行：

  ```powershell
  dotnet publish .\BetterGenshinImpact\BetterGenshinImpact.csproj -c Debug -r win-x64 --self-contained true -o .\artifacts\BetterGI-MultiGame
  ```

- 工作分支：`feat/multigame-hsr`。基线标签：`baseline-0.68.0`（commit `be5eb202...`）。
- 版本号：上游源码 0.68.0 标签里的 csproj 仍写着 `0.67.2-alpha.3`，官方发布流水线会在构建时用 tag 覆盖它。本 fork 直接在 csproj 写为 `0.68.0-multigame.1`，避免按源码直接构建时显示旧版本。
