# ADR-0002：WPF-UI 与 Prism 的 UI 分工

- 状态：Accepted
- 日期：2026-12-22

## 决策

- 使用 WPF-UI 4.3.0（MIT）作为唯一 WPF 控件外观/主题库，不用 MaterialDesign、MahApps 或第二套主题体系。
- WPF-UI 负责窗口、`NavigationView`、基础控件、图标及浅/深外观；**Prism 负责模块、DI、Region 与内容导航**。不启用 WPF-UI 自带的页面导航服务。
- 左侧菜单只作为外观：选择变化调用 Prism 导航，Prism 的导航事件回写选中态。内容进入 Prism Region。
- `ForgeLine.UI` 保存通用语义 token、样式、基础控件和行为；不包含页面业务与领域模型。页面不直接写颜色。
- 默认深色，浅色同等完整，提供 深色/浅色/跟随系统，切换不重启；视觉以参考图的深海军蓝和语义色为起点，不照搬固定像素。
- 背景不透明度优先，不依赖 Mica/亚克力/模糊或持续动画；Win10/Win11 使用同一套可读界面。

## 验证

WPF-UI 4.3.0 包目标包含 `net10.0-windows7.0`；Prism 8.1.97 的 .NET 10 实际兼容性在 M0-02 验证并记录于 ADR-0003。

2026-12-22 M0-02b 仓库外最小烟测：同一窗口用 `ApplicationThemeManager.Apply(theme, WindowBackdropType.None, true)` 从 Dark 切到 Light，实际 `ApplicationBackgroundBrush` 从 `#FF202020` 变为 `#FFFAFAFA`，内容与控件随主题变化，退出码 0。过程中确认两点，正式 UI 必须遵守：

- 临时/测试项目的根命名空间不能以 `.Wpf` 结尾；否则 XAML 生成的无限定 `Wpf.Ui.*` 会被解析成项目子命名空间而编译失败。正式 `ForgeLine.UI` / `ForgeLine.Desktop` 命名避开此后缀。
- 本样例中 `ui:TextBlock` 的 `Appearance="Secondary/Tertiary"` 在浅色切换后仍有浅色文字而不可读；改用 WPF `TextBlock` + 显式 `Foreground="{DynamicResource TextFillColor...Brush}"` 后两主题均完整可读。`ForgeLine.UI` 的主题资源以显式 `DynamicResource` 为准，并需通过主题组件矩阵检查。

本验证只覆盖 WPF-UI 外观与主题切换，不包含页面设计、系统主题监听、完整控件矩阵或正式配色；这些分别属于 M0-04/M2 与后续任务。

2026-12-22 M0-04b 实现：`ForgeLine.UI.Theming.ThemeService` 同时协调 WPF-UI 基础主题（`ApplicationThemeManager.Apply(..., WindowBackdropType.None, true)`）与 `Palette.Dark/Light.xaml` 的字典替换；它位于 UI 库，不依赖 Prism。宿主的 App.xaml 默认合并 WPF-UI Dark 主题/控件字典 + `Palette.Dark`，启动即为深色；唯一主题切换入口是宿主持有的 `ThemeService` 单例，ViewModel 通过命令调用。CUA 实测同一窗口 Dark→Light→Dark，WPF-UI 控件与自有语义刷子同步变化。此验证不含偏好持久化、跟随系统或正式 Shell。

2026-12-22 M0-05b 实现：`NavigationViewItem` 仅作菜单外观——不设 `TargetPageType`，用 `Command` 向 `MainWindowViewModel` 请求 Prism `IRegionManager.RequestNavigate("ContentRegion", route, callback)`；WPF-UI 不会调用自己的 `NavigateInternal`。`IsActive` 单向绑定到由当前路由导出的属性，且当前路由只在 `NavigationResult.Result == true` 后更新；首次导航成功隐藏静态占位。`OverviewView`/`DeviceCenterView` 显式 `RegisterForNavigation`，初始 `Overview` 在窗口 Loaded/ContextIdle 时导航。CUA 验证两页切换与高亮同步，重复激活不叠加；没有返回栈 UI 或 WPF-UI 导航服务。

## 后果

- 避免双路由/双选中态/双返回栈；WPF-UI 升级的导航 API 变化不会破坏页面导航。
- 深浅主题由 `ForgeLine.UI` 统一拥有；其它页面只消费语义资源。
- 图表库和 Skia 运行时后置，不进入 Shell 启动路径。
