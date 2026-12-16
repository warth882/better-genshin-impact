# BetterGI 多游戏模式（线路 B）

本分支在 BetterGI 0.68.0 基础上增加非原神游戏的运行环境与流程。原神逻辑保持不变。

## 当前进度

- 首页「目标游戏」来自适配器注册表 `GameAdapterRegistry`，不再写死游戏列表。
- 首页提供「添加游戏…」面板：填写**游戏名称**和**进程名**后点「添加」，自动创建
  `User/Games/<id>/adapter.json`、`scripts/`、`models/`，立即刷新下拉框并选为新目标；
  「刷新列表」可重新扫描目录（手工放入的适配器无需重启的场景）。
- 内置适配器在 `Games/<id>/adapter.json`，用户自定义适配器在 `User/Games/<id>/adapter.json`。
  新 PC 窗口游戏只需增加一个 `adapter.json`（`runtime: "win32-profile"`），无需重新编译或修改核心文件。
- 选择保存在启动目录的 `User/multigame.json`（如 `{"ActiveGame":"star-rail"}`）；兼容旧版 `StarRail` 等值。
- 通用清单驱动 Provider `ProfileWin32RuntimeProvider`（`runtime: win32-profile`）：
  - 按 `adapter.json` 的 `window.processNames` / 可选 `titleContains` 查找主窗口；
  - 按 `limits.minWidth/minHeight` 校验窗口，推荐 1920×1080；
  - 复用 BetterGI 的 `Win32GameWindow`、`GameCaptureFactory`、`Win32InputBackend` 和 `SystemInfo`；
  - 实际取首帧确认截图可用；失败时依次尝试 WGC V2、WGC、BitBlt、DwmGetDxSharedSurface；
  - `scriptsDir` / `modelsDir` 指定相对游戏文件夹的脚本、模型目录；
  - 不执行原神 HDR / 窗口化优化 / 联动启动等私有初始化。
- `GameRuntimeService` 从当前适配器的 `runtime` 解析 Provider；`Kind` 新增通用的 `Win32Profile`，并保留 `ArknightsAdb` 预留。
- 非原神运行环境下跳过：原神实时触发器、`WaitForGameReadyTask`、配置组里的月卡检测。
- 方舟适配器 `Games/arknights/adapter.json` 已作为预留样例存在，`enabled=false`（ADB 后端尚未接入）。
- 发布版为自包含 win-x64；构建时 `Games/**` 会复制到输出目录。

详见 [新增游戏适配器指南](adding-games.md)。

## 已验证

- `dotnet build BetterGenshinImpact/BetterGenshinImpact.csproj -c Debug`：0 error。
- 多游戏选择/适配器注册表/首页添加游戏写入器单元测试（`MultiGameTests`）：21 个测试通过。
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
- 版本号：上游源码 0.68.0 标签里的 csproj 仍写着 `0.67.2-alpha.3`，官方发布流水线会在构建时用 tag 覆盖它。本 fork 直接在 csproj 写为 `0.68.0-multigame.3`，避免按源码直接构建时显示旧版本。
