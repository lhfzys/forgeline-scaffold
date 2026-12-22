# ADR-0003：采用 Prism 8.1.97（MIT）作为基线

- 状态：Accepted；M0-02 验证门已于 2026-12-22 关闭
- 日期：2026-12-22

## 背景

Prism 9 改为 Community/Commercial 双许可。个人外包不等于自动符合 Community：许可全文除对个人和实体的收入/开发者数量有限制外，还限制代表不符合资格的实体使用；§4.2(e) 还限制用 Prism 产品制作供他人以编程方式复用的框架/控件/包装器等。一个可复用脚手架不能只靠“个人收入低于 100 万美元”判断合规。

Prism 8.1.97 的 NuGet 包内 `LICENSE` 经检查为标准 MIT；它是最后的 MIT 版本，包目标为 `net5.0-windows7.0`。Prism 9 的精确条款见官方文档与许可 PDF（本仓库不复制全文）。

## 决策

- 采用 **Prism.Wpf / Prism.DryIoc 8.1.97** 作为基线，放弃 Prism 9 的新功能以换取许可确定性。
- 先做 M0-02 最小兼容性验证：`.NET 10` + `net10.0-windows` 下模块注册、Region 导航、VM 注入、WPF-UI 主题切换、MediatR 12.4.1 和 Polly 8.9.1 同容器可用。
- 通过后 M0-03 才把正式项目引用固定到 8.1.97；失败则记录阻塞并重新决策，不能自动切到 Prism 9。
- 不以升级 Prism 为主要目标；任何未来升级需新的 ADR 和可用许可记录。

## 验证结果

**验证门通过并关闭（2026-12-22）。** 仓库外临时 WPF 工程、检查用控制台与临时截图/包目录已清理；正式代码在 M0-03 以干净的项目结构重建，不把临时工程当作产品代码复制。验证矩阵与正式骨架约束汇总在 [ADR-0005](0005-verified-stack-baseline.md)。

- M0-02c 已通过：临时工程以中央包管理引用 `Prism.DryIoc 8.1.97`，实际传递 `Prism.Wpf 8.1.97`、`Prism.Core 8.1.97`、`DryIoc.dll 4.7.7`、`Microsoft.Xaml.Behaviors.Wpf 1.1.31`；`net10.0-windows` Debug 构建 0 警告 0 错误。
- `App : PrismApplication` 的 `RegisterTypes`/`CreateShell` 正常启动；`MainWindow` 仅用构造函数接收 `MainWindowViewModel`，VM 再接收 `IGreetingService`；冒烟断言界面 VM 与服务实例都和 `Container.Resolve` 的结果引用一致，说明不是手工 new 的；普通启动可响应、正常退出。
- 同一窗口的 WPF-UI Dark→Light 回归通过，说明 Prism 宿主与 WPF-UI 当前能共存。
- M0-02d 已通过：`SmokeModule : IModule` 由 `ConfigureModuleCatalog` 加入，`RegisterForNavigation` 注册两个视图，`OnInitialized` 首次导航成功；`ContentRegion` 实际 ActiveView 为 FirstPanel → SecondPanel → FirstPanel，三次回调 `Result=true`、`Error=none`，`Region.Views` 从 1 增到 2，同一 MainWindow 保持不变；Dark/Light 回归通过。未使用 WPF-UI 导航服务。
- M0-02e 已通过：中央/顶层包新增 `MediatR 12.4.1` 与 `Polly.Core 8.9.1`。把 DryIoc 容器实例注册为 `IServiceProvider`，显式注册 `IMediator/ISender/IPublisher` 和处理器，没有新增第二个容器；`20+22` 请求经同一容器解析 `CompositionProbeHandler` 并返回 42。Polly 显式 retry pipeline 对合成瞬态异常重试 2 次，总尝试 3 次后成功；`ResilienceProbe` 与容器单例引用一致。Debug 构建 0 警告 0 错误；模块/导航与 Dark/Light 回归通过。
- **边界**：正式 UI 左栏菜单的选中态同步与返回策略属于 M0-05；真实 PLC 读取重试属于 M1；本 ADR 只验证技术栈最小组合，不把合成重试当作业务策略。
