# ADR-0005：M0-02 验证后的正式技术栈与组合规则

- 状态：Accepted
- 日期：2026-12-22
- 范围：M0-02 临时烟测已关闭；约束 M0-03 起的正式骨架实现

## 背景

M0-02 用仓库外临时 WPF 工程验证了 .NET 10 上 WPF、WPF-UI、Prism 8.1.97、MediatR 12.4.1、Polly 8.9.1 与中央包管理的最小组合。临时工程与检查用控制台在 M0-02f 已清理；本记录保留可复用的结论，避免以后重新踩坑或误以为所有库功能都已验收。

## 已验证的版本基线

| 技术 | 顶层直接引用 | 实际还原/许可 | 验证结论 |
|---|---|---|---|
| .NET | SDK 10.0.401，`net10.0-windows` | .NET 10 / WPF | 最小工程构建、实际开窗、正常关闭 |
| WPF-UI | `WPF-UI 4.3.0` | MIT；传递 `WPF-UI.Abstractions 4.3.0` | 主题字典加载；同一窗口 Dark↔Light；显式 DynamicResource 文字可读 |
| Prism | `Prism.DryIoc 8.1.97` | MIT；传递 `Prism.Wpf`/`Prism.Core 8.1.97`、`DryIoc.dll 4.7.7`、`Microsoft.Xaml.Behaviors.Wpf 1.1.31` | PrismApplication、组合根、构造注入、模块、Region、导航、回调成功 |
| MediatR | `MediatR 12.4.1` | Apache-2.0；传递 `MediatR.Contracts 2.0.1`、`Microsoft.Extensions.DependencyInjection.Abstractions 8.0.0` | 同一 Prism/DryIoc 容器发送请求并解析处理器，20+22=42 |
| Polly | `Polly.Core 8.9.1` | BSD-3-Clause；net10.0 目标无额外传递依赖 | 同一容器注入 `ResiliencePipeline`，合成操作首次+2 次重试后成功 |

NuGet 版本全部由中央包管理 `Directory.Packages.props` 决定，项目 `PackageReference` 不写 `Version`。正式 M0-03a 才在仓库根写入正式文件；验证时只有临时工程中的中央文件。

## 验证通过的行为

- M0-02a：最小 WPF 工程 Debug 构建 0 警告 0 错误、窗口可见、正常退出。
- M0-02b：WPF-UI 4.3.0 用 `ui:ThemesDictionary`/`ui:ControlsDictionary` 加载；同一窗口 `ApplicationThemeManager.Apply(next, WindowBackdropType.None, true)` 切换 Dark→Light，`ApplicationBackgroundBrush` `#FF202020`→`#FFFAFAFA`；显式 DynamicResource 前景与主按钮在两种主题可读。
- M0-02c：`App : PrismApplication`，`RegisterTypes`/`CreateShell` 正常；`MainWindow(MainWindowViewModel)` 与 `MainWindowViewModel(IGreetingService)` 经容器构造，界面实例与容器解析引用一致；主题回归通过。
- M0-02d：`SmokeModule : IModule` 由 `ConfigureModuleCatalog` 加入；`RegisterForNavigation` 注册两个视图；`OnInitialized` 首次导航成功；`ContentRegion` 的 ActiveView 走 FirstPanel→SecondPanel→FirstPanel，回调 `Result=true`、`Error=none`，`Region.Views` 1→2，同一个 MainWindow 未重建；未使用 WPF-UI 导航服务。
- M0-02e：DryIoc 容器作为 `IServiceProvider`；同一容器显式注册 `IMediator`、`ISender`、`IPublisher` 和 `CompositionProbeHandler`；MediatR 请求返回 42 与正确处理器名；Polly retry pipeline 的合成操作总尝试 3 次后返回 `completed-after-3-attempts`，记录到 attempt 1/2/3；Probe 单例引用一致。构建 0 警告 0 错误，普通启动可响应并正常退出。

## 对正式骨架的约束

1. **一个组合根、一套容器**：Prism/DryIoc 是唯一容器。把 DryIoc 容器实例注册为 MediatR 所需的 `IServiceProvider`，显式登记 `IMediator`、需要的请求处理器及 Polly pipeline；不建第二个 Microsoft DI 容器，不用默认 `AddMediatR` 做全程序集扫描。各模块在自身 `RegisterTypes` 显式登记所需处理器/服务。不要把这套注册散落到 View 或业务类中。
2. **UI 库独立**：`ForgeLine.UI` 只依赖 WPF、WPF-UI 与通用 .NET 库，不引用 Prism、MediatR、Polly、Contracts、Core、驱动或模块。WPF-UI 只负责外观；Prism 负责模块/Region/导航。
3. **主题走显式语义资源**：正式页面与 UI 控件的前景/背景使用 `DynamicResource` 的主题刷子；不依赖 `ui:TextBlock Appearance=Secondary/Tertiary` 的快捷值来保证切换可读。主题资源键和组件矩阵在 M0-04 正式定义与验收。
4. **项目/命名空间避开 `.Wpf` 后缀**：`Wpf.Ui.*` 在根命名空间以 `.Wpf` 结尾时会被 C# 解析到本地子命名空间。正式项目使用 `ForgeLine.UI`、`ForgeLine.Desktop` 等；临时/测试项目也不要以 `.Wpf` 结尾。
5. **Prism 8 的导航以实际结果为准**：`RequestNavigate(..., callback)` 返回 `void`；用 `NavigationResult.Result/Error` 与 `IRegion.ActiveViews` 验证，不以方法返回值冒充成功。模块是编译期已知的扩展单元，不做运行期 DLL 扫描。
6. **Polly 是操作策略，不是自动重试开关**：按操作显式建 pipeline，并明确 `ShouldHandle`、尝试次数、延时/总时限；写操作仍然不自动重试；真实 PLC 读重试、连接监督与超时失效在 M1 设计，不能照搬本步的合成异常策略。
7. **依赖升级有门槛**：MediatR 固定 12.4.1（Apache-2.0），不要无意识升到改为 RPL/商业许可的版本；Prism 保持 8.1.97 MIT，Prism 9 需新的 ADR 与可用许可；新增/升级包同步中央版本文件和许可清单。
8. **从干净骨架开始**：M0-03 新建正式项目、项目引用与测试，不把临时 `ForgeLine.Spike.*` 的探针代码、命名和 `--smoke-*` 逻辑原样搬进产品；需要复用的只是上面这些已验证做法。

## 未验证与限制

- 未验证模块的通知（INotification）、IPipelineBehavior、流式请求、模块参数传递、返回/选中态菜单、权限过滤等高级用法。
- 未验证真实 PLC、数据库、网络、并发、取消、超时失效、连续运行或崩溃恢复；合成的 `TransientProbeException` 与 retry pipeline 不是业务策略。
- 未建立正式测试工程、CI、发布或性能基线；临时烟测的耗时不能当作启动预算。M0-03 起要在正式工程上重新验证构建、边界和未来源码。
- 本记录只覆盖已测试组合的许可与兼容性；不等于对库所有功能、所有目标机或所有许可场景的保证。

## 收口

- 临时验证目录：`%TEMP%\forgeline-m0-02a-wpf`、`forgeline-m0-02b-pkg`、`forgeline-m0-02b-wpf`、`forgeline-m0-02c-prism`、`forgeline-m0-02c-prism-pkg`、`forgeline-m0-02d-regions`、`forgeline-m0-02e-inspect`、`forgeline-m0-02e-inspect-servicecollection`、`forgeline-m0-02e-mediatr-pkg`、`forgeline-m0-02e-mediatr-polly` 已在 2026-12-22 M0-02f 清理。
- 仓库内不保留临时项目、临时源码或生成物；结论与验证摘要见 [学习记录](../LEARNING_LOG.md) 和 [开发执行计划](../DEVELOPMENT_PLAN.md)。
