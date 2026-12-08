# Antigravity Fairy Lights for Windows 🎄

基于开源项目 [Rehat98/antigravity-fairy-lights](https://github.com/Rehat98/antigravity-fairy-lights)（MIT License, Copyright © 2026 Rehat）移植的 Windows 原生 **C# + WPF 透明悬浮窗**版本。

**零侵入**：不修改任何 Antigravity 客户端核心文件、CSS 或主题，完全以独立透明穿透悬浮窗运行。

---

## 一键安装（推荐）

### 方式一：PowerShell 一行命令安装（免配环境，自动创建桌面快捷方式并启动）

打开 PowerShell，粘贴运行：

```powershell
irm https://raw.githubusercontent.com/Leon2563/antigravity-fairy-lights-windows/main/install.ps1 | iex
```

> 默认下载**免环境独立版**（任何 64 位 Windows 10/11 开箱即用，无需安装 .NET）。  
> 如已安装 .NET 9.0 Windows Desktop Runtime，可下载仅 250 KB 的轻量版：
> ```powershell
> & ([scriptblock]::Create((irm https://raw.githubusercontent.com/Leon2563/antigravity-fairy-lights-windows/main/install.ps1))) -Lite
> ```

### 方式二：直接下载压缩包

前往 [Releases 最新版本](https://github.com/Leon2563/antigravity-fairy-lights-windows/releases/latest) 下载：

- **`AntigravityFairyLights-win-x64-standalone.zip`**（推荐）：免环境独立版，解压后双击 `AntigravityFairyLights.exe` 即可运行。
- **`AntigravityFairyLights-win-x64-lite.zip`**：超轻量版（约 250 KB），需本机已安装 .NET 9.0 Windows Desktop Runtime。

> 提示：因未做商业代码签名，Windows SmartScreen 首次运行时可能提示“Windows 已保护你的电脑”，点击 **“更多信息” → “仍要运行”** 即可。

---

## 功能特性

- **100% 保留原版视觉与物理**：
  - 5 色北欧复古玻璃灯珠（琥珀金、玫瑰红、松针翠、冰霜青、香槟奶白）+ 双层体积辉光 + 钨丝灯丝 + 编织铜线与黄铜挂钉
  - 耦合弹簧单摆物理：鼠标扫过逐个点亮并触发 C 大调五声音阶玻璃风铃声，全部点亮触发翠金庆祝和弦
  - 窗口拖动惯性：拖动 Antigravity 窗口时整串彩灯自然摆动
  - 翡翠工坊小精灵：静坐踢腿眨眼、走钢丝巡逻点亮灯泡、灯泡熔断冒电火花时冲刺并用糖果手杖扳手连敲两下修复，修好后腾空跳跃庆祝
  - 零外部依赖 WinMM 多声部实时波形合成音效（风铃、电路滋滋声、扳手敲击、庆祝琶音）
- **Windows 深度适配**：
  - 仅在 Antigravity 窗口可见时显示，最小化、关闭或顶部被遮挡时自动隐藏
  - 灯线两端自然锚定在窗口左右边缘，动态适配窗口缩放，同时自动避让右上角最小化/最大化/关闭按钮
  - PerMonitorV2 高分屏 DPI 缩放、多显示器、窗口最大化完美兼容
  - 100% 鼠标穿透（`WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`），不抢焦点、不阻挡标题栏点击
  - 超低资源占用：软件分层渲染 + 笔刷冻结缓存 + 空闲自适应降频，工作集内存仅约 15–22 MB，空闲 CPU 近乎 0%
- **系统托盘全功能控制**：
  - 双击托盘圣诞树图标一键开关彩灯
  - 右键菜单集成：演示动画、故障维修、熔断 3 灯泡、走钢丝巡逻、翠金庆祝、拨动全部、点亮/熄灭全部、音效开关、全局快捷键开关（默认关闭，防冲突）、开机自启动（默认关闭）、一键卸载并退出

---

## 全局快捷键（默认关闭，可在托盘菜单开启）

为避免与其他软件快捷键冲突，全局快捷键**默认关闭**；如需使用，右键点击右下角托盘圣诞树图标并勾选 **“启用全局快捷键 (Ctrl+Alt+Shift+...)”** 即可生效（严格要求三修饰键，不注册无修饰单字母键）：

| 快捷键 | 功能 |
| --- | --- |
| `Ctrl+Alt+Shift+D` | 播放 15 秒完整演示动画 |
| `Ctrl+Alt+Shift+E` | 触发灯泡故障与小精灵扳手维修 |
| `Ctrl+Alt+Shift+T` | 思考脉冲与小精灵走钢丝巡逻 |
| `Ctrl+Alt+Shift+G` | 翠金庆祝微光 |
| `Ctrl+Alt+Shift+S` | 拨动全部彩灯 |
| `Ctrl+Alt+Shift+R` | 熄灭全部彩灯 |

---

## 卸载方式

- **托盘卸载**：右键右下角圣诞树图标 → **“一键卸载并退出...”**（自动清除自启动项、状态文件、桌面及开始菜单快捷方式）
- **脚本卸载**：双击安装目录内的 `一键卸载.cmd` 或运行 `uninstall.ps1`

---

## 从源码自行编译

需要 .NET 9.0 SDK（Windows Desktop）：

```powershell
# 编译轻量版
powershell -ExecutionPolicy Bypass -File scripts\build.ps1

# 编译免环境独立版
powershell -ExecutionPolicy Bypass -File scripts\build.ps1 -SelfContained
```

---

## 适配其他 AI 客户端 / Adapt to Other AI Clients

本项目采用独立的透明穿透悬浮窗架构，仅通过 `src/AntigravityFairyLights/WindowTracker.cs` 中的 `IsTargetAntigravityWindow` 识别目标进程与窗口，因此可以轻松移植到 **Cursor、Windsurf、VS Code、Claude Desktop、Trae、Cherry Studio** 等任意 Windows 桌面客户端。

### 中文提示词（直接复制给你的 AI 助手）

> 将 `<目标客户端名称>` 替换为你的客户端（如 `Cursor`、`Claude`、`VS Code` 等）：

```text
请克隆仓库 https://github.com/Leon2563/antigravity-fairy-lights-windows，将其中的 Windows 圣诞彩灯透明悬浮窗适配到我当前使用的桌面客户端「<目标客户端名称>」：

1. 先检查本机「<目标客户端名称>」运行时的真实进程名（ProcessName）、窗口类名与标题特征，修改 `src/AntigravityFairyLights/WindowTracker.cs` 中的目标窗口匹配逻辑（仅在目标窗口可见时显示，最小化、关闭或被遮挡时自动隐藏）。
2. 保留原有的 C# + WPF 透明鼠标穿透悬浮窗、物理摆动、发光灯泡、小精灵动画、音效、系统托盘控制、低内存优化与 MIT 许可证署名，不修改目标客户端的任何核心文件。
3. 根据目标窗口的标题栏高度与右上角控制按钮宽度，微调 `WindowTracker.cs` 中的 `DefaultHeadroomDip`、`MaximizedHeadroomDip` 和 `RightCaptionSafeZoneDip`，避免遮挡按钮或裁切小精灵帽子。
4. 运行 `scripts\build.ps1` 完成全部单元测试并编译发布 EXE，部署到固定目录并创建桌面快捷方式。
```

### English Prompt (Copy & Paste to Your AI Agent)

> Replace `<Target App Name>` with your app (e.g. `Cursor`, `Claude`, `Windsurf`, `VS Code`):

```text
Clone https://github.com/Leon2563/antigravity-fairy-lights-windows and adapt this Windows C# + WPF transparent fairy-lights overlay to track my desktop app "<Target App Name>":

1. Inspect the running "<Target App Name>" process name, window class, and title on this machine, then update the target window matching logic in `src/AntigravityFairyLights/WindowTracker.cs` so the lights only appear when that window is visible and auto-hide when minimized, closed, or occluded.
2. Preserve the standalone click-through WPF overlay, spring physics, vintage glowing bulbs, Repair Elf animations, synthesized chimes, system tray menu, memory optimizations, and MIT license attribution. Do not modify any core files of "<Target App Name>".
3. Adjust `DefaultHeadroomDip`, `MaximizedHeadroomDip`, and `RightCaptionSafeZoneDip` in `WindowTracker.cs` if needed to fit the app's titlebar and window control buttons cleanly.
4. Run `scripts\build.ps1` to pass all unit tests, build the EXE, deploy it to a permanent folder, and create a Desktop shortcut.
```

---

## 开源许可与致谢

本项目遵循 MIT 许可证（见 [LICENSE](LICENSE)）。  
原 macOS 项目作者：[Rehat (Rehat98/antigravity-fairy-lights)](https://github.com/Rehat98/antigravity-fairy-lights)。
