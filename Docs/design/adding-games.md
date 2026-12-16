# 新增游戏适配器（无需改核心代码）

适用于 **Windows 窗口游戏**，且游戏本身仍使用 BetterGI 通用的 Win32 截屏/输入。
模拟器（ADB）等新传输后端仍需在 `Core/Input`、`GameTask/Runtime` 增加后端实现。

## 最短流程

### 方式 A：在 BetterGI 首页直接添加（推荐）

1. 先启动要添加的 PC 游戏。
2. 打开任务管理器 →「详细信息」，找到游戏的进程名（例如 `MyGame`，不带 `.exe`）。
3. 在 BetterGI 首页点「添加游戏…」，填写「游戏名称」和「进程名」，点「添加」。
4. 程序自动创建 `User/Games/<id>/adapter.json` 以及 `scripts/`、`models/`，并把新游戏设为当前目标。
5. 回到游戏主界面，点首页「启动」。

如果修改了进程名或想手工添加适配器，可点「刷新列表」或重启 BetterGI。
此表单只用于通用 Windows 窗口游戏（`runtime: win32-profile`）；高级字段仍可编辑 `adapter.json`。

### 方式 B：手工创建适配器文件夹（高级）

1. 在发布目录新建文件夹：
   `User/Games/<游戏id>/`
2. 在里面放 `adapter.json`、`scripts/`、`models/`。
3. 重启 BetterGI（适配器只在启动时扫描）。
4. 首页「目标游戏」会出现新游戏；选择后点「应用」「启动」。

也可以把适配器放在仓库的 `BetterGenshinImpact/Games/<id>/adapter.json`，随构建/发布复制到 `Games/`。

## 最小 adapter.json 示例

```json
{
  "id": "my-game",
  "displayName": "我的新游戏",
  "version": "0.1.0",
  "runtime": "win32-profile",
  "enabled": true,
  "window": {
    "processNames": [ "MyGame" ],
    "titleContains": []
  },
  "limits": {
    "minWidth": 1280,
    "minHeight": 720,
    "recommendedWidth": 1920,
    "recommendedHeight": 1080
  },
  "preferredCaptureMode": "",
  "scriptsDir": "scripts",
  "modelsDir": "models",
  "ui": { "hint": "当前目标：我的新游戏。" }
}
```

- `id`：唯一的适配器 id，同时是 `User/multigame.json` 中保存的值；建议小写短横线。
- `window.processNames`：任务管理器里看到的进程名（不带 `.exe`）。星铁是 `StarRail`。
- `titleContains`：可选；不为空时窗口标题必须包含其中一个字符串，避免误选同名进程。
- `limits`：窗口小于下限会拒绝附着，并提示推荐分辨率。
- `preferredCaptureMode`：可选；留空则用首页“截图模式”设置，支持 `BitBlt`、`WindowsGraphicsCapture`、`WindowsGraphicsCaptureV2`、`DwmGetDxSharedSurface`。
- `scriptsDir` / `modelsDir`：相对本适配器目录；脚本接口与模型格式延续 BetterGI。
- `runtime` 取值：`genshin-win32`（原神原运行环境）、`win32-profile`（通用 PC 窗口）、`arknights-adb`（ADB 预留，当前不可用）。

## 放在适配器里的脚本和模型

```text
User/Games/my-game/
  adapter.json
  scripts/
    manifest.json      # BetterGI JS 脚本清单（name/main 等）
    main.js
  models/
    ui-yolo.onnx
```

脚本应通过当前运行环境的 `captureGameRegion()` / OCR / YOLO 操作当前游戏，不能调用 `genshin.*` 原神专用接口。
脚本与模型的自动安装/调度仍在开发中；当前适配器注册表先把目录约定和运行环境入口统一。

## 运行时说明

- `runtime: win32-profile` 由 `ProfileWin32RuntimeProvider` 处理：查窗 → 校验分辨率 → 尝试截图模式 → 组装 `GameRuntime` → 输入后端。
- 如果声明未知 `runtime`、缺少 `processNames` 或 JSON 无效，该适配器会被跳过，不会导致应用启动失败。
- 同名 `id`：内置 `Games/` 优先，`User/Games/` 只用于补充新游戏。
- 删除 / 改名适配器后重启 BetterGI；若 `User/multigame.json` 保存的 id 不存在，首页自动回退到第一个可用适配器。
- 需要新的传输方式（ADB、其他模拟器、云游戏网页）时，才需要在 C# 里实现新的 Provider / `runtime` 类型并在注册表里开放。
