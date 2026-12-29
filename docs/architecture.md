# 架构设计

> 2026-12-29 · 反映 TKCode.Arc 界面重构后的实现
> 相关文档：[文档索引](README.md) · [API 参考](api.md) · [发布流程](release.md) · [重构计划](plans/tkcode-arc-refactor.md)

## 1. 分层与依赖方向

```
Avalonia View (XAML)
        │  数据绑定 / 命令
        ▼
ViewModel (CommunityToolkit.Mvvm)
        │  只依赖接口
        ▼
Services（Abstractions 接口 + 具体实现）
        │
        ▼
Models · 持久化（JSON）· HTTP · NAudio · Velopack · resx
```

- **View** 只处理纯 UI 交互（指针事件、文件夹选择、动态菜单）；双击通过 `DoubleTapBehavior` 转为 `ICommand`，业务逻辑不落在代码后台；
- **ViewModel** 依赖服务接口，不依赖实现 → 可替换、可测试；
- **Services** 通过接口暴露能力，具体实现（数据源、播放引擎、存储）可替换。

## 2. 目录结构

```
MsrPlayer/
├── Models/                         # 纯数据模型（无业务逻辑）
│   ├── Song.cs                     # 歌曲（Cid, SourceId, Name, Artists, Status/IsUnavailable）
│   ├── SongDetail.cs               # 详情（SourceUrl, LyricUrl, CoverUrl, SourceId）
│   ├── PlaylistItem.cs             # 播放队列条目（SourceId + Cid，可跨源）
│   ├── LyricLine.cs                # 歌词行（Time, Text）
│   └── AppLanguage.cs              # 界面语言枚举
│
├── Services/
│   ├── Abstractions/               # 服务契约（扩展点）
│   │   ├── IMusicSource.cs         #   数据源：歌曲列表 / 详情 / 歌词
│   │   ├── IAudioPlayer.cs         #   播放引擎
│   │   ├── ICacheStore.cs          #   共享缓存（复合键）
│   │   ├── IPlaylistStore.cs       #   播放队列持久化
│   │   └── IConfigStore.cs         #   配置持久化
│   ├── MonsterSirenSource.cs       # 塞壬唱片源（IMusicSource，含响应解析）
│   ├── NAudioPlayer.cs             # NAudio 播放引擎（IAudioPlayer）
│   ├── CacheService.cs             # 共享缓存 + 旧缓存迁移
│   ├── ConfigService.cs            # config.json 读写
│   ├── PlaylistService.cs          # playlist.json 读写（旧条目回填 SourceId）
│   ├── LyricService.cs             # LRC 解析 + 当前行定位
│   ├── UpdateService.cs            # Velopack 更新
│   ├── LocalizationService.cs      # resx 本地化（索引器 + Format）
│   └── ILocalizationService.cs
│
├── ViewModels/
│   ├── ViewModelBase.cs
│   ├── MainWindowViewModel.cs      # 主逻辑与业务协调
│   └── MainWindowViewModel.Navigation.cs # 页面导航、计数与本地化 UI 状态
│
├── Views/
│   ├── MainWindow.axaml(.cs)       # ArcWindow 外壳、标题栏、响应式面板
│   ├── Pages/                      # Songs / Queue / Playlist / NowPlaying / Settings
│   ├── Components/                 # AppSidebar / PlayerBar / NowPlayingPanel
│   ├── Controls/ArcTable.cs        # Arc Table 横向滚动适配
│   └── Styles/TrayMenuTheme.axaml  # Windows 托盘右键菜单主题
│
├── ViewLocator.cs                  # ViewModel → View 映射（模板）
├── Program.cs                      # Velopack 钩子 → 单实例 → Avalonia 启动（字体栈）
├── SingleInstanceManager.cs        # Mutex + 命名管道
└── App.axaml(.cs)                  # DI 容器、托盘、窗口生命周期

MsrPlayer.Tests/                    # xunit v3 + Avalonia.Headless
├── MainWindowSmokeTests.cs         # 真实 XAML 加载冒烟
├── CacheServiceTests.cs            # 缓存隔离 / 迁移
├── LyricServiceTests.cs            # LRC 解析
├── MainWindowViewModelTests.cs     # 搜索匹配
├── UpdateServiceTests.cs           # 版本比较
├── SingleInstanceManagerTests.cs   # Mutex / 管道
└── ModelsTests.cs
```

## 3. 多源模型（核心设计）

### 3.1 数据源契约

```csharp
public interface IMusicSource
{
    string Id { get; }              // 唯一标识，用作缓存/队列命名空间（如 "monster-siren"）
    string DisplayName { get; }     // 源切换器显示名
    Task<List<Song>> GetSongsAsync(CancellationToken ct = default);
    Task<SongDetail?> GetSongDetailAsync(string cid, CancellationToken ct = default);
    Task<string> GetLyricAsync(string cid, SongDetail detail, CancellationToken ct = default);
}
```

- **响应解析在各源实现内部**：不同源的 JSON 形状、播放地址提取方式互不干扰；
- 对外只暴露统一模型（`Song` / `SongDetail`）；
- 抓取结果由源打上自己的 `SourceId`。

### 3.2 注册与切换

- DI 注册：`services.AddSingleton<IMusicSource, MonsterSirenSource>();`（可注册多个）；
- VM 注入 `IEnumerable<IMusicSource>`，按注册顺序暴露 `Sources`，`SelectedSource` 对应左栏切换器；
- **切换流程**：
  1. 立即读取该源缓存列表 `songlist_{sourceId}.json` 并展示（快速启动）；
  2. 后台请求该源最新列表，与缓存基线 diff，标记 `New` / `Removed`；
  3. `_sourceLoadGeneration` 递增，用户快速切源时丢弃旧源的刷新结果，避免覆盖新源 UI；
  4. 切源会清空搜索词，避免"当前源搜不到"的困惑。

### 3.3 身份与隔离：`(SourceId, Cid)`

不同源可能复用相同 cid，因此复合键贯穿：

| 位置 | 形式 |
|------|------|
| 音频缓存 | `audio/{sourceId}_{cid}.{ext}` |
| 歌曲详情 | `songs/{sourceId}_{cid}.json` |
| 歌词 | `lyrics/{sourceId}_{cid}.lrc` |
| 歌曲列表缓存 | `songlist_{sourceId}.json` |
| 播放队列条目 | `PlaylistItem.SourceId + PlaylistItem.Cid` |
| 去重 / IsCached | 按复合键判断 |

- 旧数据（无 `SourceId`）：缓存文件在首次启动时重命名迁移；播放队列条目载入时回填默认源 `monster-siren`；
- 播放时按队列条目的 `SourceId` 从注册表解析源；源不存在 → 条目置灰保留，点击提示 `Status_SourceUnavailable`。

### 3.4 新增数据源清单

1. 新建 `XxxSource : IMusicSource`（解析该源响应，返回统一模型并打 `SourceId`）；
2. `App.axaml.cs` 注册一行 `services.AddSingleton<IMusicSource, XxxSource>();`；
3. 无需改动 ViewModel / 缓存 / 播放列表——左栏切换器自动出现该源。

## 4. 缓存设计

```
cache/
├── audio/{sourceId}_{cid}.{ext}    # 音频（边下边播时后台下载）
├── songs/{sourceId}_{cid}.json     # 歌曲详情
├── lyrics/{sourceId}_{cid}.lrc     # 歌词
├── songlist_{sourceId}.json        # 每源歌曲列表（New/Removed 基线）
└── cache.version                   # 迁移标记（"1"）
```

- **迁移**：`cache.version` 不存在时执行一次——`{cid}.*` → `monster-siren_{cid}.*`，`songlist.json` → `songlist_monster-siren.json`；成功后才写版本标记，失败下次启动重试；
- **目录可配**：设置里的文件夹选择器切换整个缓存根目录；
- **已知取舍**：下载直接写最终文件（中断可能留下半成品，Phase 4 改 `.tmp` + 原子替换）。

## 5. 播放链路

```
UI 命令（PlayItem / Next / Prev / 播放结束事件）
   → PlaySongAtIndex(index)
   → ResolveSource(item.SourceId)          # 复合身份 → 源实例
   → GetSongDetailWithCache(source, cid)   # 详情缓存命中优先
   → GetLyricWithCache(source, detail)     # 歌词缓存命中优先
   → 缓存命中 ? 播放本地文件 : 播放网络流（EnableCache 时后台下载落盘）
   → IAudioPlayer.PlayAsync(url)
```

- **音量**：`NAudioPlayer._volume` 保存期望音量（0–1），切歌不重置；VM 以 0–100 暴露给滑块；
- **进度**：引擎每 1s 触发 `PositionChanged`（Phase 2 提升到 200ms），VM 转 UI 线程更新滑块/时间/歌词；
- **Seek**：UI 指针按下 `BeginUserSeek()` 抑制定时器推送，松开 `EndUserSeek(%)` 调 `Seek`；
- **并发防护**：`_playGeneration` 递增，过期的打开操作丢弃资源，避免双播放器叠音；
- **播放结束**：按 `Sequence / LoopOne / LoopAll` 决定下一首或停止。

## 6. 线程模型

| 工作 | 线程 |
|------|------|
| 所有 ViewModel 状态写入 | UI 线程（`Dispatcher.UIThread.Post / InvokeAsync`） |
| 打开媒体流、初始化音频设备 | 线程池（`Task.Run`） |
| 后台缓存下载 | 线程池（`Task.Run`） |
| NAudio `PlaybackStopped` 回调、位置定时器 | 线程池 |
| 命名管道监听 | 线程池 |

规则：
- 服务事件可能来自任意线程 → VM 一律 `Post` 回 UI 线程再改状态；
- 长耗时 I/O 不放在 UI 线程（`PlayAsync` 打开网络流已移入线程池）；
- 可能被"后来的操作"取代的异步操作一律用代际计数丢弃（切歌 `_playGeneration`、切源 `_sourceLoadGeneration`）。

## 7. 持久化

| 文件 | 内容 |
|------|------|
| `%APPDATA%\MsrPlayer\config.json` | 音量、播放模式、缓存目录、缓存开关、语言、主题 |
| `%APPDATA%\MsrPlayer\playlist.json` | 播放队列（`SourceId + Cid + Name + Artist`，可跨源） |
| `%APPDATA%\MsrPlayer\playlists.json` | 歌单库（`MusicPlaylist` 列表 + schema 版本；首次启动从旧 `playlist.json` 迁移出「我的收藏」，队列文件保持不动） |
| `%APPDATA%\MsrPlayer\cache\*` | 见 §4 |

- 配置/队列/歌单写入均 try/catch 容错，写入失败静默降级；
- 歌单库使用临时文件 + 原子替换写入；缓存音频先写 `.tmp` 再原子替换，不会留下被误判为有效的半成品；
- 音量滑块拖动时写盘做 600ms 防抖，避免每次 tick 都写 `config.json`。

## 8. 本地化

- 资源：`Resources/Strings.resx`（英文）与 `Strings.zh-CN.resx`（中文），键集保持一致；
- `LocalizationService` 提供索引器与 `Format`，`ChangeLanguage` 更新文化并触发 `LanguageChanged`；
- App 在启动与语言变化时同步 `ArcLanguage.Set("zh-CN" / "en-US")`，保证 Arc 内置文案与 resx 一致；
- 测试校验两份 resx 的键集合完全一致。
- VM 侧模式：**只读属性**（如 `SongListTitle`）+ `RefreshLocalizedTexts()` 统一 `OnPropertyChanged`；
- 新增文案步骤：两个 resx 加键 → VM 暴露属性（或直接 `_localizationService["Key"]`）→ 若需动态刷新，加入 `RefreshLocalizedTexts`。

## 9. 主题与配色

### 9.1 单一来源

- 所有 UI 颜色、圆角、间距与字体令牌来自 `TKCode.Arc`，视图引用 `{arc:ArcDesignTokenResource ...}`；
- 品牌强调色 seed 为 `#1DB954`，明暗色阶由 Arc 主题生成；
- `App.axaml` 不再维护自定义 ThemeDictionary，`FluentTheme` 与 `Avalonia.Themes.Fluent` 包已完全移除。
- 侧栏歌单使用 Arc `TreeView` 的扁平虚拟化列表；设置页与歌词面板使用 `arc:ScrollArea`。Arc 控件主题由 `UseArcControls()` 提供，Windows 托盘右键菜单由 `Styles/TrayMenuTheme.axaml` 提供。
- ToolTip 使用 `Styles/ToolTipTheme.axaml` 提供 Arc 背景、边框和圆角，避免移除 FluentTheme 后出现无背景提示。

### 9.2 主题选择与持久化

- `AppTheme` 枚举：`System` / `Light` / `Dark`，存入 `config.json` 的 `Theme`；
- `AppearanceService` 映射到 `ArcAppearance` 并调用 `ArcTheme.Apply`，同时同步 `RequestedThemeVariant` 供 Arc 控件使用；
- 启动时从 `SettingsService` 恢复；标题栏快捷按钮与设置页面均可切换并立即保存。

## 10. 启动与单实例

```
Program.Main
├── VelopackApp.Build().Run()          # 安装/更新/卸载钩子
├── SingleInstanceManager.TryAcquireMutex()
│   ├── 失败 → ActivateExistingInstanceAsync()（命名管道通知 + SetForegroundWindow）→ 退出
│   └── 成功 → Avalonia 启动
└── App.OnFrameworkInitializationCompleted
    ├── 构建 DI 容器、主窗口、托盘
    └── 启动命名管道监听
```

- 关闭窗口 = 隐藏到托盘（`Closing` 取消并 `Hide`）；真正退出走托盘 `Exit`；
- Avalonia 12 的 `TrayIcon` 必须加入应用级 `TrayIcon.Icons` 集合才会创建原生通知区域图标；退出时从集合移除并释放。
- 托盘菜单文本随语言切换刷新。

## 11. 测试策略

- 框架：**xunit v3**（Avalonia.Headless.XUnit 12 依赖 v3）；
- **XAML 冒烟测试**：headless 构造真实 `MainWindow`，拦截 "No precompiled XAML" 类回归；
- 设置页面、侧栏 Arc TreeView、歌词 ScrollArea、`ResizeHandle` 与 `ArcTable` 模板加载、横向滚动禁用；
- `AppTheme → ArcAppearance` 映射与 `ArcLanguage` 文化标签映射；
- 英文/中文 resx 键集合一致性；
- 纯逻辑单测：LRC 解析、版本比较、搜索匹配、模型行为；
- 缓存：复合键隔离、迁移、幂等标记；
- IPC：Mutex 行为、管道唤醒回调；
- 后续：引入 Fake 服务（`FakeMusicSource` / `FakeAudioPlayer`）做 ViewModel 级测试（切源、队列、歌词跟随）。

## 12. 已知限制

1. **平台**：NAudio 仅 Windows，`MediaFoundationReader` 依赖 Media Foundation；
2. **发布与更新**：当前 CI、RID、MSI 与更新 feed 仅覆盖 Windows x64 / ARM64；
3. **托盘**：Linux 依赖 StatusNotifierItem / AppIndicator，GNOME 可能需要扩展；
4. **缓存写入已原子化**（临时文件 + 原子替换）；
5. **更新版本比较**依赖程序集版本，需与 CI 的 `-p:Version` 保持一致；
6. 自动更新仅在 Velopack 安装版可用（非安装版抛 `NotInstalledException`，已友好提示）。

完整的资源与平台边界见 [跨平台支持与资源审计](platform-support.md)。

## 13. 与演进路线的关系

- **Phase 2（已完成）**：歌词多行滚动 —— `LyricService` 解析增强 + `LyricsViewModel` + 居中跟随；
- **Phase 3（已完成）**：歌单系统 —— `MusicPlaylist` / `PlaylistLibraryService`，队列与歌单分离，旧队列一次性迁移为「我的收藏」；
- **Phase 4（已完成）**：缓存原子写、`UpdateCache` 时序、托盘兜底、音量写盘防抖、文档收尾。

新增任何数据源/播放引擎，只需实现对应接口并在 `App.axaml.cs` 注册，上层无需改动。
