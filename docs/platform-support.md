# 跨平台支持与资源审计

> 更新日期：2026-12-29
> 范围：运行时依赖、平台 API、字体、图标资产、托盘、单实例与发布更新链路。

## 1. 结论

**UI 技术栈是跨平台的，但当前产品的音频播放与发布/更新主链路仍然是 Windows 专属。**

| 范围 | 状态 | 说明 |
|---|---|---|
| Avalonia / TKCode.Arc / Lucide / Inter / Arc Fonts | 跨平台 | 官方支持 Windows、macOS、Linux |
| DI / MVVM / resx / HTTP / JSON / 缓存 / 歌单存储 | 跨平台 | 纯 .NET 实现，无平台绑定 |
| 音频播放 | **仅 Windows** | `NAudioPlayer` 使用 `MediaFoundationReader` + `WaveOutEvent` |
| 托盘 | 平台相关 | Windows、macOS 支持；Linux 依赖 StatusNotifierItem / AppIndicator |
| 单实例 | 跨平台主体 + Windows 增强 | Mutex / NamedPipe 跨平台；`SetForegroundWindow` 仅在 Windows 调用 |
| 自动更新与安装包 | **当前仅 Windows** | Velopack 本身跨平台，但 feed、CI、MSI 仅配置 Windows x64 / ARM64 |
| 字体 | 跨平台字体 + Windows 回退 | Inter / Arc Fonts 随包；Segoe UI、Microsoft YaHei 系列仅 Windows 可用 |
| 图标资产 | 单一 ICO | `Assets/music-icon.ico` 同时用于窗口和托盘；非 Windows 运行时显示尚未实测 |

## 2. 非跨平台或平台相关资源

### 2.1 音频引擎（阻塞级）

- 依赖：`NAudio 2.3.0`。
- 实现：`MsrPlayer/Services/NAudioPlayer.cs`。
- 平台绑定：`MediaFoundationReader`、`WaveOutEvent`、Windows 音频设备和 Media Foundation。
- 影响：非 Windows 平台即使 UI 能启动，播放、暂停、Seek、音量与歌词时间轴也无法工作。
- 现有扩展点：`IAudioPlayer`。跨平台需要替换为实现，而不是只更换 NuGet 包。

### 2.2 发布与自动更新（当前 Windows-only）

- CI：`.github/workflows/dotnet.yml` 仅运行 `windows-latest`。
- RID：仅 `win-x64`、`win-arm64`。
- 安装包：Velopack Setup / MSI / Portable，MSI 依赖 Windows WiX 工具链。
- 更新源：仅 `releases.win.json` 与 `releases.win-arm64.json`。
- Velopack 库本身支持 Windows、macOS、Linux，但本仓库没有配置另外两个平台的发布与更新源。

### 2.3 Windows 清单与 P/Invoke（已隔离）

- `MsrPlayer/app.manifest`：Windows 专用清单，用于 Windows 10 兼容性与 DPI/透明窗口行为；其他平台会忽略。
- `MsrPlayer/SingleInstanceManager.cs` 的 `user32!SetForegroundWindow`：已有 `OperatingSystem.IsWindows()` 保护；非 Windows 路径依赖第一实例自身的 `Activate()`。
- `OutputType=WinExe`：Windows 可执行文件输出约定；不影响 Avalonia 的跨平台 UI 代码，但发布配置仍偏向 Windows。

### 2.4 字体回退（非阻塞，但影响中文观感）

- 随包跨平台字体：Inter、TKCode.Arc.Fonts。
- Windows 优先/回退字体：Segoe UI、Microsoft YaHei UI、Microsoft YaHei、Segoe UI Emoji。
- 非 Windows 平台会回退到 Inter 和系统字体；中文是否完整、字形是否协调取决于目标系统安装的字体，尚未实测。

### 2.5 托盘（平台相关）

- Avalonia `TrayIcon` 支持 Windows、macOS 和部分 Linux 桌面环境。
- Linux 需要 StatusNotifierItem 或 AppIndicator；GNOME 等环境可能需要扩展。
- 托盘右键菜单在 Windows 上使用 Avalonia 的托管 `MenuFlyoutPresenter`，项目通过 `Styles/TrayMenuTheme.axaml` 提供 Arc 风格模板，不再依赖 FluentTheme。

## 3. 跨平台资源

- Avalonia 12.2.1、Avalonia.Desktop、Avalonia.Fonts.Inter。
- TKCode.Arc、TKCode.Arc.Fonts、TKCode.Arc.Icons.Lucide。
- CommunityToolkit.Mvvm、Microsoft.Extensions.DependencyInjection。
- .NET Named Mutex / Named Pipe、HTTP、JSON、文件系统、resx。
- xunit v3、Avalonia.Headless.XUnit。
- AlibabaCloud.OSS.V2（发布工具使用，托管 .NET 客户端）。
- SkiaSharp / HarfBuzzSharp 等 Avalonia 传递依赖自带多平台 native 资产。

## 4. 尚未验证

- macOS 实际 UI、字体、托盘、单实例和更新体验。
- Linux 实际 UI、中文 fallback、托盘与单实例体验。
- `music-icon.ico` 在 macOS / Linux 窗口和托盘中的渲染效果。
- 替换 `IAudioPlayer` 后的跨平台播放实现。
- Velopack 在 macOS / Linux 上的打包与更新源配置。

## 5. 建议优先级

1. 明确当前支持目标为 Windows；在 README 和发布页注明“音频播放仅 Windows”。
2. 若要做 macOS / Linux，先替换 `IAudioPlayer`，再分别验证托盘、字体和单实例。
3. 最后扩展 Velopack 的 RID、CI runner 和更新 feed；不要只改 `RuntimeIdentifier`。

## 参考资料

- [Avalonia TrayIcon 平台支持](https://docs.avaloniaui.net/controls/navigation/trayicon)
- [Velopack 跨平台打包](https://docs.velopack.io/packaging/cross-compiling)
- [NAudio README](https://github.com/naudio/NAudio)
