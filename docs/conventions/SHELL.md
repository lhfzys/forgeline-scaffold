# Shell、窗口 chrome 与导航约束

> 状态：M0-05a 静态 Shell 已落地（2026-12-22）。菜单仍是外观，页面导航与选中态回写在 M0-05b 完成。

## 1. 窗口 chrome（标题栏）

- Shell 使用 WPF-UI `FluentWindow`（[MainWindow.xaml](../../platform/hosts/ForgeLine.Desktop/Views/MainWindow.xaml)），**同时**设置 `ExtendsContentIntoTitleBar="True"` 与 `WindowBackdropType="None"`。仅换 `FluentWindow` 而不放 `TitleBar` 会没有窗口按钮、也没有可拖动的标题栏区域（M0-04b 的现象）。
- 标题栏必须是 `ui:TitleBar`（放在主内容列顶部，44px 高），显式启用 `ShowMinimize`、`ShowMaximize`、`ShowClose` 与 `CanMaximize`；不要另造三个 Button 或自己实现返回栈/拖动逻辑。`TitleBar` 负责原生 `WM_NCHITTEST` 命中（标题栏 → `HTCAPTION`，按钮 → `HTMAXBUTTON` / `HTCLOSE`）。
- 侧栏品牌区不在标题栏命中区内是预期行为；要从标题栏空白处拖动窗口。若将来改变布局，必须保留一块足够大的 `TitleBar` 可拖动区域，并重做窗口三按钮与命中测试验收。
- M0-05a 的验证：CUA 调用 `TitleBarMinimizeButton`/`TitleBarMaximizeButton`/`TitleBarCloseButton`；最大化后窗口等于屏幕工作区 1920×1040、还原为 1280×800、最小化到任务栏、关闭退出。对窗口发送只读 `WM_NCHITTEST` 探查：标题栏 (650,20) 返回 2 (`HTCAPTION`)，最大化按钮区域返回 9 (`HTMAXBUTTON`)，关闭按钮区域返回 20 (`HTCLOSE`)。CUA 在此环境 `systemInput=false`，其后台定向 `drag` 不会触发原生非客户区拖动；**真实鼠标拖动未由自动化验收，需手工确认**。

## 2. 静态布局（M0-05a）

```text
FluentWindow (1280×800, min 1040×680, 默认 Dark)
├─ 左列 236px：Sidebar（Surface.Sidebar）
│  ├─ 品牌区：Apps24 图标 + ForgeLine + INDUSTRIAL WORKSPACE
│  ├─ “WORKSPACE” 小标题
│  ├─ ui:NavigationView：Overview（Home24，当前 IsActive）/ Device center（DesktopPulse24）
│  └─ 底部：当前主题卡片 + Switch theme 按钮 + M0-05a 标识
└─ 右列：主区域（Surface.Canvas）
   ├─ 行 0，44px：ui:TitleBar（标题 ForgeLine + 三按钮）
   └─ 行 1：Operations overview 页头 + M0-05a 状态徽标
      └─ ContentRegion 宿主 + 独立 ContentPlaceholder 覆盖层
```

- Shell 的 ViewModel 是 [MainWindowViewModel.cs](../../platform/hosts/ForgeLine.Desktop/ViewModels/MainWindowViewModel.cs)：仅静态文字属性、`CurrentThemeText`/`ThemeToggleText` 与 `ToggleThemeCommand`。没有业务数据、没有图表、没有设备逻辑。
- 所有自绘区域用 `ForgeLine.Brush.*` 的 `DynamicResource`；WPF-UI `NavigationView`/`TitleBar`/`Button` 的控件外观由 WPF-UI 基础主题负责。默认 Dark 由 App.xaml 的初始合并保证，切换走 [ThemeService](UI_THEME.md)。

## 3. 菜单与 Prism Region 的边界

- 当前 `ShellNavigation` 设置 `IsHitTestVisible="False"`，只是可观感的静态菜单；两个 `NavigationViewItem` 的 `IsActive="True"` 仅用于显示当前选中外观，**没有绑任何页面或导航**。不要误以为点击菜单已经可切换页面。
- 真正的 `ContentRegion` 宿主是空的 `ContentControl x:Name="ContentRegionHost"`，由 `prism:RegionManager.RegionName="ContentRegion"` 创建 Region；旁边的 `ContentPlaceholder` 是独立覆盖层，不是 Region 的 `Content`。原因：Prism 8.1.97 的 `ContentControlRegionAdapter` 在创建 Region 时若发现 `Content` 非空会抛 `RegionCreationException`（M0-05a 首次启动实际发生过）。
- M0-05b 必须：
  1. 创建并显式注册两个占位视图（Overview、Device center）及它们的导航路由；
  2. 启用菜单输入，把菜单选择/点击作为**请求**交给唯一 Prism 导航；不要启用 WPF-UI 内置导航服务或 `TargetPageType` 双路由；
  3. 导航成功（而不是只点击菜单）后回写选中态；
  4. 首次成功导航时让 `ContentPlaceholder` 隐藏/移除，且避免视图在 Region 中叠加多个实例；
  5. 保留标题栏、主题入口和窗口控制回归验证。
- 当前尚未实现返回/前进 UI、导航日志、缓存策略或面包屑；到 M0-05b 验收时再决定是否需要 M0-05c。

## 4. 本步未验证/未包含

- 真实鼠标拖动（仅有 HTCAPTION 命中结果与标准 WPF-UI TitleBar 实现；CUA 无系统输入）。
- 页面导航、菜单可点击、选中态回写（M0-05b）；未启用 WPF-UI 自身导航。
- 窗口位置/大小持久化、多显示器/Dpi 行为、完整键盘可达性、响应式/紧凑布局。
