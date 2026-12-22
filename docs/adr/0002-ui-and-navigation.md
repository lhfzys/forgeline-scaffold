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

## 后果

- 避免双路由/双选中态/双返回栈；WPF-UI 升级的导航 API 变化不会破坏页面导航。
- 深浅主题由 `ForgeLine.UI` 统一拥有；其它页面只消费语义资源。
- 图表库和 Skia 运行时后置，不进入 Shell 启动路径。
