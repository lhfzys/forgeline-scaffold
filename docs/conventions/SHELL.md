# Shell、窗口 chrome 与导航约束

> 状态：M0-05 已完成（2026-12-22）。Shell 静态布局、窗口控制、单一 Prism 导航、菜单回写与占位切换均已落地；业务页面/返回栈/缓存/偏好持久化仍未实现。

## 1. 窗口 chrome（标题栏）

- Shell 使用 WPF-UI `FluentWindow`（[MainWindow.xaml](../../platform/hosts/ForgeLine.Desktop/Views/MainWindow.xaml)），**同时**设置 `ExtendsContentIntoTitleBar="True"` 与 `WindowBackdropType="None"`。仅换 `FluentWindow` 而不放 `TitleBar` 会没有窗口按钮、也没有可拖动的标题栏区域（M0-04b 的现象）。
- 标题栏必须是 `ui:TitleBar`（放在主内容列顶部，44px 高），显式启用 `ShowMinimize`、`ShowMaximize`、`ShowClose` 与 `CanMaximize`；不要另造三个 Button 或自己实现拖动逻辑。`TitleBar` 负责原生 `WM_NCHITTEST` 命中（标题栏 → `HTCAPTION`，按钮 → `HTMAXBUTTON` / `HTCLOSE`）。
- 侧栏品牌区不在标题栏命中区内是预期行为；要从标题栏空白处拖动窗口。若将来改变布局，必须保留一块足够大的 `TitleBar` 可拖动区域，并重做窗口三按钮与命中测试验收。
- M0-05a 的验证：CUA 调用 `TitleBarMinimizeButton`/`TitleBarMaximizeButton`/`TitleBarCloseButton`；最大化后窗口等于屏幕工作区 1920×1040、还原为 1280×800、最小化到任务栏、关闭退出。对窗口发送只读 `WM_NCHITTEST` 探查：标题栏 (650,20) 返回 2 (`HTCAPTION`)，最大化按钮区域返回 9 (`HTMAXBUTTON`)，关闭按钮区域返回 20 (`HTCLOSE`)。CUA 在此环境 `systemInput=false`，其后台定向 `drag` 不会触发原生非客户区拖动；**真实鼠标拖动未由自动化验收，需手工确认**。
- **关于焦点时的蓝色外发光/细边**：它不是 ForgeLine 的 XAML 效果（仓库没有 `DropShadowEffect`、`BlurEffect` 或自绘阴影代码），而是 **Windows 11 桌面窗口管理器（DWM）给活动窗口绘制的系统强调色边框**，随系统主题色/个性化设置变化，也会受 Windows 版本影响。它是 OS 外观，不是 `ForgeLine.Brush.*` token，不能作为跨机器可移植的视觉保证；Win10 或关闭相应强调色时可能不出现。若以后需要应用自己控制的边缘光/边框，应单独评估 Win11 的 `DwmSetWindowAttribute` 边框色（或另做自绘方案）并立 ADR，本次未实现。

## 2. 当前布局与 M0-05b 结果

```text
FluentWindow (1280×800, min 1040×680, 默认 Dark)
├─ 左列 236px：Sidebar（Surface.Sidebar）
│  ├─ 品牌区：Apps24 图标 + ForgeLine + INDUSTRIAL WORKSPACE
│  ├─ “WORKSPACE” 小标题
│  ├─ ui:NavigationView：Overview（Home24）/ Device center（DesktopPulse24）
│  └─ 底部：当前主题卡片 + Switch theme 按钮 + “ForgeLine · v0.1 scaffold”
└─ 右列：主区域（Surface.Canvas）
   ├─ 行 0，44px：ui:TitleBar（标题 ForgeLine + 三按钮）
   └─ 行 1：随当前路由变化的页头 + M0-05b 徽标
      ├─ ContentControl x:Name="ContentRegionHost"（空；Prism RegionName=ContentRegion）
      │  ├─ 初始页 OverviewView（启动后由 Prism 导航进入）
      │  └─ DeviceCenterView（点击 Device center 后 SingleActiveRegion 替换旧视图）
      └─ ContentPlaceholder 覆盖层（仅首次导航成功前可见）
```

- [MainWindowViewModel.cs](../../platform/hosts/ForgeLine.Desktop/ViewModels/MainWindowViewModel.cs) 现在只依赖 `ThemeService` 与 `IRegionManager`：既有主题切换，又有唯一导航命令。没有业务数据/设备逻辑。
- 所有自绘区域用 `ForgeLine.Brush.*` 的 `DynamicResource`；WPF-UI `NavigationView`/`TitleBar`/`Button` 的控件外观由 WPF-UI 基础主题负责。默认 Dark 由 App.xaml 的初始合并保证，切换走 [ThemeService](UI_THEME.md)。

## 3. 单一 Prism 导航与菜单回写

- 视图和路由在 [App.xaml.cs](../../platform/hosts/ForgeLine.Desktop/App.xaml.cs) 的 `RegisterTypes` 中显式登记：`RegisterForNavigation<OverviewView>(NavigationRoutes.Overview)`、`RegisterForNavigation<DeviceCenterView>(NavigationRoutes.DeviceCenter)`。路由常量在 [NavigationRoutes.cs](../../platform/hosts/ForgeLine.Desktop/Navigation/NavigationRoutes.cs)，Region 名 `ContentRegion` 只有一个来源。
- 菜单项 `ui:NavigationViewItem` **不设置 `TargetPageType`**，改为 `Command="{Binding NavigateCommand}"` + `CommandParameter="{x:Static navigation:NavigationRoutes.…}"`。WPF-UI 4.3.0 的 `NavigationViewItem.OnClick` 只有在 `TargetPageType != null` 时才调用自己的 `NavigateInternal`；因此这里的点击只触发普通 `ButtonBase.Command`，不会启用 WPF-UI 导航、不会维护第二套返回栈/SelectedItem。
- `IsActive` 是 `NavigationViewItem` 的可写 DP，现以 `Mode=OneWay` 绑定到 `IsOverviewActive` / `IsDeviceCenterActive`；两个属性只由 `_currentRoute` 导出，`_currentRoute` 只在 Prism 导航回调中更新。
- `NavigateCommand` 调用 `IRegionManager.RequestNavigate(ContentRegion, route, callback)`；成功判断使用 `NavigationResult.Result == true`（Prism 8.1.97 的 `NavigationResult` 没有 `Success` 属性，只有 `Result: bool?`、`Error`、`Context`）。成功后更新 `_currentRoute`、页头标题/说明、`IsOverviewActive` / `IsDeviceCenterActive`，并把 `IsContentPlaceholderVisible` 置为 false；失败则不改当前路由、选中态和占位可见性。
- 初始导航在 `MainWindow` 的 `Loaded` 中用 `DispatcherPriority.ContextIdle` 调度 `InitializeNavigation()`（目标 `Overview`），确保 Prism 已完成 Region 创建后才有第一次 `RequestNavigate`，避免在 Region 尚未就绪时导航失败。
- `ContentRegionHost` 仍是空的 `ContentControl`（Prism 8.1.97 的 `ContentControlRegionAdapter` 拒绝初始 Content 非空；M0-05a 首次启动实际抛出过 `RegionCreationException`）。占位层与 Region 分离，`Visibility` 绑定 `IsContentPlaceholderVisible`，首次导航成功后隐藏。
- 当前路由再次被激活时 VM 直接返回（`route == _currentRoute`），不会重复导航；Prism 的 `ContentControl` 单活动 Region 在切换时移除旧视图，实测内容文档树只有当前页文本。
- 没有返回/前进 UI、导航栈 UI、面包屑、缓存或 WPF-UI 导航服务。将来需要返回/层级时仍走 Prism 的 Region 导航/日志，不启用 WPF-UI 自带导航。

### M0-05b 运行验证

- CUA 启动后 UIA 只显示 `OverviewView` 的路由标记与说明，静态 “Preparing content region” 占位不再显示，Overview 是当前高亮项。
- CUA 将焦点放到 Device center 菜单项后按 Enter：`OverviewView` 文本消失，`DeviceCenterView` 文本、Device center 页头/说明出现，Overview 高亮消失、Device center 高亮出现；对当前项再按 Enter 仍只有一个 `DeviceCenterView` 实例。
- 在 Light 主题下重复：路由内容保持、主题切换正常；再激活 Overview 后只显示 OverviewView。关闭 TitleBar 关闭按钮后窗口列表为空、进程无残留。
- 说明：CUA 的坐标 `click` 对 WPF-UI 菜单项只让它获得焦点，当前 `systemInput=false` 的后台输入未产生 `Click`；实际导航用键盘 Enter 激活了同一个 `ButtonBase.Command`。真实鼠标点击菜单尚未自动化实测，需手工确认。

## 4. 尚未验证 / 尚未包含

- 真实鼠标拖动（仅有 HTCAPTION 命中结果与标准 WPF-UI TitleBar 实现；CUA 无系统输入）与真实鼠标点击菜单（上述键盘激活已验证同一 Command）。
- 导航失败时的用户可见错误/日志（当前只保持旧路由与占位可见，无 UI 提示；日志系统未建立）。
- 窗口偏好/主题持久化、窗口位置大小恢复、返回/前进 UI、多显示器/DPI、响应式/紧凑布局、完整键盘可达性、导航缓存/面包屑。
