# TKCode.Arc 重构计划与实施记录

> 项目：MSR Player
> 分支：`refactor/tkcode-arc-ui`
> 更新日期：2026-12-29
> 当前状态：P0–P4 主体完成，P5 回归与发布验证基本完成

## 1. 目标与非目标

### 目标

- 保留现有全部功能与数据链路。
- 将旧三栏布局重构为「标题栏 + 左侧导航 + 主内容 + 正在播放面板 + 底部播放栏」。
- 统一使用 TKCode.Arc 视觉、组件、令牌与 Lucide 图标。
- 保持播放、缓存、歌单存储、更新发布协议不变。

### 非目标

- 不增加专辑封面、收藏、随机播放、拖动排序、迷你模式、全局快捷键等新功能。
- 不重写 `NAudioPlayer`、`CacheService`、`MonsterSirenSource`、`PlaylistLibraryService`、`UpdateService`、`SingleInstanceManager`、`MsrPlayer.ReleaseTool`。
- 不修改 Velopack、GitHub Actions 发布协议或 OSS 回退流程。

## 2. 技术决策

| 项目 | 方案 |
|---|---|
| Avalonia | `12.2.1` |
| 核心控件 | `TKCode.Arc` `1.3.5` |
| 图标 | `TKCode.Arc.Icons.Lucide` `1.3.5` |
| 字体 | Inter + Arc Fonts，保留 Microsoft YaHei UI 中文回退 |
| 主题 | Arc Theme，品牌色 seed `#1DB954` |
| 窗口 | `ArcWindow` + `TitleBar` |
| 歌曲/队列/歌单表格 | `arc:Table` + 自定义 `CellTemplate` |
| 侧栏歌单列表 | `arc:TreeView` 扁平虚拟化列表 + `SelectedItem` / `ItemInvoked` |
| 页面滚动 | `arc:ScrollArea`（设置页、歌词面板） |
| 设置 | 主内容页面，不弹出独立窗口 |

### FluentTheme 移除记录

Arc 文档中没有通用的桌面 `List` 控件；`ListBox` 是 Avalonia 的选择控件，不能与 `Table` 或 `ReorderableList` 直接互换。本次采用功能对等的 Arc 控件完成替换：

| 位置 | 原控件 | 替换方案 | 结果 |
|---|---|---|---|
| `AppSidebar` | `ListBox` | `arc:TreeView` 扁平列表，保留 `SelectedItem` 双向绑定，并用 `ItemInvoked` 处理重复选择导航 | 已移除 |
| `SettingsPage` | `ScrollViewer` | `arc:ScrollArea Orientation="Vertical"` | 已移除 |
| `NowPlayingPanel` | `ScrollViewer` | `arc:ScrollArea Orientation="Vertical"`，继续使用继承的 `Offset` / `Viewport` / `Extent` | 已移除 |

`App.axaml` 中的 `<FluentTheme />` 与 `Avalonia.Themes.Fluent` 包引用均已删除；应用主题完全由 `UseArcControls()` 提供。

## 3. 界面结构

```text
┌──────────────────────────────────────────────────────────────┐
│ ArcWindow + TitleBar                                          │
├───────────────┬───────────────────────────────────┬──────────┤
│ 左侧导航 224px │ 歌曲 / 队列 / 歌单 / 正在播放 / 设置 │ 正在播放 │
│               │                                   │ 320px    │
├───────────────┴───────────────────────────────────┴──────────┤
│ 底部播放栏 88px                                               │
└──────────────────────────────────────────────────────────────┘
```

- 默认窗口：`1240 × 780`。
- 最小窗口：`960 × 640`。
- 宽度 `< 1180px` 时自动收起右侧正在播放面板。
- 主内容区保持至少 `620px`，避免 Arc Table 进入不必要的紧凑布局。
- 搜索框填满工具条可用宽度，并与来源选择器底部对齐。

## 4. 页面与组件

| 模块 | 职责 |
|---|---|
| `SongsPage` | 来源选择、搜索、歌曲 Table、加队列、双击、右键/更多菜单 |
| `QueuePage` | 播放队列、播放、移除、更新缓存、加入歌单 |
| `PlaylistPage` | 歌单重命名、播放全部、载入队列、收藏当前歌曲、删除、条目移除 |
| `NowPlayingPage` | 窄屏下的正在播放与歌词页面 |
| `SettingsPage` | 外观、语言、缓存目录、更新检查与下载进度 |
| `AppSidebar` | 主导航、歌单列表与选择、设置入口 |
| `PlayerBar` | 当前歌曲、播放控制、进度 Seek、音量、循环与缓存模式 |
| `NowPlayingPanel` | 当前歌曲、歌词滚动、当前行高亮、自动跟随 |
| `ArcTable` | Arc Table 适配器，禁用横向滚动条 |

## 5. 功能保留矩阵

| 现有功能 | 新承载位置 | 状态 |
|---|---|---|
| 多数据源切换、实时搜索 | `SongsPage` 工具条 | 已迁移 |
| 歌曲加队列、双击、右键/更多菜单 | `SongsPage` Table 行模板 | 已迁移 |
| 队列播放、移除、更新缓存、加入歌单 | `QueuePage` | 已迁移 |
| 歌单新建、重命名、删除、播放全部、载入队列、收藏当前歌曲 | 侧栏 + `PlaylistPage` | 已迁移 |
| 播放/暂停、上一首/下一首、Seek、音量、循环、缓存模式 | `PlayerBar` | 已迁移 |
| 实时歌词、当前行高亮、自动居中、手动滚动暂停跟随 | `NowPlayingPanel` | 已迁移 |
| System/Light/Dark 主题 | `AppearanceService` + 标题栏/设置页 | 已迁移 |
| 中/英即时切换 | resx + `ArcLanguage` 同步 | 已迁移 |
| 缓存目录选择 | `SettingsPage` | 已迁移 |
| 检查更新、下载安装、进度、更新横幅 | `SettingsPage` + 主窗口横幅 | 已迁移 |
| 托盘、关闭到托盘、单实例唤醒 | `App` + `ArcWindow` | 已验证；Avalonia 12 托盘图标已注册到 `TrayIcon.Icons`，右键菜单使用独立 Arc 主题 |
| Velopack、ReleaseTool、CI 两架构发布 | 发布流程 | 构建已验证，真实更新安装待验证 |

## 6. 阶段计划

| 阶段 | 内容 | 状态 |
|---|---|---|
| P0 | Avalonia 升级、Arc 依赖、测试宿主、最小 Table/ArcWindow/主题/多语言原型 | 已完成 |
| P1 | `AppearanceService`、主题 seed、字体、Lucide、语言同步、旧色板清理 | 已完成 |
| P2 | ArcWindow/TitleBar、侧栏、播放栏、更新提示、Seek 改造 | 已完成 |
| P3 | 歌曲/队列/歌单/正在播放页面、行模板、动态菜单、歌词自动滚动 | 已完成 |
| P4 | 设置页面、空状态、图标、响应式、明暗与中英走查 | 已完成 |
| P5 | 文档、测试、手动 QA、两架构发布构建 | 基本完成 |

## 7. 验证记录

### 自动化

- `dotnet test MsrPlayer.sln -c Release --no-restore`：**108/108 通过**。
- 覆盖 MainWindow、SettingsPage、AppSidebar Arc TreeView、NowPlayingPanel ScrollArea、ArcTable 模板加载。
- 覆盖 `AppTheme → ArcAppearance` 与 `ArcLanguage` 文化标签映射。
- 覆盖中英文 resx 键集合一致性。
- `win-x64` 发布构建成功。
- `win-arm64` 发布构建成功。

### 真实运行

- 946 首歌曲、歌单与队列数据正常加载。
- 搜索、来源切换、双击加队列、动态歌单子菜单正常。
- 设置在主界面切换，不产生新窗口。
- 主题与语言即时切换，重启后恢复。
- 窄窗口自动收起正在播放面板。
- 关闭到托盘后第二次启动恢复同一实例。
- 返回歌曲库后再次点击已选歌单，仍会切换到该歌单页。
- 歌单条目删除按钮命中区域已限制为 54×54，不再覆盖整行。
- 歌曲、队列、歌单行的文字列已拉伸，空白区域双击已验证；歌曲行可加入队列，队列行可切歌。
- 双击统一通过 `DoubleTapBehavior` 转成 `ICommand`，分别绑定 `AddToPlaylistCommand`、`PlayItemCommand`、`PlaylistLibrary.PlayItemCommand` 与 `PlayPlaylistFromSidebarCommand`。
- 侧栏与右侧正在播放/歌词面板分隔条已实测可拖动，宽度分别限制在 `180–360px` 与 `260–520px`。
- 侧栏截断歌单名已绑定完整名称 ToolTip。
- 侧栏歌单行已压缩外层/行内边距与操作按钮尺寸，默认宽度下短歌单名可完整显示。
- 托盘右键菜单的 `MenuFlyoutPresenter` / `MenuItem` 模板已实际生成可视控件。
- ToolTip 已增加 Arc 背景、边框与圆角模板；清空播放队列已通过空队列添加后清空的真实流程验证。
- 清空入口已校正：歌曲库不提供清空；播放队列与歌单页分别在行右键及表头/空白区域提供清空，行右键补齐对应行按钮操作。
- 静音播放缓存曲目正常，进度 Seek 正常。

### 尚未验证

- Velopack 真实安装版更新安装与重启。
- ARM64 真机运行。
- 数千行歌曲列表的长时间滚动性能压测。

## 8. 风险与后续

| 风险 | 对策 |
|---|---|
| Table 自定义行模板在虚拟化/排序下状态丢失 | 已用真实数据与滚动验证；持续关注回归测试 |
| Arc Slider Seek 与旧指针逻辑差异 | 已改为 `BeginUserSeek` / `EndUserSeek` + `ValueCommitted`，真实点击验证通过 |
| 内置控件主题回归 | 已移除 FluentTheme；新增视图统一使用 Arc 控件，XAML 冒烟测试兜底 |
| Avalonia 12 托盘图标不显示 | `TrayIcon` 必须加入应用级 `TrayIcon.Icons` 集合；退出时移除并释放 |
| Windows 托盘右键菜单无模板 | `Styles/TrayMenuTheme.axaml` 提供 `MenuFlyoutPresenter` / `MenuItem` 的 Arc 主题 |
| Table 内置无障碍英文 | 可见文案使用 resx；少量上游硬编码接受或后续反馈 |
| 多语言漏翻 | resx 键一致性测试 + ArcLanguage 单一同步入口 |
| 范围膨胀 | 本计划不增加新功能；新需求另列 |

## 9. 合并策略

1. 基础：Avalonia/Arc 依赖、初始化、测试宿主、主题与语言协调。
2. 外壳：ArcWindow、侧栏、播放栏、更新提示。
3. 页面：歌曲、队列、歌单、正在播放、设置与行模板。
4. 收尾：文档、测试、响应式、视觉与无障碍修复。
