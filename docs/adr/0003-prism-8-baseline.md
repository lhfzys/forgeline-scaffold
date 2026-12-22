# ADR-0003：采用 Prism 8.1.97（MIT）作为基线

- 状态：Accepted，带 M0-02 验证门
- 日期：2026-12-22

## 背景

Prism 9 改为 Community/Commercial 双许可。个人外包不等于自动符合 Community：许可全文除对个人和实体的收入/开发者数量有限制外，还限制代表不符合资格的实体使用；§4.2(e) 还限制用 Prism 产品制作供他人以编程方式复用的框架/控件/包装器等。一个可复用脚手架不能只靠“个人收入低于 100 万美元”判断合规。

Prism 8.1.97 的 NuGet 包内 `LICENSE` 经检查为标准 MIT；它是最后的 MIT 版本，包目标为 `net5.0-windows7.0`。Prism 9 的精确条款见官方文档与许可 PDF（本仓库不复制全文）。

## 决策

- 采用 **Prism.Wpf / Prism.DryIoc 8.1.97** 作为基线候选，放弃 Prism 9 的新功能以换取许可确定性。
- 先做 M0-02 最小兼容性验证：`.NET 10` + `net10.0-windows` 下模块注册、Region 导航、VM 注入、WPF-UI 主题切换、MediatR 12.4.1 和 Polly 8.9.1 同容器可用。
- 通过后 M0-03 才把正式项目引用固定到 8.1.97；失败则记录阻塞并重新决策，不能自动切到 Prism 9。
- 不以升级 Prism 为主要目标；任何未来升级需新的 ADR 和可用许可记录。

## 验证结果

**部分通过，尚未完成整个验证门（2026-12-22）。**

- M0-02c 已通过：临时工程以中央包管理引用 `Prism.DryIoc 8.1.97`，实际传递 `Prism.Wpf 8.1.97`、`Prism.Core 8.1.97`、`DryIoc.dll 4.7.7`、`Microsoft.Xaml.Behaviors.Wpf 1.1.31`；`net10.0-windows` Debug 构建 0 警告 0 错误。
- `App : PrismApplication` 的 `RegisterTypes`/`CreateShell` 正常启动；`MainWindow` 仅用构造函数接收 `MainWindowViewModel`，VM 再接收 `IGreetingService`；冒烟断言界面 VM 与服务实例都和 `Container.Resolve` 的结果引用一致，说明不是手工 new 的；普通启动可响应、正常退出。
- 同一窗口的 WPF-UI Dark→Light 回归通过，说明 Prism 宿主与 WPF-UI 当前能共存。
- M0-02d 已通过：`SmokeModule : IModule` 由 `ConfigureModuleCatalog` 加入，`RegisterForNavigation` 注册两个视图，`OnInitialized` 首次导航成功；`ContentRegion` 实际 ActiveView 为 FirstPanel → SecondPanel → FirstPanel，三次回调 `Result=true`、`Error=none`，`Region.Views` 从 1 增到 2，同一 MainWindow 保持不变；Dark/Light 回归通过。未使用 WPF-UI 导航服务。
- **尚未验证**：MediatR 12.4.1 与 Polly 8.9.1 在同一组合根注册和解析（M0-02e）。正式 UI 左栏菜单的选中态同步与返回策略属于 M0-05 的正式骨架任务，本 ADR 只验证 Prism 机制本身。M0-02e 通过后，本 ADR 的验证门才算结束。
