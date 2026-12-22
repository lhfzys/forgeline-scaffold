# ForgeLine 学习记录

> 每完成一个微步骤，在开发看板和详细手册之外，再用通俗语言记下：做了什么、为什么、验证结果、本次要理解的概念、未验证的边界。这里保存的是**可跨电脑恢复的学习摘要**，不替代代码、ADR 或开发计划。

## 2026-12-22

### M0-02a — 最小 WPF 工程

**这一步只回答一个问题：这台电脑上的 .NET 10 SDK 能不能从零构建并运行一个 WPF 窗口？**

本次没有引入 WPF-UI、Prism、MediatR 或 Polly，也没有创建正式项目或修改 [ForgeLine.slnx](../ForgeLine.slnx)。

#### 怎么做的

- 在仓库外 `%TEMP%\forgeline-m0-02a-wpf` 建临时工程 `ForgeLine.Spike.Wpf`（用 `dotnet new wpf` 生成，再改成一个简单界面）。
- SDK：.NET 10.0.401；工程目标：`net10.0-windows`；只使用框架自带的 WPF，不引用任何 NuGet 包。
- 把默认窗口改成显示 `ForgeLine` 和一个标题的简单窗口；没有引入业务、MVVM、导航或主题框架。
- 只做了 Debug 构建和一次真实启动/关闭烟测；没有把它并入正式解决方案，因为这只是验证工具链，不是产品代码。

#### 关键结果

| 项 | 结果 |
|---|---|
| 工程构建 | 还原成功；Debug 构建 0 警告、0 错误 |
| 第三方包引用 | 无 |
| 实际显示窗口 | 观察到 PID 24600 的窗口句柄，标题为 `ForgeLine - M0-02a minimal WPF spike` |
| 窗口响应 | `WaitForInputIdle=True`、`Responding=True` |
| 正常关闭 | 关闭主窗口后进程退出，退出码 0 |
| 起窗观察 | 757 ms；含固定 100 ms 轮询，是 Debug 最小程序的烟测，**不能当正式启动预算基线** |

#### 本步要理解的概念

1. **SDK 风格项目**：`.csproj` 只声明“我要成为什么”（WinExe、哪个目标框架、是否用 WPF），具体编译/还原交给 `Microsoft.NET.Sdk`。`<OutputType>WinExe</OutputType>` 表示桌面程序，不弹控制台窗口。
2. **目标框架与 WPF 开关**：`<TargetFramework>net10.0-windows</TargetFramework>` 明确依赖 Windows；`<UseWPF>true</UseWPF>` 启用 WPF 所需的引用和 XAML 编译。WPF 运行时来自 .NET 桌面运行时，所以这里的“无包引用”并不等于“没有运行时依赖”。
3. **WPF 入口**：`App.xaml` 的 `StartupUri="MainWindow.xaml"` 让应用启动时创建主窗口；`App.xaml.cs` 是 `Application` 的代码后置，`MainWindow.xaml`/`.xaml.cs` 是窗口声明与行为。今天的烟测只验证了这条最基础的启动链。
4. **为什么先验证再搭正式架子**：如果 SDK、WPF 工作负载或运行环境先有问题，马上会在一个可丢弃的临时工程里暴露；不会污染正式解决方案，也不会把 Prism/主题问题混在一起误判。

#### 本步没有验证什么

- 没验证 WPF-UI 4.3.0 的兼容性、资源字典与主题切换。
- 没验证 Prism 8.1.97、DryIoc、模块/Region/导航、MediatR 或 Polly。
- 没验证 Release 启动性能、内存、安装或发布。

**下一微步骤 M0-02b**：在同一个临时工程中加入 WPF-UI 4.3.0，验证深色/浅色主题切换和所需 App 资源，同时保持无 Prism。详见 [M0 手册](iterations/M0.md)。

### M0-02b — WPF-UI 4.3.0 主题与中央包管理

**这一步只回答：WPF-UI 能否在 .NET 10 临时工程中加载，并让同一个窗口在深色和浅色之间切换，文字仍可读？**

本次仍没有引入 Prism、MediatR、Polly，也没有创建正式项目；临时工程仍位于 `%TEMP%\forgeline-m0-02a-wpf`，项目文件名保留 `ForgeLine.Spike.Wpf`，但为避免命名冲突把根命名空间改成了 `ForgeLine.Spike.UiSmoke`。

#### 怎么做的

- 在临时工程目录加 `Directory.Packages.props`：`ManagePackageVersionsCentrally=true`，唯一版本项 `WPF-UI 4.3.0`。
- `.csproj` 只写 `<PackageReference Include="WPF-UI" />`，不写 `Version`。还原后的顶层包只有 WPF-UI 4.3.0，传递依赖为 WPF-UI.Abstractions 4.3.0；这就是“版本集中在中央、项目只声明用什么包”的中央包管理。
- `App.xaml` 合并 `<ui:ThemesDictionary Theme="Dark" />` 与 `<ui:ControlsDictionary />`，窗口用 `ui:FluentWindow`；内容用 `ui:Card`、`ui:Button`、`ui:TextBox` 和 WPF `TextBlock` 展示状态及切换按钮。
- 按钮和测试模式共用同一个 `ToggleTheme()`，内部调用 `ApplicationThemeManager.Apply(next, WindowBackdropType.None, true)`；没有使用 WPF-UI 的导航服务，也没有引入 Prism。
- `--smoke-theme` 只用于自动烟测：同一个窗口从初始 Dark 切换 Light，记录 `ApplicationThemeManager.GetAppTheme()`、读取 `ApplicationBackgroundBrush`，并用 `RenderTargetBitmap` 保存两张内容截图。

#### 关键结果

| 项 | 结果 |
|---|---|
| Debug 构建 | 0 警告、0 错误（包还原后约 13.96 秒，之后增量构建约 1～2 秒） |
| 中央包管理 | 生效；`.csproj` 无 `Version`，`dotnet list package --include-transitive` 显示 WPF-UI 4.3.0 / WPF-UI.Abstractions 4.3.0 |
| 同一窗口初始主题 | `Dark`，`ApplicationBackgroundBrush = #FF202020` |
| 切换后主题 | `Light`，`ApplicationBackgroundBrush = #FFFAFAFA`，`backgroundChanged=True` |
| 窗口退出 | 烟测结束正常退出码 0 |
| 两张内容截图 | 760×480，`theme-initial.png` 与 `theme-toggled.png`；最终版本两主题正文、辅助文字、按钮和输入框均可读 |

#### 本次遇到的真实兼容性问题

1. **命名空间以 `.Wpf` 结尾会与 WPF-UI 冲突。** 最初临时项目名为 `ForgeLine.Spike.Wpf`（根命名空间同名），XAML 生成的类继承写成无限定 `Wpf.Ui.Controls.FluentWindow`；C# 在 `ForgeLine.Spike.Wpf` 命名空间内把 `Wpf` 先解析为项目子命名空间，报 4 个 `CS0234`。把根命名空间改成 `ForgeLine.Spike.UiSmoke` 后 0 错误。这不是版本不兼容，是命名遮蔽问题。
2. **不要只依赖 `ui:TextBlock` 的快捷文字外观来随主题变色。** 第一轮切换后卡片背景已变浅，但 `Appearance="Secondary/Tertiary"` 的文字仍接近白色，截图里消失；延长等待（1000/1500 ms）截图哈希不变，排除了动画时序。改为 WPF `TextBlock` + `Foreground="{DynamicResource TextFillColorSecondaryBrush}"` 后正常。正式 UI 将统一使用显式 `DynamicResource` 语义刷子，并在 M0-04 做逐控件主题检查。
3. **调用主题切换时更新 accent。** 使用 `ApplicationThemeManager.Apply(next, WindowBackdropType.None, true)` 后，浅色主题的主按钮变为可读的深色底白字；只切字典、不刷新 accent 的版本对比度较差。这只是当前 WPF-UI 4.3.0 的观测，正式主题色仍需按参考图重新校准。

#### 本步要理解的概念

1. **外观和业务不是同一层**：WPF-UI 提供 `ThemesDictionary`（颜色/刷子）与 `ControlsDictionary`（控件模板/样式），负责“看起来怎样”；它不知道 ForgeLine 的页面、设备或业务。Prism 之后负责模块、Region 与导航，两者职责不重叠。
2. **静/动态资源决定能否热切换**：`StaticResource` 在加载时取一次值，`DynamicResource` 能在主题字典被替换后重新解析。所以同一个窗口能不改代码地由深变浅，靠的是资源引用随主题更新；若某文字用静态值或控件模板内部固定值，就会留在旧主题颜色。
3. **中央包管理把版本决定集中在一处**：项目只表达依赖关系，版本由 `Directory.Packages.props` 统一决定，避免几十个 csproj 各写各的版本。中央管理本身不提供锁定，后续正式仓库还会在 M0-03 配好构建属性并在需要时引入锁文件/CI 还原检查。
4. **烟测不是产品体验**：这是 WPF-UI 默认浅/深外观的最小验证，不是我们的最终深海军蓝主题，也未覆盖所有控件。正式配色与组件矩阵属于 M0-04/M2。

#### 本步没有验证什么

- 没验证 Prism 8.1.97、DryIoc、模块/Region/导航、MediatR 或 Polly。
- 没验证“跟随系统”主题监听、重启后主题偏好持久化、设计稿配色的对比度、所有控件在两主题下的完整矩阵。
- 没有把临时工程或其中代码纳入正式解决方案。

**下一微步骤 M0-02c**：在同一个临时工程接入 Prism.DryIoc.Wpf 8.1.97，最小 `PrismApplication`/Shell 和构造函数注入，验证 .NET 10 上启动正常；仍不接模块、MediatR 或 Polly。详见 [M0 手册](iterations/M0.md)。

### M0-02c — Prism 8.1.97 宿主、组合根与构造注入

**这一步只回答：Prism 8.1.97 能不能作为 .NET 10 WPF 应用的启动框架，并真正负责创建窗口、ViewModel 和依赖？**

本次仍未接模块、Region、导航、MediatR 或 Polly，未创建正式项目。临时工程继续位于 `%TEMP%\forgeline-m0-02a-wpf`，程序集名保留 `ForgeLine.Spike.Wpf`，根命名空间为 `ForgeLine.Spike.UiSmoke`。

#### 怎么做的

- 在临时 `Directory.Packages.props` 中只增加一行 `Prism.DryIoc 8.1.97`；`.csproj` 只增加无 `Version` 的 `<PackageReference Include="Prism.DryIoc" />`。没有手写 Prism.Wpf/Core 的版本。
- `App.xaml` 的根从 `<Application>` 换成 `<prism:PrismApplication>`，删掉 `StartupUri="MainWindow.xaml"`——窗口不再由 XAML 启动 URI 自动创建，而是由 Prism 的 `CreateShell()` 返回。
- `App.xaml.cs` 继承 `PrismApplication`，只重写两处：
  - `RegisterTypes(IContainerRegistry)`：注册 `IGreetingService → GreetingService`、`MainWindowViewModel`、`MainWindow` 三个单例。
  - `CreateShell()`：返回 `Container.Resolve<MainWindow>()`。
- `MainWindow` 删掉无参构造，只保留 `MainWindow(MainWindowViewModel viewModel)`，构造后把 `viewModel` 赋给 `DataContext`；`MainWindowViewModel` 的唯一构造函数接收 `IGreetingService` 并用它生成欢迎文字。XAML 中标题、说明、欢迎语和组合链都通过 `{Binding ...}` 读取。
- 冒烟模式 `--smoke-theme` 现在同时检查：窗口的 `DataContext` 是 `MainWindowViewModel`；`DataContext` 与 `App.ResolveViewModelForSmoke()` 返回同一对象；VM 内部的 `IGreetingService` 与 `App.ResolveGreetingServiceForSmoke()` 返回同一对象；然后再做一遍 Dark→Light 回归并截图。

#### 关键结果

| 项 | 结果 |
|---|---|
| 中央管理后实际解析的包 | 顶层：Prism.DryIoc 8.1.97、WPF-UI 4.3.0；传递：Prism.Wpf 8.1.97、Prism.Core 8.1.97、DryIoc.dll 4.7.7、Microsoft.Xaml.Behaviors.Wpf 1.1.31、WPF-UI.Abstractions 4.3.0 |
| Debug 构建 | 还原成功；0 警告、0 错误；无 `TypeLoadException`/`MissingMethodException` |
| 宿主创建窗口 | 窗口类型 `ForgeLine.Spike.UiSmoke.MainWindow`；标题 `ForgeLine - M0-02c Prism composition smoke` |
| ViewModel | 类型 `MainWindowViewModel`；`viewModelCameFromContainer=True` |
| 服务注入 | 欢迎语 `Hello from GreetingService - injected by Prism.DryIoc.`；`greetingServiceCameFromContainer=True` |
| 普通启动 | 窗口可见、`Responding=True`、`WaitForInputIdle=True`，关闭退出码 0，无残留进程 |
| 主题回归 | 初始暗色背景 `#FF202020`，切换后亮色背景 `#FFFAFAFA`，`backgroundChanged=True`；最终两张 800×560 截图正文/次要文字可读；烟测退出码 0 |

这次 **0 警告构建 + 实际启动 + 真实数据绑定 + 容器引用一致性 + 主题回归** 共同支持“Prism 8.1.97 在 .NET 10 的本步烟测通过”，但不代表所有 Prism 8 功能都验证过。

#### 本步要理解的概念

1. **谁创建主窗口**：普通 WPF 模板靠 `App.xaml` 的 `StartupUri` 自动创建；Prism 下由 `CreateShell()` 从容器解析 Shell 窗口，窗口所需依赖再由容器按构造函数注入。`StartupUri` 被删除后，启动链才真正经过组合根。
2. **组合根（composition root）**：应用只在一个地方决定接口用哪个实现、对象生命周期怎样。本步只有 `App.RegisterTypes` 做映射；界面和服务不自己 `new` 依赖。以后换成真实服务，只改组合根/模块注册，不改 `MainWindowViewModel` 的用法。
3. **依赖注入通过构造函数**：`MainWindow → MainWindowViewModel → IGreetingService` 是可见的对象图。`RegisterSingleton` 让容器里始终是同一实例；冒烟用 `ReferenceEquals` 验证界面拿到的与容器解析到的是同一对象，避免“看起来像注入、其实是 new 的”假通过。
4. **XAML 绑定与 DataContext**：View 只声明“显示哪个绑定属性”，ViewModel 只提供数据/状态；`DataContext = viewModel` 把两者接上。这里还没有 MVVM 命令、验证或业务逻辑，不能把这次最小绑定当成完整 MVVM 设计。
5. **Prism 启动框架不等于模块化已经完成**：这一步只验证宿主与 DI；模块是下一微步骤才加入，Region/导航之后才是真正页面扩展的入口。

#### 本步没有验证什么

- 没验证 Prism 模块加载、Region、导航、导航日志/选中态、模块间通信。
- 没验证 MediatR 12.4.1、Polly 8.9.1 在当前容器中的注册和解析路径。
- 没验证完整正式项目结构、UI 库项目边界、异常处理/日志或启动性能基线。
- `IGreetingService`、`MainWindowViewModel` 等只是临时烟测对象，不进入正式命名空间或项目。

**下一微步骤 M0-02d**：在同一个临时工程注册一个最小 Prism 模块，把两个内容放入 Region 并用 Prism 导航切换，验证模块/Region/导航的协作；仍不接 MediatR 或 Polly。详见 [M0 手册](iterations/M0.md)。

### M0-02d — Prism 模块、Region 与导航

**这一步只回答：页面内容能不能不写死在主窗口里，而是由一个编译期已知的 Prism 模块注册、放进 Region，再由 Prism 导航切换？**

本次仍不接 MediatR、Polly，正式解决方案仍为空；全部改动仍在仓库外临时工程 `%TEMP%\forgeline-m0-02a-wpf`。

#### 怎么做的

- 新增 `SmokeModule : IModule`。`App.ConfigureModuleCatalog(IModuleCatalog)` 用 `moduleCatalog.AddModule<SmokeModule>()` 把它加入模块目录。
- 模块的 `RegisterTypes(IContainerRegistry)` 用 `RegisterForNavigation<FirstPanelView>("FirstPanel")`、`RegisterForNavigation<SecondPanelView>("SecondPanel")` 注册两个导航目标；`OnInitialized(IContainerProvider)` 解析 `IRegionManager` 并发起首次导航到 `FirstPanel`。没有在模块里直接 `new` 视图或窗口。
- `MainWindow.xaml` 增加 `ContentControl prism:RegionManager.RegionName="ContentRegion"`，它是 Prism 的内容槽；两个按钮在代码后置中调用 `IRegionManager.RequestNavigate(ShellRegions.Content, target, callback)`，没有使用 WPF-UI 的导航服务。
- 新增两个最小 `UserControl`：`FirstPanelView` 与 `SecondPanelView`，XAML 只用 WPF-UI 的主题刷子显示标题和说明；视图本身不依赖 MainWindow。
- `NavigationProbe` 单例记录模块初始化和导航回调；Shell 导航后根据 `region.ActiveViews` 当前类型回写按钮主/次外观与状态文字。它就是这次烟测的诊断探针，不是正式产品组件。
- `--smoke-regions` 烟测按 `FirstPanel → SecondPanel →（切换轻主题）→ FirstPanel` 走一遍，记录 Region.ActiveViews、NavigationResult、View 计数、容器对象一致性和主题背景，并保存四张截图。

#### 关键结果

| 项 | 结果 |
|---|---|
| Debug 构建 | 0 警告、0 错误 |
| 模块初始化事件 | `module.OnInitialized`，随后首次导航 `target=FirstPanel; success=True; error=none` |
| Region | `regionExists=True`，名称为 `ContentRegion`，由 `ContentControl` 的 Prism 附加属性创建 |
| 实际 ActiveView | 初始 `FirstPanel` → 切到 `SecondPanel` → 切回 `FirstPanel` |
| 导航回调 | 三次均为 `success=True; error=none` |
| Region.Views 数量 | 初始 1 → 最终 2，两个视图在同一个 Region 中复用；窗口实例没有重建 |
| 导航/DI 回归 | 界面 ViewModel 与 `IGreetingService` 仍和容器解析结果引用一致 |
| 主题回归 | Dark `#FF202020` → Light `#FFFAFAFA`；四张 880×620 截图内容/文字/选中按钮状态可读 |
| 普通启动 | 窗口可见、`Responding=True`、`WaitForInputIdle=True`，正常关闭退出码 0，无残留进程 |

#### 本步要理解的概念

1. **模块是有边界的注册单元**：`IModule.RegisterTypes` 声明“我提供哪些页面/服务”，`OnInitialized` 做该模块的初始化动作。模块不是另一个进程或另一个窗口；它只是让 Page/ViewModel/功能可以被独立添加。正式项目先采用随程序编译的模块，不做磁盘 DLL 扫描。
2. **Region 是动态内容槽**：主窗口只声明一个 `ContentControl` 作为 `ContentRegion`，并不认识 FirstPanel/SecondPanel 的具体类型。谁放进去、何时换掉，由 Region/导航机制决定，所以 Shell 不需要随着每个页面修改。
3. **Prism 导航是“目标名 → 已注册视图”的解析**：模块先在容器里登记导航目标，`RequestNavigate` 再按目标名创建/激活视图；`ActiveViews` 是验证“实际显示的是谁”的可靠来源。不能只看按钮文字或当前变量。
4. **模块初始化和导航结果不是同一个概念**：`OnInitialized` 只代表模块被启动；是否导航成功还要看 `NavigationResult` 与实际 ActiveView。Prism 8 的带回调 `RequestNavigate` 返回 `void`（见下），不能把返回值当成功布尔值。
5. **WPF-UI 仍然是外观层**：本次按钮用了 WPF-UI 外观，但切换内容只走 Prism；没有引入 WPF-UI 自己的导航服务，避免以后出现两套选中态/返回栈。

#### 本步发现的 API 细节

- 第一次构建时把 `IRegionManager.RequestNavigate(..., callback)` 当成会返回 `bool`，编译报 `CS0815`（不能把 void 赋给变量）；Prism 8.1.97 的该重载返回 `void`。改成在回调中记录 `NavigationResult.Result`/`Error`，并另外读取 `IRegion.ActiveViews` 验证实际结果。这比依赖返回值更可靠。

#### 本步没有验证什么

- 没验证 MediatR 12.4.1 的请求/处理器/管道注册与解析，也没验证 Polly 8.9.1。
- 没验证正式导航服务抽象、左侧菜单、返回/前进日志、权限过滤或参数传递；这里只验证 Prism 模块/Region/导航基本链路。
- 没验证正式 `ForgeLine.UI`、`ForgeLine.Desktop`、测试项目或发布。

**下一微步骤 M0-02e**：在同一个组合根分别验证 MediatR 12.4.1 请求/处理器和 Polly 8.9.1 resilience pipeline；不引入业务、PLC 或外部服务。详见 [M0 手册](iterations/M0.md)。

### M0-02e — MediatR 12.4.1 与 Polly 8.9.1 共用组合根

**这一步只回答：MediatR 的请求/处理器和 Polly 的重试管道，能不能与 Prism 共用同一个 DryIoc 容器，而不是偷偷建出第二套依赖注入？**

本次仍是仓库外临时工程 `%TEMP%\forgeline-m0-02a-wpf`，没有创建正式项目、没有业务或 PLC 代码。

#### 怎么做的

- 在临时 `Directory.Packages.props` 中央增加 `MediatR 12.4.1`、`Polly.Core 8.9.1`；`.csproj` 的 `PackageReference` 只写包名。还原结果顶层为 MediatR 12.4.1、Polly.Core 8.9.1、Prism.DryIoc 8.1.97、WPF-UI 4.3.0；MediatR 传递 MediatR.Contracts 2.0.1、Microsoft.Extensions.DependencyInjection.Abstractions 8.0.0。Polly.Core 8.9.1 有 net10.0 目标，无传递依赖。
- **没有使用 `services.AddMediatR(...)` 的默认程序集扫描。** 先用一个仓库外小检查程序确认该扩展的核心注册很少：IMediator、ISender、IPublisher、INotificationPublisher 与扫描出的处理器。为了让 MediatR 在现有容器中工作，本步直接显式注册它需要的对象。
- DryIoc 4.7.7 的容器本身实现 `System.IServiceProvider`。在 `App.RegisterTypes` 里通过 `DryIocContainerExtension.Instance` 把它注册为 `IServiceProvider` 实例，再在同一容器注册 `IMediator → Mediator`、`ISender`/`IPublisher`（工厂解析 IMediator）、以及唯一的 `IRequestHandler<CompositionProbeRequest, CompositionProbeResponse> → CompositionProbeHandler`。没有创建第二个 `ServiceCollection` 最终容器。
- 新增合成请求：`CompositionProbeRequest(20, 22)`，由 `CompositionProbeHandler` 返回 `CompositionProbeResponse(Sum=42, HandlerName="CompositionProbeHandler")`。这部分只是烟测，不是业务。
- Polly 显式构建管道：`ResiliencePipelineBuilder().AddRetry(new RetryStrategyOptions { MaxRetryAttempts = 2, Delay = 10ms, BackoffType = Constant, ShouldHandle = PredicateBuilder.Handle<TransientProbeException>() }).Build()`，作为实例注册到同一容器。`ResilienceProbe` 单例接收 `ResiliencePipeline`，让操作前两次抛 `TransientProbeException`、第三次成功；每轮记录 `polly.attempt=N`。
- `--smoke-mediatr-polly` 烟测同时回归 DI、模块/导航、主题，并用容器对照验证 `ResilienceProbe` 单例引用一致。

#### 关键结果

| 项 | 结果 |
|---|---|
| Debug 构建 | 还原成功；0 警告、0 错误 |
| MediatR 请求 | `20 + 22 = 42`；`HandlerName=CompositionProbeHandler`；`compositionPassed=True` |
| Polly 尝试次数 | 3（首次 + 2 次重试）；前两次合成瞬态异常、第三次成功 |
| Polly 结果 | `completed-after-3-attempts`；事件包含 `polly.attempt=1/2/3`、`polly.operation.completed` |
| 容器一致性 | ViewModel、`IGreetingService`、`ResilienceProbe` 均与容器解析结果引用一致；未创建第二容器 |
| 回归 | Region：FirstPanel → SecondPanel → FirstPanel 成功；Dark `#FF202020` → Light `#FFFAFAFA`；四张 900×720 截图文字/状态可读 |
| 普通启动 | 窗口可见、`Responding=True`、`WaitForInputIdle=True`，正常关闭退出码 0，无残留进程 |

#### 本步要理解的概念

1. **MediatR 的 `Mediator` 依赖 `IServiceProvider`，不是依赖某个特定的 DI 包**：它从传入的 provider 解析 `IRequestHandler<TRequest,TResponse>` 等对象。DryIoc 容器既然实现了 `IServiceProvider`，就可以让 MediatR 继续使用 Prism 的同一容器，避免出现“两个容器各自一份单例”的类型/生命周期错乱。
2. **显式注册 vs 程序集扫描**：`AddMediatR(cfg => cfg.RegisterServicesFromAssemblies(...))` 方便，但会启动时反射扫描并依赖 Microsoft DI 的服务集合模型。本步选择把需要的 handler 明确登记，数量可控、启动路径可预测，也符合暂不做运行期插件/全程序集扫描的边界。将来模块应在自己的 `RegisterTypes` 显式登记请求处理器，而不是让 Mediator 自己扫全仓。
3. **重试次数是“额外尝试”**：`MaxRetryAttempts=2` + 首次尝试 = 总尝试 3 次。`ShouldHandle` 让策略只处理声明过的 `TransientProbeException`，不是无差别吞掉所有异常。
4. **Polly 是操作内的策略，不是架构的自动修复器**：这只证明“合成操作失败两次后成功”。真实 PLC 读重试、总时限、超时失效通道与写不重试要在 M1 单独设计。写超时结果未知，仍绝不自动重试；连接故障的循环恢复由连接监督器负责，不把 Polly 重试套在每一层。

#### 本步没有验证什么

- 没验证 MediatR 通知（`INotification`）、流式请求、管道行为（`IPipelineBehavior`）、预/后处理器、异常行为或模块自行登记处理器。
- 没验证真实 PLC、数据库或外部服务；没验证超时/取消/并发访问下的 Polly 行为，也没有把合成的 retry pipeline 当成正式业务策略。
- 没验证正式项目中的中央包管理文件/构建属性、测试工程或发布。

**下一微步骤 M0-02f（收尾）**：将本阶段实际版本、结论、限制与后续规则整合到 ADR/计划，删除仓库外临时 spike 与检查用控制台，提交结果，关闭 M0-02 验证门；之后才进入 M0-03 正式项目骨架。详见 [M0 手册](iterations/M0.md)。

### M0-02f — 验证收口、ADR 汇总与清理

**这一步只回答：M0-02 的实验已经完成，哪些结论要带进正式工程，哪些临时东西必须丢掉？**

#### 做了什么

- 新增 [ADR-0005：M0-02 验证后的正式技术栈与组合规则](adr/0005-verified-stack-baseline.md)，把实际版本、已验证行为、对 M0-03 的约束和未验证边界集中记录。
- 将 [ADR-0003](adr/0003-prism-8-baseline.md) 的验证门标记为关闭；临时 spike 清理完成，正式项目从干净文件开始。
- 将 M0-02 标为 `[x]`，把下一步 M0-03 拆为 M0-03a（仓库级构建/包基线）、M0-03b（`ForgeLine.UI` 独立骨架）、M0-03c（`ForgeLine.Desktop` 正式宿主）。
- 删除 `%TEMP%` 下 10 个明确的临时目录：主 spike 工程、包检查解压目录、各步截图/结果目录和 MediatR 检查用控制台。删除前确认没有 `ForgeLine.Spike.Wpf` 进程，删除后复查无匹配目录；仓库内原本没有临时项目/生成物。
- 没有修改 `ForgeLine.slnx` 的项目列表，也没有把临时代码复制进正式仓库；这一步只产生/更新文档。

#### 收口后的状态

| 项 | 状态 |
|---|---|
| M0-02a～M0-02e | 全部通过，证据与限制已写入文档 |
| 临时 spike、检查控制台、临时截图 | 已删除，无残留进程/目录 |
| 正式代码项目 | 仍未创建（下一步 M0-03a 建构建/包基线） |
| 正式解决方案 | 仍为空解决方案 |
| 下一任务 | M0-03a：`.editorconfig`、`Directory.Build.props`、`Directory.Packages.props` |

#### 本步要理解的概念

1. **验证代码与产品代码的使命不同**：spike 用最少代码回答“这条路能不能走通”，可以有探针、截图和临时类名；产品代码需要清楚边界、测试和可维护性。验证结束后把规则写进 ADR，把验证物清理掉，避免临时实现变成事实标准。
2. **决策的载体是 ADR，不是聊天**：以后另一台电脑或另一位协作者先读 ADR-0005，就能知道哪些版本固定、为什么不用第二套 DI、为何写不重试；聊天记录和临时工程都不是长期知识库。
3. **中央包管理也要从正式结构开始**：临时 spike 的 `Directory.Packages.props` 已随临时目录删除；M0-03a 要在正式仓库根重新写一份，并让正式项目的 `PackageReference` 不带版本。不要把“验证过”误当成“正式文件已经存在”。
4. **收口也是任务**：只完成技术实验但留下临时目录、含糊状态和过期文档，会让下一步和换电脑都付出隐性成本。标记完成必须同时更新看板、证据、决策和清理结果。

**下一步 M0-03a**：在正式仓库根建立构建与中央包管理基线（`.editorconfig`、`Directory.Build.props`、`Directory.Packages.props`），暂不创建应用项目。详见 [M0 手册](iterations/M0.md)。

### M0-03a — 正式仓库级构建与中央包管理基线

**这一步只回答：在创建第一个正式项目之前，整个仓库共享的语言设置、警告策略和 NuGet 版本应放在哪里？**

本次没有创建或加入任何项目，`ForgeLine.slnx` 仍是空解决方案。

#### 做了什么

- `.editorconfig`：UTF-8、文件末尾换行、去行尾空白、缩进 4 空格；C#/XAML/项目文件 CRLF，JSON/YAML/Markdown LF；设置 Sorted usings、file-scoped namespace、大括号等偏好为 `suggestion`（不是强制阻断）。Markdown 保留行尾空白，因为有些 Markdown 语法依赖它。
- `Directory.Build.props`：
  - `LangVersion=latest`、`Nullable=enable`、`ImplicitUsings=enable`；
  - `TreatWarningsAsErrors=true`（正式代码默认零警告）；
  - `Deterministic=true`；
  - `RestorePackagesWithLockFile=true`；
  - 仅当环境变量 `CI=true` 时：`RestoreLockedMode=true`、`ContinuousIntegrationBuild=true`。
  - **不写 `TargetFramework`/`UseWPF`**：各项目只声明自己需要的框架和 SDK 能力，避免未来纯 .NET 项目被迫依赖 WPF/Windows。
- `Directory.Packages.props`：`ManagePackageVersionsCentrally=true`，登记四个已验证顶层版本：`WPF-UI 4.3.0`、`Prism.DryIoc 8.1.97`、`MediatR 12.4.1`、`Polly.Core 8.9.1`。正式项目的 `PackageReference` 之后只能引用不带 `Version` 的包名。
- 新增 [BUILD.md](conventions/BUILD.md)，说明三个文件各自负责什么、为什么警告按错误、锁文件开关、包升级步骤、许可限制以及临时 spike 不得沿用正式中央文件。

#### 验证结果

| 验证 | 结果 |
|---|---|
| XML 语法 | 两个 props 文件可解析 |
| MSBuild 实际求值 `Directory.Build.props` | `LangVersion=latest`、`Nullable=enable`、`ImplicitUsings=enable`、`TreatWarningsAsErrors=true`、`Deterministic=true`、`RestorePackagesWithLockFile=true` |
| CI 条件属性（临时设 `CI=true` 求值后移除） | `RestoreLockedMode=true`、`ContinuousIntegrationBuild=true` |
| 中央包项实际求值 | `ManagePackageVersionsCentrally=true`；4 个 `PackageVersion` 版本与 ADR-0005 一致 |
| 空解决方案 | `dotnet build ForgeLine.slnx`：0 错误、1 个“找不到可还原的项目”的预期警告；`dotnet sln list` 无项目 |
| 项目创建情况 | 无 `.csproj`、无 `obj/`、无 `packages.lock.json`（首个正式项目建立后才会生成锁文件） |

#### 本步要理解的概念

1. **`Directory.Build.props` 是 MSBuild 的“仓库默认属性”**：项目从所在目录向上找同名文件并自动导入。适合 `Nullable`、语言版本、确定性等“所有项目都一样”的设置；不适合把 WPF/Windows 这种项目级目标框架强加给所有项目。
2. **`Directory.Packages.props` 是 NuGet 的“唯一版本表”**：文件里的 `<PackageVersion>` 只声明版本；项目里的 `<PackageReference>` 只声明“我依赖哪个包”。`ManagePackageVersionsCentrally=true` 打开该机制，版本升级时只改一个地方，避免每个项目各写一份、逐渐漂移。
3. **中央版本表 ≠ 锁文件**：中央表决定“允许用哪个版本”；`RestorePackagesWithLockFile` 之后为每个项目生成 `packages.lock.json`，把整个还原图（包括传递依赖）固定下来；CI 的 `RestoreLockedMode` 在版本漂移时直接失败，而不是悄悄更新。两件事要同时做才可靠。
4. **警告策略也是架构选择**：`TreatWarningsAsErrors` 让可空引用、过时 API、包兼容等警告在本地就阻断，而不是等发布后才发现。代价是要以“修复根因”为先；确实要禁止某条警告时必须有明确理由和最小范围。
5. **基础文件不是项目文件**：这一步没有任何程序集生成；中央包管理是否真的在真实项目中生效、锁文件能否生成，要在下一步创建 `ForgeLine.UI` 并用 `dotnet restore/build` 实测，不能把 MSBuild 求值当作 NuGet 还原验证。

#### 本步没有验证什么

- 没有用真实 `.csproj` 执行 NuGet restore/build，也不应声称锁文件已经生成或中央版本已被 NuGet 强制消费；这属于 M0-03b 的首个验证点。
- 没有运行 `dotnet format` 或验证 `.editorconfig` 在所有编辑器中的实际格式化效果；多数 C# 风格规则只是 `suggestion`。
- 没有建立 CI/分支保护或发布流程；`CI=true` 属性只做了本地求值验证。
- 本步只写正式仓库根，不创建项目、业务代码或测试工程。

**下一步 M0-03b**：创建 `platform/ui/ForgeLine.UI` WPF 类库骨架，通过中央包管理只引用 WPF-UI，加入 `ForgeLine.slnx`，用真实还原/构建验证基线，并检查项目边界与首个 `packages.lock.json`。详见 [M0 手册](iterations/M0.md)。

### M0-03b — 独立 ForgeLine.UI 类库、中央包管理实测与统一产物目录

**这一步回答两件事：第一，正式项目真的能无版本号地消费中央包管理吗？第二，构建产物能不能都放在仓库根，而不是散落各子项目？**

#### 做了什么

- 在仓库根 [Directory.Build.props](../Directory.Build.props) 增加：
  - `<UseArtifactsOutput>true</UseArtifactsOutput>`
  - `<ArtifactsPath>$(MSBuildThisFileDirectory)artifacts</ArtifactsPath>`
  这样所有正式项目遵循 SDK 的 artifacts 输出布局，但项目之间用项目名隔离。
- 新建 `platform/ui/ForgeLine.UI/ForgeLine.UI.csproj`：
  - SDK `Microsoft.NET.Sdk`，`TargetFramework=net10.0-windows`，`UseWPF=true`，默认类库 `OutputType`；
  - 唯一包引用 `<PackageReference Include="WPF-UI" />`，**无 Version**；
  - 无任何 `ProjectReference`，不引用 Prism、MediatR、Polly、Core、Contracts、驱动或模块；
  - `Properties/AssemblyInfo.cs` 只写 WPF 库的资源查找标记 `ThemeInfo(ResourceDictionaryLocation.None, ResourceDictionaryLocation.SourceAssembly)`，这是以后放主题资源的基础声明，不含业务/主题实现。
- 用 `dotnet sln ForgeLine.slnx add platform\ui\ForgeLine.UI\ForgeLine.UI.csproj` 加入解决方案；SDK 自动在 `.slnx` 生成 `/platform/` → `/platform/ui/` 解决方案文件夹并挂上项目。
- 同步更新 [BUILD.md](conventions/BUILD.md)，记录目录规则、实测命令与锁文件。

#### 真实还原与构建结果

| 验证 | 实际结果 |
|---|---|
| `dotnet restore ForgeLine.slnx` | 成功，耗时约 2.46 秒；发生真实还原 |
| 中央包管理 | `.csproj` 没有 `Version`，NuGet 仍解析为顶层 `WPF-UI 4.3.0`，传递 `WPF-UI.Abstractions 4.3.0`；无 Prism/MediatR/Polly/Core/Contracts 依赖 |
| 锁文件 | 生成 `platform/ui/ForgeLine.UI/packages.lock.json`（version 2，目标 `net10.0-windows7.0`；Direct WPF-UI 4.3.0、Transitive WPF-UI.Abstractions 4.3.0，含 contentHash） |
| 锁定还原 | 临时设 `CI=true` 后 `dotnet restore ForgeLine.slnx --locked-mode` 成功（0 错误） |
| Debug 构建 | 0 警告 0 错误；输出 `artifacts/bin/ForgeLine.UI/debug/ForgeLine.UI.dll`（另有 deps.json、pdb） |
| Release 构建 | 0 警告 0 错误；输出 `artifacts/bin/ForgeLine.UI/release/ForgeLine.UI.dll` |
| 中间文件 | `artifacts/obj/ForgeLine.UI/debug/`、`.../release/`；项目目录下没有 `bin/`、`obj/` |
| Git 卫生 | `git check-ignore -v` 确认 `artifacts/bin/...` 与 `artifacts/obj/...` 均被 `artifacts/` 规则忽略；`packages.lock.json` 未被忽略，应入库 |
| 方案内容 | `.slnx` 只有 `/platform/ui/ForgeLine.UI/ForgeLine.UI.csproj`；无其他项目 |

#### 为什么不在仓库根直接放一个扁平的 `bin/Release`

把所有子项目的产物直接扔进同一个 `bin/Release` 也能启动某些桌面程序，但很快会遇到三类问题：

1. **命名冲突**：不同项目的依赖版本、同名资源或测试程序集可能写到同一文件；后编译的项目覆盖先编译的项目。
2. **旧文件污染**：共享目录里残留的上一个版本 DLL/资源会让本地“看起来能跑”，干净电脑或 CI 却不一定；清理也很难判断哪些文件属于哪个项目。
3. **测试/工具混入**：测试宿主、分析器、覆盖率产物与产品发布物混在同一层，不利于打包和发布检查。

所以采用“**集中到仓库根、按项目和配置隔离**”：`artifacts/bin/ForgeLine.UI/debug/`、`artifacts/bin/ForgeLine.UI/release/`。这既满足“不要在子项目里散落 bin”，也避免参考项目式扁平共享目录带来的维护成本。以后发行包或发布目录由 M3 脚本单独生成/选择，不把开发产物目录当发布目录。

#### 本步要理解的概念

1. **包引用 vs 项目引用**：`PackageReference Include="WPF-UI"` 是 NuGet 包依赖；`ProjectReference` 才把另一个本项目程序集连进来。`ForgeLine.UI` 目前只依赖 WPF-UI，没有项目间依赖，因此它天然独立。
2. **中央包管理真的生效了**：`.csproj` 没有版本号，但 `packages.lock.json` 的 Direct 项和 `dotnet list package` 都指向 4.3.0/4.3.0；这比只看配置文件有效更可靠。锁文件中的 `requested: [4.3.0, )` 是还原记录，实际固定版本由 `resolved` 和 contentHash 给出。
3. **锁文件与中央版本表是两层保障**：中央表决定选哪个版本，锁文件固定这一次实际还原出的完整图（含传递依赖）。CI 的 locked restore 会阻止“中央表未改但依赖图漂移”。
4. **SDK artifacts 输出是仓库级配置**：`UseArtifactsOutput` 与 `ArtifactsPath` 在根 props 里，项目只正常编译就自动进 `artifacts/`。项目不要单独再写 `OutputPath` 覆盖，否则会重新分裂输出目录。
5. **`ThemeInfo` 是 WPF 资源元数据**：它告诉 WPF 主题资源应在哪个程序集里找；`SourceAssembly` 表示本程序集可提供主题资源字典。这里只是为 `ForgeLine.UI` 作为独立 WPF UI 库打基础，具体主题/颜色/控件在 M0-04 才实现。

#### 本步没有验证什么

- `ForgeLine.UI` 目前没有主题资源、控件或具体类，只是可构建的独立类库骨架；不要把它称为“UI 库功能完成”。
- 没有 Desktop 宿主，因此只验证了类库构建，没有启动界面、运行时资源字典加载或发布。
- 没有测试项目/CI；`CI=true` 只用于本地验证锁定还原与确定性构建属性。
- 构建输出为 SDK 默认布局；`artifacts/` 被忽略，换电脑后需通过 restore/build 重建，不随 Git 同步。

**下一步 M0-03c**：创建 `platform/hosts/ForgeLine.Desktop` WPF WinExe 正式宿主骨架，引用 `ForgeLine.UI` 和 Prism.DryIoc/MediatR/Polly.Core，建立最小正式组合根与空壳启动，再做构建和启停冒烟。详见 [M0 手册](iterations/M0.md)。

### M0-03c — 正式 ForgeLine.Desktop 宿主、组合根与空壳启动

**这一步回答：从正式的、干净的仓库文件出发，能不能得到一个由 Prism 组合根真正创建出来的 WPF 桌面宿主，并且构建产物按约定集中到 `artifacts/`？**

本次没有复制 M0-02 的探针、`--smoke-*` 参数或临时演示 UI；没有加入业务模块、MediatR 处理器或 Polly 策略。

#### 做了什么

- 新建 `platform/hosts/ForgeLine.Desktop/ForgeLine.Desktop.csproj`：
  - `OutputType=WinExe`、`TargetFramework=net10.0-windows`、`UseWPF=true`；
  - 唯一 `ProjectReference` 指向 `platform/ui/ForgeLine.UI/ForgeLine.UI.csproj`；
  - 顶层 `PackageReference`（均不写 `Version`）：`Prism.DryIoc`、`MediatR`、`Polly.Core`；`WPF-UI` 不直接声明，由 UI 项目传递；
  - 公共 `Nullable`、`ImplicitUsings`、`TreatWarningsAsErrors`、锁文件与 artifacts 输出均继承根配置。
- `App.xaml` 根类型为 `prism:PrismApplication`，不设 `StartupUri`；`App.xaml.cs` 重写：
  - `CreateShell()` → `Container.Resolve<MainWindow>()`；
  - `RegisterTypes(IContainerRegistry)` → 注册 `MainWindowViewModel` 与 `MainWindow` 两个单例。当前没有其他服务可注册，所以只做这两项。
- `Views/MainWindow.xaml` 是最小普通 WPF 窗口（尚未套 WPF-UI 主题/自定义 Shell），`Title="{Binding Title}"`，内容绑定标题和副标题；`MainWindow(MainWindowViewModel viewModel)` 只保留构造函数注入并设置 `DataContext`；`MainWindowViewModel` 只提供 `Title`/`Subtitle` 两个只读属性。
- 用 `dotnet sln ForgeLine.slnx add` 将项目挂到解决方案的 `/platform/hosts/` 文件夹。还原后生成 Desktop 的 `packages.lock.json`。

#### 验证结果

| 项 | 实际结果 |
|---|---|
| 项目引用 | Desktop 仅引用 `ForgeLine.UI`；UI 仍无项目引用、仍只直接引用 WPF-UI |
| 顶层包 | `Prism.DryIoc 8.1.97`、`MediatR 12.4.1`、`Polly.Core 8.9.1` |
| 传递/项目依赖 | 锁文件包含 Prism.Wpf/Core、DryIoc.dll、Microsoft.Xaml.Behaviors.Wpf、MediatR.Contracts、Microsoft.Extensions.DependencyInjection.Abstractions、WPF-UI/Abstractions，以及 Project 类型的 `forgeline.ui` |
| 锁文件 | `platform/hosts/ForgeLine.Desktop/packages.lock.json` 生成；`CI=true` 下 `dotnet restore ForgeLine.slnx --locked-mode` 成功 |
| Debug 构建 | 0 警告 0 错误；输出 `artifacts/bin/ForgeLine.Desktop/debug/ForgeLine.Desktop.exe`（及依赖） |
| Release 构建 | 0 警告 0 错误；输出 `artifacts/bin/ForgeLine.Desktop/release/ForgeLine.Desktop.exe` |
| 本地生成物 | 两个正式项目目录均无 `bin/`、`obj/`；都在根 `artifacts/` 内 |
| 启动冒烟 | 从 `artifacts/bin/ForgeLine.Desktop/debug/ForgeLine.Desktop.exe` 启动，窗口句柄有效、标题 `ForgeLine`、`Responding=True`、`WaitForInputIdle=True` |
| 退出 | 关闭主窗口后退出码 0，无残留 `ForgeLine.Desktop` 进程 |

#### 本步要理解的概念

1. **正式宿主是唯一组合根**：`App` 负责决定窗口如何被创建、窗口需要什么依赖；窗体/ViewModel 不自己创建容器或服务。后续的导航服务、日志、配置、MediatR 注册等都在这里或其委托的扩展中组装。
2. **`CreateShell` 与 `RegisterTypes` 的顺序**：Prism 先让应用注册类型，再调用 `CreateShell()` 从容器解析 Shell；`MainWindow` 的构造函数需要 `MainWindowViewModel`，DryIoc 沿对象图解析并注入。`StartupUri` 已被删除，窗口的创建确实经过 Prism 而不是 WPF 自动 new。
3. **项目引用 vs 包引用**：`ForgeLine.UI` 是项目引用，因为它是我们自己的可复用库；Prism/MediatR/Polly 是 NuGet 包引用，由中央版本表决定版本、由锁文件固定依赖图。`WPF-UI` 通过 UI 项目的依赖传递到宿主输出，不在 Desktop 重复声明。
4. **为什么现在不注册 MediatR 处理器或 Polly 策略**：当前没有任何真实请求/行为需要它们。M0-02 已验证了同容器接入方法，但正式项目不注册假处理器、假策略或探针；等第一个真实消息/管道出现时，再按 [ADR-0005](adr/0005-verified-stack-baseline.md) 在同一容器显式登记，避免空壳功能和被误认成业务的“演示代码”。
5. **当前窗口为什么还是朴素样式**：本步只验证正式宿主骨架和组合根。WPF-UI 的 `ThemesDictionary`/`ControlsDictionary`、截图中的深色语义 token 与主题切换是 M0-04 的工作；Shell 导航与 Menu 是 M0-05；不要把这个占位窗口当作最终视觉。

#### 本步没有验证什么

- 没验证正式主题、颜色 token、深浅切换、资源字典加载或控件矩阵（M0-04）。
- 没验证导航 Shell、模块、Region 或页面切换（M0-05）。
- 没在正式宿主里解析/调用 MediatR 或执行 Polly pipeline（等真实场景）；只验证了项目引用和锁文件。
- 没建立测试项目、配置/日志、异常边界、启动性能基线或发布包。

**下一步 M0-04a**：在 `ForgeLine.UI` 定义深/浅语义主题 token 与两套资源字典，先保证颜色角色、资源键成对一致，并建立可重复检查；不在本步接入完整 Shell 或业务。详见 [M0 手册](iterations/M0.md)。

### M0-04a — 深/浅语义色板、资源键检查与首个测试项目

**这一步回答：不用在页面里硬编码颜色，怎样给深色工业风建立一套可读、可切换、能自动检查的语义颜色基础？**

本次只做色板资源和自动检查；没有把主题接入 Desktop，没有写 WPF-UI 基础字典整合代码、控件样式或 Shell。

#### 做了什么

- 在 `ForgeLine.UI/Themes/` 新增两份资源字典：
  - `Palette.Dark.xaml`：深海军蓝画布/侧栏/卡片、较亮文字与蓝/绿/琥珀/紫/红状态色，方向参考目标仪表盘截图；
  - `Palette.Light.xaml`：同语义的浅色版本；不是把颜色简单反转，而是重新选色以满足白底可读性。
- 两份字典各有 **30 个完全同名的语义 brush**，命名 `ForgeLine.Brush.<类别>.<角色>`：
  - 6 个 Surface（Canvas/Sidebar/Card/Inset/Hover/Selected）
  - 4 个 Border（Subtle/Default/Strong/Focus）
  - 5 个 Text（Primary/Secondary/Muted/Disabled/OnAccent）
  - 4 个 Accent（Primary/Hover/Pressed/Subtle）
  - 5 个 Status（Success/Warning/Danger/Info/Neutral）
  - 6 个 DataSeries（1～6，图表/指标分类色）
- 初版色值按对比度脚本调过，例如：
  - 深色 Primary 文字 `#E6EDF7`、Secondary `#9FB1C8`、Muted `#7F93AD`；
  - 浅色 Primary `#102238`、Secondary `#415772`、Muted `#52657B`；
  - 深色按钮的 OnAccent 是深色字 `#031023`（亮蓝 `#2385F4` 上对比 5.20:1），浅色 OnAccent 是白字（`#0B5FCC` 上 5.96:1）——所以 OnAccent 不能假设永远是白色；
  - 默认深/浅背景分别是 Canvas `#031023` / `#F4F7FB`、Card `#0B1A2D` / `#FFFFFF`。
- 新增规范 [UI_THEME.md](conventions/UI_THEME.md)：记录每个 token 的用途、深浅值、分辨率/语义规则与修改流程。
- 在中央包管理加入测试包并新增首个测试项目 `platform/tests/ForgeLine.UI.Tests`：
  - `Microsoft.NET.Test.Sdk 17.14.1`（MIT）
  - `xunit 2.9.3`（Apache-2.0）
  - `xunit.runner.visualstudio 3.1.4`（Apache-2.0）
  - 仅引用 `ForgeLine.UI`；测试包不进入 UI/Desktop 的生产依赖。

#### 检查与实测结果

| 项 | 实际结果 |
|---|---|
| 资源编译 | MSBuild 的 `Page` 项包含两份 Palette XAML；`artifacts/obj/ForgeLine.UI/debug/Themes/` 实际生成 `Palette.Dark.baml`、`Palette.Light.baml`，并进入 `ForgeLine.UI.g.resources` |
| 键集合 | 每主题 30 键；Dark 与 Light 键集合完全一致；30 个值均为 6 位不透明 `SolidColorBrush` |
| 对比度 | Primary/Secondary 对全部 6 种 Surface ≥4.5:1；Muted 对 Canvas/Sidebar/Card/Inset ≥4.5:1；OnAccent 对 Accent.Primary/Hover/Pressed ≥4.5:1；Status/DataSeries 对 Canvas/Card ≥4.5:1；Focus ring 对 Canvas/Card ≥3:1 |
| 测试 | Debug：15/15 通过；Release：15/15 通过（约 1 秒；测试框架 xUnit VSTest Adapter 3.1.4） |
| 还原/锁文件 | `ForgeLine.UI.Tests/packages.lock.json` 生成（含测试包及传递依赖、WPF-UI 作为项目传递依赖）；`CI=true dotnet restore ForgeLine.slnx --locked-mode` 通过 |
| 构建 | Debug 与 Release 均 0 警告 0 错误；产物位于 `artifacts/bin/ForgeLine.UI.Tests/<config>/`，没有项目内 bin/obj |
| 尚未接入 | Desktop 仍为默认 WPF 外观；尚未加载 Palette，也未切换 WPF-UI 基础主题 |

#### 测试过程中的一次技术弯路

最初尝试在测试进程中使用真正的 WPF `ResourceDictionary` + `pack://application:,,,/ForgeLine.UI;component/...` 加载 BAML。测试宿主没有完整 WPF Application/消息循环，先后遇到“URI prefix is not recognized”和未注册 pack URI 解析的问题；即使手动触发 `PackUriHelper`，无头测试宿主仍不能可靠加载 pack WebRequest。为让资源键/对比度检查在 CI 无界面环境下稳定且快速，测试改为：

- 把 UI 项目的 Palette XAML 作为 Content 复制到测试输出目录；
- 用 `XDocument` 读取并验证 XML 语义（键、brush 类型、颜色格式、对比度）。

WPF 编译是否接受这些资源由 `dotnet build`（BAML 产物）验证；真正的运行时字典加载与主题切换将在 M0-04b 接入宿主时验证，不能把这一步的 XML 检查冒充运行时验证。

#### 本步要理解的概念

1. **语义 token 比颜色名稳定**：页面写 `ForgeLine.Brush.Surface.Card`、`Text.Primary`，而不是 `#0B1A2D`。深/浅主题替换的是 token 的值；组件、ViewModel 和业务页面不关心具体色值。
2. **资源字典成对才能切换**：每个语义键在 Dark/Light 都要存在；缺一个在切换时就会出现未解析资源/回退颜色。测试把 30 个键当作契约，新增或删除 token 必须同步两份字典与测试。
3. **对比度要按前景/背景组合算**：同一种文字色在不同 Surface 上对比不同。WCAG 相对亮度经过 sRGB 线性化，正文目标 4.5:1；焦点环作为非文本 UI 目标 3:1。Disabled 文字和 Subtle 强调背景不作为正文色使用，因此不套同一门槛。
4. **语义组要分开**：Status.* 表达状态、DataSeries.* 表达图表系列；即使当前色值相同也保持独立资源，未来一方调整不会破坏另一方。
5. **主题文件 ≠ 主题可用**：现在只有 30 个 brush 和测试；WPF-UI 的 ThemesDictionary/ControlsDictionary、ApplicationThemeManager、Palette 字典替换和默认深色启动要在 M0-04b 组合并真实运行验证。
6. **测试项目也要有边界**：`ForgeLine.UI.Tests` 是测试项目，只引用 UI 和测试包；不要把 xUnit 或测试辅助类带进 `ForgeLine.UI`/`ForgeLine.Desktop` 的生产依赖。测试包同样经中央版本表与锁文件固定。

#### 本步没有验证什么

- 没有在 Desktop 里实际加载 Palette.Dark/Light，也没有切换主题或加载 WPF-UI `ThemesDictionary`/`ControlsDictionary`；默认宿主窗口还是系统浅色。
- 没有自定义控件模板、字体/间距体系、按钮/输入框状态样式或完整控件矩阵。
- 没有用色板渲染实际页面与截图，也没有验证所有状态/图表的视觉可读性；对比度只是数值门槛。
- 没有实现“跟随系统”、偏好持久化或运行时无闪烁切换；后续步骤再做。

**下一步 M0-04b**：组合 WPF-UI 基础主题与 ForgeLine 深浅色板，建立最小运行时主题切换并接入 Desktop 验证（默认深色；不实现 Shell/导航或用户偏好持久化）。详见 [M0 手册](iterations/M0.md)。

### M0-04b — WPF-UI 基础主题 + ForgeLine 色板的运行时切换

**这一步回答：怎样让一个窗口里的自有语义色与 WPF-UI 自带控件颜色同时切到深/浅，而不是只改了其中一半？**

本次仍是占位窗口，没有实现正式 Shell/导航、用户偏好持久化或“跟随系统”。

#### 做了什么

- 在 `ForgeLine.UI/Theming/ThemeService.cs` 新增：
  - `ThemeMode { Dark, Light }`；
  - `ThemeService(ResourceDictionary resources)`：接收应用的资源字典，检查已合并 ForgeLine Palette 并从它的 Source 判定当前主题；
  - `CurrentTheme`；
  - `Apply(ThemeMode mode)`：检查必须在 UI 线程；先加载目标 Palette 字典；调用 `ApplicationThemeManager.Apply(Dark或Light, WindowBackdropType.None, true)` 切 WPF-UI 基础主题与 accent；再在 `Application.Resources.MergedDictionaries` 中用新 Palette 替换旧 Palette；更新 CurrentTheme。
- 主题服务放在 UI 库：它只依赖 WPF、WPF-UI、ResourceDictionary，不知道 Prism/MediatR/业务；其它 WPF 应用可复用。Host 只负责在 `RegisterTypes` 用当前 `Resources` 创建并注册它。
- [App.xaml](../platform/hosts/ForgeLine.Desktop/App.xaml) 合并 WPF-UI Dark 主题字典、控件字典，然后合并 `ForgeLine.UI` 的 Palette.Dark；**窗口创建前就是深色**。
- `MainWindow` 从普通 WPF `Window` 换成 WPF-UI `FluentWindow`，背景/文字/卡片/Border 用 `ForgeLine.Brush.*` 的 `DynamicResource`；按钮、输入框用 WPF-UI 控件。主题按钮绑定 ViewModel 的 `DelegateCommand ToggleThemeCommand`，展示当前主题与下一次操作文字。没有在 View 的 code-behind 里直接操作主题。
- Desktop 的 `.csproj` 补上显式 `<PackageReference Include="WPF-UI" />`：宿主现在直接使用 WPF-UI 控件，不能只靠 UI 项目的传递依赖；版本仍由中央 `Directory.Packages.props` 决定，Desktop 锁文件里的 WPF-UI 从 CentralTransitive 变为 Direct。
- `MainWindowViewModel` 改为继承 Prism `BindableBase`，依赖 `ThemeService`；切换后 `RaisePropertyChanged` 更新 `CurrentThemeText`/`ThemeToggleText`。
- 色板文件与 30 个 token 本身不变；15 项自动检查继续通过。

#### 实测结果

| 验证 | 实际结果 |
|---|---|
| 构建 | Debug/Release 整个解决方案 0 警告 0 错误 |
| 自动测试 | Debug 15/15 通过；`ForgeLine.UI.Tests` 仍只检查色板 XAML/对比度，没有伪称覆盖 WPF 运行时 |
| 锁定还原 | `CI=true dotnet restore ForgeLine.slnx --locked-mode` 通过；未新增生产包 |
| 默认启动（CUA） | 窗口标题 ForgeLine；可访问树显示 `Current theme: Dark`，按钮 `Switch to light theme`；占位窗口画布是深海军蓝，卡片深蓝，文字明亮 |
| 点击一次（CUA Invoke） | 可访问树变为 `Current theme: Light`，按钮 `Switch to dark theme`；画布变浅、卡片变白、文字变深，WPF-UI 按钮/输入框外观同步变浅 |
| 再点一次（CUA Invoke） | 回到 `Current theme: Dark`；画布/卡片/文字与 WPF-UI 控件再次同步变深，按钮文字恢复 |
| 关闭 | 通过窗口关闭操作退出，后续检查 `ForgeLine.Desktop` 进程数为 0 |
| 证据性质 | 使用 CUA 实际观察并调用按钮，不是应用内置 `--smoke-*` 探针；正式代码没有测试专用分支 |

#### 本步遇到的编译细节

1. `ResourceDictionary` 本身没有 `Dispatcher`，不能写 `_resources.Dispatcher.CheckAccess()`；线程检查改为 `Application.Current?.Dispatcher`。
2. 把窗口 XAML 根换成 `ui:FluentWindow` 后，code-behind 也必须继承 `FluentWindow`；否则分部类基类不一致 `CS0263`。这类错误只有在真实 XAML/代码后置同时变化时才会出现。

#### 本步要理解的概念

1. **WPF-UI 基础主题与 ForgeLine 色板是两份需要协调的状态**：`ApplicationThemeManager.Apply` 只管 WPF-UI 自己的控件资源，不会自动换我们的 `ForgeLine.Brush.*`；所以 `ThemeService` 把“基础主题切换 + Palette 字典替换”封装成一个原子操作（对调用者而言）。其它地方绕过它直接切主题，迟早会出现控件浅色/页面深色的半套状态。
2. **ThemeService 放 UI 库而不是宿主**：它处理的是 WPF 资源与 WPF-UI 外观，和 Prism/业务无关，属于可复用 UI 基础设施。宿主只提供 `Application.Resources` 并注册它，这样其它窗口项目也能用同一服务。
3. **初始资源与运行时替换是两回事**：App.xaml 里合并 Dark 三字典，确保第一帧之前就是深色且无需代码先运行；运行时点击才通过 `ThemeService.Apply` 加载另一份 Palette 并替换同位置字典。页面的语义引用不变，靠 `DynamicResource` 自动取新值。
4. **命令绑定让 View 不直接懂主题实现**：按钮只绑定 `ToggleThemeCommand`，ViewModel 调主题服务并通知文字变化；后续若主题服务或偏好存储变化，View 不需要知道如何拼字典。
5. **测试分层据实说明**：`ForgeLine.UI.Tests` 无头校验 palette XAML 与对比度；真正的 WPF-UI 主题/资源字典切换用真实桌面窗口验证（CUA）。两者互相补充，不能用 XML 测试冒充运行时验证。

#### 本步没有验证什么

- 没有正式 Shell、导航菜单/页面、Responsive 布局或窗口尺寸/DPI 适配。
- 没有主题偏好持久化、重启保持、跟随 Windows 系统主题、高对比度或切换动画。
- 没有覆盖全部 WPF-UI 控件状态的视觉矩阵；当前只看到了占位窗口里的 Button/TextBox/Card/边框。
- 没有把 ThemeService 做成可单测的纯逻辑组件，也没有线程/并发切换压力测试；当前仅 UI 线程按钮路径。

**下一步 M0-05a**：把占位窗口换为真正 Shell 的静态布局骨架——WPF-UI `NavigationView` 左侧菜单外观、页头、内容 Region 空槽、主题入口；先固定两项占位菜单，不接页面跳转。详见 [M0 手册](iterations/M0.md)。

### M0-05a — Shell 静态布局、可拖动标题栏、窗口控制按钮与 Region 空槽

**用户反馈**：M0-04b 的窗口没有最小化/最大化/关闭按钮，也不能拖动。根因是只把窗口换成 `ui:FluentWindow`，却没有提供 WPF-UI 的 `ui:TitleBar`——`ExtendsContentIntoTitleBar="True"` 隐藏原生标题栏后，窗口 chrome 需要我们自己放 `TitleBar`。本次把它与 Shell 布局一起补齐。

#### 做了什么

- [MainWindow.xaml](../platform/hosts/ForgeLine.Desktop/Views/MainWindow.xaml) 从 M0-04b 的演示卡片换成静态 Shell：
  - `ui:FluentWindow`：1280×800、最小 1040×680、`WindowBackdropType="None"`、`WindowCornerPreference="Round"`、`ExtendsContentIntoTitleBar="True"`。
  - 右侧主区域顶部 44px 放 `ui:TitleBar`：`Title="{Binding Title}"`、`ShowMinimize/ShowMaximize/ShowClose=True`、`ShowHelp=False`、`CanMaximize=True`。它提供拖动命中区与原生窗口控制行为。
  - 左侧 236px Sidebar（`Surface.Sidebar`）：品牌图标+ForgeLine+INDUSTRIAL WORKSPACE；`WORKSPACE` 小标题；`ui:NavigationView` 固定 `Overview`（`Home24`，`IsActive=True`）与 `Device center`（`DesktopPulse24`）两项；底部当前主题卡片、带图标 `Switch theme` 按钮、`M0-05a · shell layout` 标识。
  - 主区域：`Operations overview` 页头 + `M0-05a · static layout` 徽标；下面是空的 `ContentControl x:Name="ContentRegionHost"`，挂 `prism:RegionManager.RegionName="ContentRegion"`；旁边 `ContentPlaceholder` 是独立卡片覆盖层（`IsHitTestVisible=False`），显示 “Content region ready”。
  - 全部自绘颜色使用 `{DynamicResource ForgeLine.Brush.*}`；WPF-UI `TitleBar`/`NavigationView`/`Button` 的控件外观由 WPF-UI 主题负责；主题按钮绑定已有 `ToggleThemeCommand`，默认 Dark。
- [MainWindowViewModel.cs](../platform/hosts/ForgeLine.Desktop/ViewModels/MainWindowViewModel.cs) 增加静态文案 `PageTitle`、`PageSubtitle`、`StageLabel`、`PlaceholderTitle`、`PlaceholderBody`、`RegionMarker`；仍只有主题服务一个依赖，没有业务数据或导航逻辑。
- `NavigationView` 当前设置 `IsHitTestVisible="False"`，只是可观感的菜单外观；没有 `TargetPageType`、没有页面/路由、没有导航服务。

#### 首次启动的 Region 崩溃与修复

第一次实际启动直接崩溃，Windows 事件日志中的关键异常是 Prism `ContentControlRegionAdapter` 抛出的 `RegionCreationException`：`ContentControl's Content property is not empty.`。

原因是开始把占位卡片直接写进了挂 `RegionName="ContentRegion"` 的 `ContentControl.Content`。Prism 8.1.97 要求 Region 适配的 `ContentControl` 在创建 Region 时没有内容。修复为：

```text
Grid
├─ ContentControl x:Name="ContentRegionHost"   ← 空，挂 Prism RegionName
└─ Border x:Name="ContentPlaceholder"          ← 静态占位覆盖层，独立于 Region
```

修复后应用正常启动、Region 创建成功、窗口关闭正常。M0-05b 首次真实导航时必须隐藏/移除占位覆盖层，不能让占位或旧视图盖在新视图上。

#### 实测结果

| 验证 | 实际结果 |
|---|---|
| 启动/默认外观（CUA） | 窗口 1280×800，标题 `ForgeLine`；Sidebar、两项菜单、页头、Region 占位卡片、标题栏按钮和主题入口全部可见；默认 Dark |
| 可访问树（CUA） | 可见 `TitleBarMinimizeButton`、`TitleBarMaximizeButton`、`TitleBarCloseButton` 三个 Button；`Overview`/`Device center` 为静态列表项；主题按钮 `Switch to light theme` |
| 最大化（CUA Invoke） | 窗口 bounds 从 `(320,116,1280,800)` 变为 `(0,0,1920,1040)`（屏幕工作区），布局随之拉伸，无遮挡/剪裁 |
| 还原（再次 CUA Invoke） | 回到 `(320,116,1280,800)` |
| 最小化（CUA Invoke） | bounds 为 `(-32000,-32000,160,28)`、`isOnScreen=False`；用 Window 模式恢复为 Normal 后回到原 bounds |
| 关闭（CUA Invoke） | 调用 `TitleBarCloseButton` 后 `getWindows()` 为空；PowerShell 检查无残留进程 |
| 主题切换（CUA） | Dark → 点 Switch to light theme → 整个 Shell（侧栏、画布、卡片、徽标、标题栏按钮）变浅；再点回 Dark；标题栏按钮与控件随主题同步 |
| 拖拽命中（只读 Win32 探查） | 对窗口发 `WM_NCHITTEST`：标题栏局部 (650,20) 与 (400,20) 返回 2 = `HTCAPTION`；侧栏品牌 (200,40) 返回 1 = `HTCLIENT`；最大化按钮区返回 9 = `HTMAXBUTTON`；关闭按钮区返回 20 = `HTCLOSE` |
| CUA 拖动 | `shellWin.drag([650,20],[760,96])` 返回 dispatched=true，但窗口 bounds 未变化；此环境 `systemInput=false`，CUA 的后台定向拖动不会触发 Windows 非客户区原生拖动。**真实鼠标拖动仍需用户手动确认**，不能把这次后台拖动当作拖动通过证据 |
| 构建/测试 | Debug/Release 整个解决方案 0 警告 0 错误；15 项色板测试全通过；`CI=true dotnet restore --locked-mode` 通过；没有新增包 |

#### 本步要理解的概念

1. **`FluentWindow` 不等于自动拥有自定义标题栏**：当设置 `ExtendsContentIntoTitleBar=True` 隐藏系统原生标题栏后，必须放 `ui:TitleBar`。它不只是“画三个按钮”，还在窗口 `HwndSourceHook` 中对 `WM_NCHITTEST` 返回 `HTCAPTION`/`HTMINBUTTON`/`HTMAXBUTTON`/`HTCLOSE`，Windows 因此把该区域当成标题栏来拖动、双击最大化/还原；按钮点击也由 WPF-UI 控件处理。普通 WPF 客户区的 `MouseLeftButtonDown` 通常收不到这类非客户区命中，所以不能只给 Grid 加个鼠标事件。
2. **窗口 chrome 与页面内容是两层**：`TitleBar` 属于壳的窗口行为；Sidebar/Header/Content 属于应用布局；页面导航不能侵入窗口 chrome。
3. **Region 宿主不是“带默认内容的 ContentControl”**：Prism `ContentControlRegionAdapter` 把宿主 `Content` 当作 Region 的视图槽；适配时非空会抛异常。占位 UI 要放在 Region 之外（覆盖层），等真正视图导航时再隐藏/撤掉。M0-05a 的启动崩溃正是这个约束的实际验证。
4. **静态菜单只是外观**：这一微步故意 `IsHitTestVisible=False`。点击菜单切换 WPF-UI 自己的选中状态会提前制造第二套状态源；M0-05b 才启用菜单，且只让它发导航请求，选中态跟随 Prism 导航结果回写。
5. **自动化边界要诚实**：CUA 能可靠调按钮、读树、截图、做窗口状态切换；但当前 `systemInput=false`，不能真实拖动非客户区。我们用 `WM_NCHITTEST` 命中结果佐证拖拽区，把“实际鼠标拖动”列为待用户手测，而不是伪造已通过。

#### 本步没有验证/没有包含什么

- 没有创建/注册 Overview 或 Device center 页面；没有 Prism 页面导航、路由、选中态回写或返回行为。
- 没有把静态菜单变为可交互；`NavigationView` 尚未接入任何导航服务（也禁止启用 WPF-UI 自带导航做双路由）。
- 没有窗口位置/大小持久化、多显示器/高 DPI/键盘焦点全链路验证、响应式布局或真实设备/业务内容。
- 真实鼠标拖动未由自动化验收，需手测确认标题栏空白处可拖动、窗口按钮行为与各 Windows 版本一致。

**下一步 M0-05b**：创建并显式注册 Overview / Device center 两个占位视图与 Prism 路由；启用菜单，以菜单选择发出唯一 Prism 导航请求，按导航结果回写选中态，并在首次成功导航时隐藏/移除 `ContentPlaceholder`。不启用 WPF-UI 内置导航。

### M0-05b — 两个占位页、单一 Prism 导航与菜单选中态回写

**这一步回答：WPF-UI 的菜单外观怎样只表达“用户想去哪里”，而页面内容、页头和选中态最终都由同一个 Prism Region/导航结果决定？**

#### 做了什么

- 新增 `Views/OverviewView.xaml`、`Views/DeviceCenterView.xaml`（均为 `UserControl`，静态占位内容，全部用 `ForgeLine.Brush.*` token，无业务数据/设备连接），并在 [App.xaml.cs](../platform/hosts/ForgeLine.Desktop/App.xaml.cs) 显式 `RegisterForNavigation` 到 `Overview` / `DeviceCenter` 两条路由。
- 新增 [NavigationRoutes.cs](../platform/hosts/ForgeLine.Desktop/Navigation/NavigationRoutes.cs)：`ContentRegion = "ContentRegion"`、`Overview = "Overview"`、`DeviceCenter = "DeviceCenter"`，避免 XAML/VM/注册处各写一个字符串。
- [MainWindowViewModel.cs](../platform/hosts/ForgeLine.Desktop/ViewModels/MainWindowViewModel.cs) 注入 `IRegionManager`，新增 `NavigateCommand`、`InitializeNavigation`、`IsOverviewActive`、`IsDeviceCenterActive`、`IsContentPlaceholderVisible` 与随路由变化的 `PageTitle`/`PageSubtitle`。
- [MainWindow.xaml](../platform/hosts/ForgeLine.Desktop/Views/MainWindow.xaml)：
  - `NavigationViewItem` 移除旧的 `IsHitTestVisible=False` 与静态 `IsActive=True`；
  - 两项绑定 `Command="{Binding NavigateCommand}"` + 路由常量，`IsActive` 单项绑定到由 `_currentRoute` 导出的属性；
  - **不设置 `TargetPageType`**，不启用 WPF-UI 自带导航服务；
  - `ContentPlaceholder` 的 `Visibility` 绑定 `IsContentPlaceholderVisible`（`BooleanToVisibilityConverter`）。
- [MainWindow.xaml.cs](../platform/hosts/ForgeLine.Desktop/Views/MainWindow.xaml.cs) 在 `Loaded` 时通过 `Dispatcher.BeginInvoke(..., DispatcherPriority.ContextIdle)` 触发 `InitializeNavigation()`，默认路由 `Overview`；先让 Prism 完成 `ContentRegion` 创建，再发起首次导航。

#### 导航流程

```text
菜单点击（ButtonBase.Command）
  → MainWindowViewModel.NavigateCommand(route)
  → IRegionManager.RequestNavigate("ContentRegion", route, callback)
  → Prism 在 SingleActiveRegion 中替换 ContentControl 内容
  → 回调检查 NavigationResult.Result == true
       ├─ 是：_currentRoute = route；更新页头；IsActive*=true；隐藏占位；通知属性
       └─ 否：不更新当前路由/选中态/占位
```

`NavigationViewItem.IsActive` 是 DP，绑定 `Mode=OneWay` 从 VM 推向菜单外观；它不是选中态来源。再次激活当前路由时 VM 守卫直接返回，不重复导航。

#### 实际踩到的 API 事实

- Prism 8.1.97 的 `NavigationResult` **没有 `Success` 属性**：实际是 `bool? Result`、`Exception? Error`、`NavigationContext Context`。第一次编译因 `result.Success` 报 CS1061，改为 `result.Result == true`。
- WPF-UI 4.3.0 `NavigationViewItem.OnClick` 只有在 `TargetPageType != null` 时才调用 `NavigationView.OnNavigationViewItemClick`（也就是它自己的 `NavigateInternal`）；`TargetPageType` 为 null 时仍执行基类的 `ButtonBase.OnClick`，所以只绑定普通 `Command` 就能安全地只触发 Prism。**不要为了“能点击”而设置 `TargetPageType`**，那会启动第二套 WPF-UI 导航。
- 初始导航不能简单塞进 VM 构造函数：窗口/Loaded 更晚；使用 `Loaded` + `DispatcherPriority.ContextIdle` 后，Region 已创建，首次 `RequestNavigate` 成功。
- CUA 在此环境（`systemInput=false`）对 NavigationViewItem 的坐标点击只让它获得键盘焦点，没有触发 `Click`；接下来按 **Enter** 激活了同一个 `ButtonBase.Command`，导航完全正常。因此键盘激活已验证；真实鼠标点击仍需手测，不能把“焦点变了”当作“点击已通过”。

#### 实测结果（最终构建）

| 验证 | 实际结果 |
|---|---|
| 启动初始导航 | 启动后无需点击即显示 `OverviewView`；页头 `Operations overview`，说明为 “Overview placeholder…”，`route: Overview` 标记可见；“Preparing content region” 占位文本不在可访问树中，说明占位已隐藏 |
| Device center（CUA 焦点 + Enter） | 视图文本/图标/说明换成 DeviceCenterView，页头变 `Device center`，说明变 “Device center placeholder…”，Overview 高亮消失、Device center 高亮出现 |
| 重复激活当前项 | 再次 Enter 后 `route: DeviceCenter` 文本计数仍为 1，无叠加视图 |
| Light 主题下保持 | 调用主题按钮切到 Light 后，当前页仍是 Device center、菜单高亮仍正确；所有自绘文字/背景/WPF-UI 控件可变浅 |
| 切回 Overview | 激活 Overview 后只显示 `route: Overview`（device view count=0），页头/说明/高亮恢复，确认 SingleActiveRegion 替换而不是叠放 |
| 关闭/残留 | CUA 调 TitleBarCloseButton 后窗口列表为空，PowerShell 检查无 ForgeLine.Desktop 进程 |
| 构建/测试 | Debug、Release 整个解决方案 0 警告 0 错误；15 项色板测试通过；`CI=true dotnet restore --locked-mode` 通过；未新增包 |

#### 关于用户看到的蓝色外发光

用户反馈“选中窗口时有蓝色外发光很好看”。代码检查确认仓库没有 `DropShadowEffect`/`BlurEffect`/自绘阴影；这是 **Windows 11 DWM 给活动窗口绘制的系统强调色边框**，不是 ForgeLine 的视觉实现，也不是主题 token。它随系统主题色/个性化设置和 Windows 版本变化，所以不能当作可移植的设计资产。若以后想由应用控制边框颜色，需要评估 `DwmSetWindowAttribute`（Win11 边框色属性）或自绘方案并立 ADR；当前没有为它加代码。

#### 本步要理解的概念

1. **菜单只是输入，不是导航状态的所有者**：WPF-UI `NavigationViewItem` 可像按钮一样绑定 Command；只要不设 `TargetPageType`，它的内建导航不会启动。选中高亮 `IsActive` 由 VM 的当前路由派生，只在 Prism 导航成功后变化，因此不会先高亮失败目标或出现两套状态。
2. **Region 是内容槽，SingleActiveRegion 负责替换**：两个视图注册为导航视图后，`RequestNavigate` 在 ContentControl 的 Region 中激活目标；我们不再手动 new 页面/清空旧内容。占位是独立的、可隐藏的覆盖层，不属于 Region。
3. **导航成功要看 Prism 的返回值约定**：8.1.97 的 `NavigationResult.Result` 是 `bool?`，没有 `Success`；判断 `== true`，不要用 null 当成功。
4. **初始化顺序是 UI 组合的一部分**：Loaded 比构造函数晚；Region 由 Prism 在 Shell/窗口初始化期间创建，所以首次导航用 ContextIdle 调度，不能假设在 VM 构造函数里 Region 已经能接收导航。
5. **自动化的“点击”要核实语义**：坐标 click 使菜单项获得焦点不等于它执行了 Click。我们用 Enter 激活同一 Command 验证了导航逻辑；真实鼠标事件路径（以及真实鼠标拖动）仍作为手测边界列出，而不是把不完整的自动化当通过。

#### 本步没有验证/未包含

- 真实鼠标点击菜单（键盘 Enter 已验证同一 Command；CUA 后台 click 仅聚焦）以及真实鼠标拖动窗口仍需手工确认。
- 导航失败时没有用户可见错误/日志 UI；当前失败会保持旧路由和选中态、占位不清除，且没有日志落盘（M0-06 再建）。
- 没有返回/前进 UI 或导航历史界面、没有缓存/面包屑；没有启用 WPF-UI 内置导航或第二套返回栈。
- 没有主题/窗口偏好持久化、业务数据/图表、设备连接或正式自动化窗口测试。

**下一步 M0-06a**：先落盘配置、用户偏好与日志的最小边界 ADR（文件位置/格式、归属项目、只读配置与可写偏好分离、校验与原子保存、日志/全局异常边界），再拆实现微步骤。详见 [M0 手册](iterations/M0.md)。

### M0-06a — 配置、用户偏好与日志边界 ADR（只决策，不写实现）

**这一步回答：配置、用户偏好、日志应该分别写到哪里、由哪个项目拥有、坏输入怎么退、什么算日志/异常的正确边界？**

本次只新增/更新文档，没有创建 `ForgeLine.Infrastructure`，没有写任何配置/偏好/日志代码，也没有把 Serilog 加进包文件。

#### 做了什么

- 新增 [ADR-0006](adr/0006-settings-preferences-and-logging.md) 并更新 [ADR 索引](adr/README.md)：Accepted，明确这是 M0-06 的边界决定，不是实现验收。
- 更新 [M0 手册](iterations/M0.md) 与 [开发计划](DEVELOPMENT_PLAN.md)：M0-06 拆成 06a（本步，已完成）、06b（Infrastructure + 只读基础配置 v1，下一步）、06c（日志/异常边界）、06d（偏好原子存储 + Host 首屏应用/真实 CUA）。
- 更新 AGENTS/README/SCAFFOLD/依赖约定/规范索引里的当前状态；写明“日志选型已决策但包尚未加入/验证”。
- 只读查看了参考目录中配置文件/项目文件名，没有修改或复制；关键规则来自本仓库计划和 AGENTS。

#### 关键决定

| 题目 | 决定 |
|---|---|
| 归属 | M0-06b 创建 `platform/infra/ForgeLine.Infrastructure`（`net10.0`，无 WPF/Prism/UI）；拥有 JSON 配置/偏好存储、原子文件写入、日志初始化；Desktop 是唯一组合根；UI 不读文件。 |
| 只读基础配置 | `<AppContext.BaseDirectory>/config/forgeline.json`；应用永不改写。v1 仅 `schemaVersion: 1` 和可选 `logging.minimumLevel`（默认 `Information`）。 |
| 用户偏好 | `%LOCALAPPDATA%\ForgeLine\preferences.json`（不写安装目录/repo/artifacts）。v1：`theme` 为 `Dark`/`Light`（默认 Dark），`window` 包含普通态 `left/top/width/height` 与 `Normal`/`Maximized`（默认 1280×800、Normal）。 |
| 格式/校验 | UTF-8 无 BOM、camelCase、2 空格缩进 JSON；用内置 `System.Text.Json`；未知字段/未知版本/枚举大小写错误都按错误处理；字段错误定位 `file` + `jsonPath`/解析行位置；预期非法输入走结果对象，不抛异常。 |
| 无效文件 | 缺失 → 默认值且不报错；读取/解析/schema/字段失败 → **整份**回退默认，原文件保留，Shell 仍打开。偏好未知/newer schemaVersion 或不可读 → 不自动覆盖；损坏 v1 在首次保存前先保留 `preferences.invalid-<UTC>.json` 备份，备份失败则拒绝保存。 |
| 原子保存 | 同目录唯一临时文件 → 写完整 JSON/磁盘 flush → 目标存在用 `File.Replace`，不存在用 `File.Move`；失败清理临时文件并保留旧目标；完整快照、串行化写；不在拖动/缩放事件逐帧写盘；M0 不处理多进程合并。 |
| 日志选型 | 预定 `Serilog 4.4.2` + `Serilog.Sinks.File 8.0.0`（NuGet 元数据核查：Apache-2.0、都有 `net10.0` 目标、后者依赖前者）；M0-06c 才加入/还原/构建验证。M0 不引入 Microsoft.Extensions.Logging 宿主/第二容器。 |
| 日志文件 | `%LOCALAPPDATA%\ForgeLine\Logs\forgeline-.log`；每行 JSON 事件、UTC 时间/级别/模板/结构化属性；按天 + 10 MiB 滚动，保留 14 个文件；最小级别来自基础配置；日志失败降级 Trace，不阻塞/不击穿应用。 |
| 日志边界 | 只记少量生命周期/配置结果/异常；不记完整偏好、凭证/令牌/连接串；不逐周期记录正常轮询值（M1 规则）。 |
| 全局异常 | `DispatcherUnhandledException`：记录后一次简短提示，非零退出，不继续未知 UI 状态；`AppDomain.UnhandledException`：尽力同步 flush，不保证可恢复；`UnobservedTaskException`：记录所有异常并 `SetObserved`，不弹窗/不终止 UI。 |
| 启动顺序 | App 最早装 logger/异常边界 → 只读基础配置 → 用户偏好（无效回退）→ 建容器/Shell → 首帧前应用主题和验证过的窗口 bounds → Shell 可见/记录 ShellReady → 之后才 PLC/采集（目前无）。 |

#### 验证结果

- 本步只改 Markdown：ADR/索引/计划/AGENTS 等；没有生产代码/包文件变化，所以没有把重新构建/运行测试当作本步证据；M0-05 的构建/测试结果保持上一步记录。
- 查阅 NuGet 元数据：Serilog 最新 stable 4.4.2、Serilog.Sinks.File 8.0.0，license 字段均 `Apache-2.0`，target 包含 `net10.0`；Sinks.File 8.0.0 的 net10 依赖 Serilog 4.4.2。**仅元数据，未下载包到仓库/未锁文件/未编译。**
- 文档本地链接与 `git diff --check`（完成后执行）。无运行时/无 CUA 验证：本步没有 UI 行为改动。

#### 要理解的概念

1. **部署默认值与用户状态分开**：基础配置随程序发布且只读，用户偏好属于用户，写 `%LOCALAPPDATA%`；把可写偏好/日志写进安装目录会在 `Program Files` 或跨用户环境失效，也会让配置和用户状态互相污染。
2. **schemaVersion + 严格校验是兼容策略**：先固定 v1；未知字段/错误大小写要报错而不是默默忽略，否则拼写错误会变成“配置没生效”的幽灵问题；未来新增字段/结构必须升版本并更新测试/ADR。
3. **预期错误用结果对象，不抛**：文件缺失/格式错误是可恢复输入，返回 defaults+errors；IO 失败/未处理异常才走日志与全局边界。UI 应能读到“`$.window.width` 必须 ≥ 1040”这种定位信息，而不是只看“配置无效”。
4. **原子替换不是 `File.WriteAllText` 覆盖**：先写同目录临时文件、验证可用，再 `File.Replace`/`File.Move`；中断或失败时旧文件还在，避免半截 JSON。损坏文件先备份再写，是“可恢复”与“不静默丢证据”的折中。
5. **日志是基础设施，不能反向依赖 UI**：Serilog 只在 Infrastructure/Host 配置；UI 库不知道文件路径/JSON/logger。以后模块要用日志时，通过被允许的公共契约，而不是引用 Infrastructure 实现或 Serilog。
6. **全局异常边界不是“全局吞异常”**：只对未观察任务异常 SetObserved；UI 线程未知异常要记录、提示并退出；致命/无法恢复的进程异常要 flush 后让系统终止（或尽力终止），不能继续假装正常。

#### 本步没有验证/未包含什么

- 所有实现都未开始：没有 Infrastructure 项目/程序集、JSON store、原子写、备份、Serilog 包/文件日志、异常处理、首屏前主题/窗口应用、关窗保存或自动化测试。
- `Serilog` 等包只核对了 NuGet 元数据，未加入中央版本、未生成锁文件、未还原/编译；M0-06c 若发现兼容问题要记录并重决策。
- 多显示器/混合 DPI 的窗口 bounds 恢复、单实例互斥、UI 非阻塞保存提示、日志目录不可写的完整降级，仍列为后续实现/未验证。

**下一步 M0-06b**：创建 `platform/infra/ForgeLine.Infrastructure`（`net10.0`）与 `ForgeLine.Infrastructure.Tests`，实现只读基础配置 v1（默认值/严格校验/字段级错误/测试）；不接 Desktop、不写偏好、不添加日志包。详见 [M0 手册](iterations/M0.md)。

### M0-06b — ForgeLine.Infrastructure 与只读基础配置 v1

**这一步回答：怎样把 `config/forgeline.json` 读成一个可验证的强类型对象，并且让缺失文件、拼错字段、坏 JSON、权限失败都不会带崩应用？**

本次只实现了**只读基础配置**；没有做用户偏好、文件原子写入、Serilog、全局异常边界或 Desktop 接线。

#### 做了什么

- 创建 `platform/infra/ForgeLine.Infrastructure`（`net10.0` 类库，无任何项目/包引用、无 WPF/Prism）并加入 `ForgeLine.slnx`；锁文件为 `packages.lock.json`（无包）。
- 新增 `Configuration/`：
  - `AppLogLevel`：`Verbose`、`Debug`、`Information`、`Warning`、`Error`、`Fatal`（不引用 Serilog 类型）。
  - `BaseConfiguration`：`SchemaVersion`、`Logging`、`Default`；`LoggingConfiguration.MinimumLevel` 默认 `Information`。
  - `BaseConfigurationLoader.Load(string filePath)`：只读 `File.ReadAllBytes`，不接受写入目标，不创建目录/文件。
  - `BaseConfigurationLoadResult`：`Value`、`Status`（`Loaded`/`Missing`/`Invalid`/`Unreadable`）、`Errors`、`HasErrors`、`UsedDefaults`。
  - `ConfigurationError`：`FilePath`、`Code`、`Message`、`JsonPath`、`LineNumber`、`BytePositionInLine`（行/字节来自 JSON 解析异常，.NET 原始 0 起始值）。
- 创建 `platform/tests/ForgeLine.Infrastructure.Tests`（`net10.0`，非 WPF）并加入解决方案：只引用 Infrastructure + 中央管理的测试包；新增 33 项测试。

#### 解析与失败策略（已实现）

| 输入情况 | 返回 |
|---|---|
| 文件缺失/父目录不存在 | `Missing` + `BaseConfiguration.Default`，`Errors` 为空；不创建文件 |
| 合法 v1（`schemaVersion` 必需且为整数 1；`logging.minimumLevel` 可省略） | `Loaded` + 强类型值 |
| 六大日志级别之一（精确大小写） | 映射到 `AppLogLevel` |
| 根不是对象、`logging` 不是对象、`schemaVersion` 非整数/不是 1、级别未知/大小写错误 | `Invalid` + 整份默认值；错误定位 `$.schemaVersion` 或 `$.logging.minimumLevel` 等 JSON 路径 |
| 未知字段（顶层/`logging`）、重复字段 | `Invalid` + 默认值，定位到对应 `JsonPath`；未知特殊字段名用 `$['bad-name']` |
| JSON 语法错误、尾随逗号/注释 | `Invalid` + 默认值，`InvalidJson` 带 `LineNumber`/`BytePositionInLine` |
| UTF-8 BOM | `Invalid` + 默认值，`Utf8BomNotAllowed`（`$`），要求另存为无 BOM |
| 文件不可读（权限/IO/以目录路径模拟） | `Unreadable` + 默认值，`ReadFailed`，不抛异常 |
| 空/空白路径 | 调用方 bug：`ArgumentException`（不是用户配置错误） |

校验按整份文件处理：只要有一个错误，**不会部分采用**已经读到的合法字段；`Value` 总是默认值。解析不修改原文件。严格规则是 ADR-0006 的 v1 选择，实际字段/错误码与使用方式见 [CONFIG.md](conventions/CONFIG.md)。

#### 验证结果

| 验证 | 实际结果 |
|---|---|
| 新增测试 | `ForgeLine.Infrastructure.Tests`：Debug 33/33 通过，Release 33/33 通过 |
| 既有测试 | `ForgeLine.UI.Tests`：Debug/Release 15/15 通过；合计 48 项 |
| 构建 | Debug、Release 整个解决方案 0 警告 0 错误；新项目输出在 `artifacts/bin/ForgeLine.Infrastructure/{debug,release}`、`artifacts/bin/ForgeLine.Infrastructure.Tests/...` |
| 锁文件/还原 | `CI=true dotnet restore ForgeLine.slnx --locked-mode` 通过；Infrastructure 锁文件无包、无项目引用 |
| 依赖检查 | `dotnet list ... reference/package --include-transitive`：Infrastructure 无项目/包引用，Tests 仅引用 Infrastructure + 三个测试包；Desktop 此时仍未引用 Infrastructure；项目内无 `bin/`、`obj/` |
| 测试覆盖 | 默认值、缺失文件不落文件、schemaVersion 存在/缺失/类型/版本、六种级别、空 logging、未知/重复字段、根/字段类型错误、大小写、BOM、尾随逗号、损坏 JSON 位置、特殊字段路径、多错误聚合、不可读路径和空路径 |
| CUA/运行 | 本步不改 Desktop/UI/交互，未重做 CUA；M0-05b 的运行结果仍为最新交互证据 |

#### 本步要理解的概念

1. **配置是可验证输入，不是全局可变对象**：`BaseConfiguration.Default` 与加载结果都是不可变 record；解析器不修改环境/文件。得到的 `Value` 在任何情况下都能安全使用，错误通过 `Errors` 显式交给宿主决定怎么记日志/提示。
2. **默认回退是整份，不是逐字段拼凑**：如果 `schemaVersion` 错了或出现 `typo`，即使 `minimumLevel` 本身合法，也全部回到默认值。这样不会出现“一半新配置、一半默认”的隐蔽状态；字段定位信息同时保留给 Host/日志。
3. **`JsonPath` 比异常字符串更适合自动化/支持**：测试直接断言 `$.logging.minimumLevel`、`$.logging.console`、`$['bad-name']`，以后 UI/日志可以用一致的 JSON 路径指向坏字段，而不是靠找异常文本。
4. **严格 JSON 是有意的**：拒绝 BOM、注释、尾随逗号、重复键、未知字段/错误大小写，能尽早暴露手写配置的问题；代价是用户需要用 UTF-8 无 BOM 保存并精确拼写。变更 schema 必须升版本并改测试。
5. **IO 失败不逃成未处理异常**：无法读文件用 `Unreadable` 返回而不是抛，Host 以后可记录并继续用默认值；空路径是编程错误，用 `ArgumentException` 区分，不能和用户数据错误混在一起。
6. **依赖方向是实际构建验证的**：Infrastructure 当前纯 `net10.0`、零项目/零 NuGet 引用；测试项目有 ProjectReference + 测试包，测试包不会进入生产输出。M0-06c 加 Serilog 前，它仍保持干净边界。

#### 本步没有验证/未包含什么

- 未创建/复制 `config/forgeline.json` 模板到输出；未提供默认路径 helper，未在 Desktop 启动时加载，未接 Host；Desktop 依赖与行为不变。
- 未实现用户偏好、窗口/主题恢复、原子保存、损坏文件备份或关闭保存。
- 未加入 Serilog/Serilog.Sinks.File（仍在中央包管理之外），未写日志文件，无全局异常边界，也没有日志级别与 Serilog 的运行时映射验证。
- 未做配置热重载/文件监视、schema 迁移、超大文件/畸形深度攻击、非 Windows 平台或本地化错误文案；没有 UI 配置页。

**下一步 M0-06c**：加入并实际验证 Serilog 4.4.2 + Serilog.Sinks.File 8.0.0（中央包管理/锁文件/构建），实现最小结构化文件日志初始化、由基础配置驱动的日志级别、全局异常边界和降级测试；不接 Desktop 主题/窗口偏好。详见 [M0 手册](iterations/M0.md)。

### M0-06c — Serilog 文件日志、基础配置级别与全局异常边界

**这一步回答：应用最早什么时候开始记日志、坏日志目录为什么不能拖垮启动、什么异常该记了以后退出、什么只记不改流程？**

#### 做了什么

- 在 `Directory.Packages.props` 正式登记并还原/构建验证：
  - `Serilog 4.4.2`（Apache-2.0）
  - `Serilog.Sinks.File 8.0.0`（Apache-2.0）
  - Infrastructure 直接 `PackageReference`；Desktop 经 `ProjectReference` 使用；没有 `Microsoft.Extensions.Logging`/第二个容器。
- Infrastructure 新增：
  - [AppPaths.cs](../platform/infra/ForgeLine.Infrastructure/Storage/AppPaths.cs)：基础配置路径、每用户数据/日志目录（`%LOCALAPPDATA%\ForgeLine\Logs`）与日志文件名 helper；空 LocalAppData 返回 null，由 Host/Factory 降级。
  - [AppLogging.cs](../platform/infra/ForgeLine.Infrastructure/Logging/AppLogging.cs)：`AppLoggingFactory.Create(logDirectory, AppLogLevel)`、`AppLogging`（可重复 Dispose、`FileLoggingEnabled`、`LogDirectory`、`InitializationFailure`）；`TraceLogSink` fallback；`UtcTimestampEnricher`；`AppLogLevel` → Serilog `LogEventLevel` 映射。
  - [GlobalExceptionBoundary.cs](../platform/infra/ForgeLine.Infrastructure/Logging/GlobalExceptionBoundary.cs)：`AppDomain.UnhandledException` 与 `TaskScheduler.UnobservedTaskException` 的实际订阅/释放。
  - `Properties/AssemblyInfo.cs`：`InternalsVisibleTo("ForgeLine.Infrastructure.Tests")` 供测试 internal 处理入口。
- Host 接线：
  - [App.xaml.cs](../platform/hosts/ForgeLine.Desktop/App.xaml.cs) 构造函数开头：读取基础配置 `AppContext.BaseDirectory/config/forgeline.json` → `AppLoggingFactory.Create` → `GlobalExceptionBoundary`（终止 flush 回调传 `_logging.Dispose`）→ 订阅 WPF `DispatcherUnhandledException` → 记录启动/配置事件。`OnExit` 记录 `ApplicationExiting {ExitCode}`，取消订阅并释放 logger。
  - 新增 [config/forgeline.json](../platform/hosts/ForgeLine.Desktop/config/forgeline.json) 模板（schemaVersion 1 + `logging.minimumLevel: Information`），csproj 复制到输出目录；基础配置仍只读。
  - Desktop 的 ProjectReference 增加 `ForgeLine.Infrastructure`；锁文件已更新。
- 新增测试：`AppLoggingTests` 与 `GlobalExceptionBoundaryTests`（日志 JSON 行/UTC 属性/级别过滤/级别映射/目录失败 fallback/空目录 fallback/重复 Dispose/路径；异常终止 flush、非终止、未观察任务 SetObserved、重复 Dispose）。

#### 日志格式与实现细节

- 文件：`%LOCALAPPDATA%\ForgeLine\Logs\forgeline-YYYYMMDD.log`；`JsonFormatter(renderMessage: true)`，逐行 JSON、UTF-8 无 BOM；`RollingInterval.Day`、`fileSizeLimitBytes = 10 MiB`、`rollOnFileSizeLimit = true`、`retainedFileCountLimit = 14`、`buffered = false`、`flushToDiskInterval = 1 秒`。正常退出/终止 flush 调用 `Dispose`。
- Serilog 默认 JSON `Timestamp` 是**带本地偏移**的 ISO-8601（例如 `+08:00`），不一定是 UTC。为落实 ADR 的 UTC 可检索字段，加入 `UtcTimestampEnricher`，每个事件的 `Properties.UtcTimestamp` 是带 `Z` 的 UTC 时间；这一点已由真实日志和日志测试验证，不能把顶层 `Timestamp` 误称为 UTC。
- `AppLoggingFactory.Create`：
  - 目录可用：创建目录 → `LoggerConfiguration.MinimumLevel.Is(mapped)` → `WriteTo.File(...)` → `CreateLogger`；
  - 目录为 null/空/空白、创建目录或文件 sink 失败：返回只写 `System.Diagnostics.Trace` 的 logger；`FileLoggingEnabled=false`、`InitializationFailure` 含异常类型/消息；随后写日志不抛新异常。
  - 过滤由配置级别驱动（例如 Warning 会过滤 Information）；级别映射与大小写已由配置加载器和日志测试覆盖。
- Host 启动事件：`ApplicationStarting` → `FileLoggingInitialized`（失败为 `FileLoggingUnavailable`）→ `ConfigurationLoaded`（/ `ConfigurationMissingUsingDefaults` / 每条字段错误的 `ConfigurationValidationError`）→ 退出 `ApplicationExiting`。`ConfigurationValidationError` 带 `ConfigurationStatus`、`ErrorCode`、`JsonPath`、`ConfigurationPath`、`Detail`，不记录完整配置文件。
- 全局异常：
  - AppDomain：有 Exception 写 Fatal（带异常与 `IsTerminating`）；非 Exception 对象写 Fatal 类型信息；`IsTerminating=true` 时调用 flush 回调。自身日志失败→Trace。
  - 未观察任务：Error（带 `ExceptionCount`）→ `SetObserved()`，不弹窗/不退出 UI。
  - WPF Dispatcher（Host）：Fatal → 一次简短中文 `MessageBox` → `Shutdown(1)`；`e.Handled=true`；处理程序重入直接关闭。**这条 WPF 路径仅接线/编译，未做真实异常注入实测**。

#### 实测结果

| 验证 | 实际结果 |
|---|---|
| 包/锁文件 | `Serilog 4.4.2`、`Serilog.Sinks.File 8.0.0` 在中央文件；Infrastructure 顶层包实际为这两个；Desktop 锁文件有对应传递项；`CI=true --locked-mode` 通过 |
| 测试 | `ForgeLine.Infrastructure.Tests` 51/51（原 33 + 新 18），`ForgeLine.UI.Tests` 15/15；Debug/Release 均通过；合计 **66 项** |
| 构建 | Debug/Release 全解决方案 0 警告 0 错误；`App` 构造期日志/异常接线通过编译 |
| 真实启动 | CUA 打开 Desktop，窗口标题 ForgeLine，Overview 正常；`%LOCALAPPDATA%\ForgeLine\Logs\forgeline-20261222.log` 实际写出 Startup、FileLoggingInitialized、ConfigurationLoaded、ApplicationExiting；逐行 JSON、无 BOM，`Properties.UtcTimestamp` 带 `Z`；关闭后残留进程 0 |
| 真实配置坏输入 | 临时把**输出目录** config 改成 `"minimumLevel":"trace"` + 未知 `"typo": true`（未改仓库源模板）；重新打开 Desktop 仍显示 Overview/SHELL；日志出现两条 `ConfigurationValidationError`：`InvalidValue` at `$.logging.minimumLevel`、`UnknownProperty` at `$.typo`；随后恢复输出配置 |
| 日志目录失败 | `AppLoggingTests` 中把日志目录放在一个普通文件之下，Factory 返回 Trace fallback 且写日志不抛；null/空目录同样 fallback |
| 尚未注入 | WPF Dispatcher 异常弹窗/退出、AppDomain 真实终止、14 文件/10 MiB/跨天滚动压力没有真实运行演练；仅单元测试逻辑和配置/真实启动验证 |

#### 要理解的概念

1. **结构化日志先有字段、后有文字**：`logger.Warning("ConfigurationValidationError ...", error.Code, error.JsonPath, ...)` 让 JSON 里保留可查询字段，而不是把信息拼进一坨字符串；级别/模板/属性由 Serilog 负责编码。
2. **日志初始化本身必须能失败而不拖垮应用**：日志不能成为启动单点故障。`Create` 遇到目录/权限/文件打开失败返回 Trace fallback 并暴露原因，Host 继续运行；`flushToDiskInterval` + Dispose 是在少量崩溃持久性与 I/O 成本间的取舍。
3. **UTC 与本地时间不是同一字段**：Serilog 的 `Timestamp` 带本地偏移；另加 `UtcTimestamp`（`Z`）才能跨时区/机器一致检索，不能凭“看起来像 ISO 字符串”就当作 UTC。
4. **异常边界是按来源分层的**：WPF UI 线程未知异常应提示并安全退出；AppDomain 致命异常无法恢复，只能尽力记 Fatal 并 flush；未观察任务异常可标记已观察后继续。把三者都“吞掉继续”是错误设计。
5. **依赖真正加入才算基线**：M0-06a 只查了 NuGet 元数据；本步才实际把 Serilog 加入中央版本/锁文件、还原、构建、跑测试和写真实日志。ADR 的决策和实现证据要分开记录。

#### 本步没有验证/未包含什么

- 用户偏好/窗口与主题持久化、首屏前应用偏好、保存/恢复失败处理（M0-06d）；尚未注册偏好存储。
- WPF Dispatcher 未处理异常的实际弹窗/退出验证（仅接线、编译和基础设施边界测试）；AppDomain 真实终止也未在测试中触发。
- 日志滚动的长时间压力（14 文件/10 MiB/跨天）、低磁盘/权限失败的 UI 提示、日志查看/上传、脱敏的完整工具链。
- 没有 `Microsoft.Extensions.Logging` 集成、没有第二容器、没有业务/PLC 日志；没有把日志暴露给 UI 库。

**下一步 M0-06d**：实现用户偏好 v1 存储（原子保存、损坏/未知版本备份、失败回退），Host 在首屏前应用主题与窗口偏好并保存；真实 CUA 验证重启保持。详见 [M0 手册](iterations/M0.md)。

### M0-06d — 用户偏好 v1、原子保存与首屏主题/窗口应用

**这一步回答：窗口主题、普通 bounds 和最大化状态怎样安全地保存下来，并在下一次首屏前恢复，同时坏文件/未知版本/写入失败不会把应用弄坏？**

#### 做了什么

- Infrastructure 新增 `Preferences/`：
  - `ThemePreference`（Dark/Light）、`WindowStatePreference`（Normal/Maximized）、`UserPreferences` / `WindowPreferences`（默认 1280×800、Dark、Normal、Left/Top 可空）；可序列化 DTO 的 `[JsonIgnore(WhenWritingNull)]` 保证无位置时不写 left/top。
  - `UserPreferencesStore`：`Load()` 返回 `Loaded`/`Missing`/`Invalid`/`UnsupportedVersion`/`Unreadable` + 默认值 + 字段级 `ConfigurationError`；`Save()` 原子写入。严格拒绝未知/重复字段、大小写错误、错误版本/类型/范围、left/top 不成对、BOM、注释/尾随逗号/损坏 JSON。
  - 原子保存：同目录 `preferences.<guid>.tmp`；`FileStream(FileOptions.WriteThrough)` 写完整 JSON，`Flush(flushToDisk:true)`；存在用 `File.Replace(...ignoreMetadataErrors:true)`，不存在用 `File.Move(...)`；失败清理 temp 并保留旧目标。
  - 无效 v1 的恢复：加载失败但属于 v1 可恢复内容，首次保存前 `File.Copy` 原文件到 `preferences.invalid-<UTC yyyyMMddTHHmmssfffZ>.json`；备份失败不覆盖；成功后写新文件并返回 `BackupPath`，后续保存不再重复备份。
  - `UnsupportedVersion`/`Unreadable` 本会话只读保护：用默认偏好启动，保存返回失败且不覆盖原文件；`Invalid` 才允许备份后重写。
  - `WindowPlacementResolver`：纯计算主工作区内的放置；最小可见面积 160×96 DIP；越界回退默认 bounds 居中；部分越界夹回工作区；尺寸大于工作区裁剪；无位置用保存尺寸居中；最大化为普通 bounds + Maximized。
- `AppPaths` 新增 `TryGetPreferencesPath()`（`%LOCALAPPDATA%\ForgeLine\preferences.json`）。
- Host 新增 [UserPreferencesCoordinator.cs](../platform/hosts/ForgeLine.Desktop/Services/UserPreferencesCoordinator.cs)：持有当前偏好，`UpdateTheme`/`UpdateWindow` 触发保存并写 `PreferencesSaved`、`PreferencesRecoveredFromInvalid` 或 `PreferencesSaveFailed`；保存失败只记日志，不抛未处理异常、不假装持久化成功。
- [App.xaml.cs](../platform/hosts/ForgeLine.Desktop/App.xaml.cs) 构造期加载偏好并记录 `PreferencesLoaded` / `PreferencesMissingUsingDefaults` / `PreferencesLoadError`（字段级，不记录坐标/全文）；`CreateShell()` 在解析 `MainWindow` 之前把 `ThemePreference` 映射成自己的 `ThemeMode` 并调用 `ThemeService.Apply`。注册 `UserPreferencesCoordinator` 供 VM/窗口注入。
- [MainWindow.xaml.cs](../platform/hosts/ForgeLine.Desktop/Views/MainWindow.xaml.cs) 构造期计算并设置 `Left/Top/Width/Height`（`WindowStartupLocation=Manual`），必要时设置 `WindowState=Maximized`；`Closing` 时用当前普通 bounds 或 `RestoreBounds` 加状态调用 `UpdateWindow`。
- [MainWindowViewModel.cs](../platform/hosts/ForgeLine.Desktop/ViewModels/MainWindowViewModel.cs) 主题切换成功后调用 coordinator 保存对应 `ThemePreference`。
- 新增测试 `UserPreferencesStoreTests` 与 `WindowPlacementResolverTests`（共 21 项）。
- 一个编译名称遮蔽：`App` 继承 WPF `Application`，文件里裸写 `ThemeMode` 被解析成新 WPF 的 `Application.ThemeMode` 实验属性（WPF0001/CS0176）。使用别名 `ForgeLineThemeMode = ForgeLine.UI.Theming.ThemeMode` 指向项目自己的枚举，未使用/关闭 WPF 实验 API。

#### 实测结果

| 验证 | 实际结果 |
|---|---|
| 自动测试 | Infrastructure 72/72（原 51 + 偏好/窗口放置 21），UI 15/15；Debug/Release 均通过，合计 **87 项** |
| 构建/还原 | Debug/Release 全解决方案 0 警告 0 错误；`CI=true dotnet restore ForgeLine.slnx --locked-mode` 通过；无本地 bin/obj |
| 真实启动 1（无偏好） | 窗口 `(320,116,1280,800)`，Dark，Overview；日志 `PreferencesMissingUsingDefaults Dark Normal`；切换 Light 后日志 `PreferencesSaved Light Normal`，文件立即保存 `theme: Light`；最大化后关闭，文件保留普通 bounds `(320,116,1280,800)` 且 `state: Maximized` |
| 真实启动 2（重启） | 窗口 bounds `(0,0,1920,1040)`（最大化），`Current theme: Light`，Overview 正常；说明主题在窗口创建前应用、窗口最大化状态恢复；切回 Dark、通过最大化按钮还原到 `(320,116,1280,800)`、关闭；文件写 `Dark/Normal/320,116,1280,800` |
| 真实启动 3（再重启） | Dark、`(320,116,1280,800)`、Overview 正常；关闭后无残留进程 |
| 真实损坏偏好恢复 | 临时把该用户 `preferences.json` 改为 `theme: Blue`、`window.width: 500` 后启动：仍以默认 Dark/1280×800 打开；日志两条 `PreferencesLoadError`（`InvalidValue` at `$.theme` 和 `$.window.width`）；点击 Light 后日志 `PreferencesSaved`、`PreferencesRecoveredFromInvalid`，生成 `preferences.invalid-20261222T093301192Z.json`（原损坏内容）且新 `preferences.json` 有效。测试后恢复测试前的有效偏好并删除测试 invalid 备份 |
| 单元测试重点 | 缺失文件不建文件、合法 v1 往返、省略 left/top、无效字段路径、重复/未知字段、BOM/损坏 JSON、未知版本不覆盖且不备份、不可读不覆盖、无效 v1 首次保存备份且只备份一次、目标被 `FileShare.Read` 锁住时保留旧字节并清理 temp、非法 bounds 拒写、窗口居中/裁剪/越界/最大化/非主显示器回退 |
| 未验证 | WPF Dispatcher 异常弹窗/退出（仍仅接线编译）、跟随系统、多显示器混合 DPI 的窗口保留、最小化关闭保留此前最大化状态、保存失败 UI 提示、真实鼠标拖动/点击（沿用前步未验证） |

#### 要理解的概念

1. **偏好存储与 UI 类型分开**：Infrastructure 只认识 `ThemePreference` / `WindowPreferences` 与 JSON/路径；`ThemeMode`、`Window`、`SystemParameters.WorkArea` 由 Host 映射。这样 UI 可以换、存储可以单测，不会把 WPF 类型泄漏进基础设施。
2. **原子替换保护旧数据**：先写同目录完整临时快照并刷盘，再 `File.Replace`；`File.Share` 锁定目标时测试证实旧文件字节不变、临时文件被清理。保存失败会写结构化日志，内存中的 UI 仍可使用——不能把失败包装成成功。
3. **恢复也有边界**：只有可识别的 v1 坏内容才在保存前备份并重写；未知 schemaVersion/不可读文件在当前会话保持只读，避免降级覆盖。备份是证据，不删除原损坏文件。
4. **首屏顺序影响体验**：主题在 `CreateShell` 解析窗口前应用，窗口位置在 `MainWindow` 构造函数里应用；这些发生在第一次渲染之前，重启实测 Light + Maximized 无需用户再次操作。窗口位置/DPI 是系统相关逻辑，因此只放在 Host + 纯计算 Resolver，不放进 Infrastructure 的 JSON store。
5. **保守的 M0 窗口策略**：只用主显示器 `SystemParameters.WorkArea` 验证；非主显示器保存坐标按越界回退，宁可绕回可见主屏也不恢复出看不见的窗口；最小化关闭保存 Normal 是明确的未完善边界，不宣称完全覆盖。
6. **默认值 + 严格校验**：偏好里的错误和基本配置一样整份回退默认，错误定位 JSON 路径；「Read Only」未知版本不覆盖，用户数据优先于方便。

#### 本步没有验证/未包含什么

- 没有跟随系统主题、主题切换动画；没有保存失败或日志目录不可用的界面提示/重试；Dispatcher 异常路径未实际注入。
- 没有多显示器混合 DPI 的完整 bounds 保留；不在主显示器工作区的保存位置会回退主工作区（已实现且测试了该行为）。
- 没有在普通拖动/缩放时实时保存，只在关闭时抓取；最小化关闭不保留此前最大化状态。
- 没有多进程同时写同一偏好的冲突合并、单实例互斥；不是加密偏好存储（仅主题/窗口信息）。
- 没有把用户偏好文件/日志提交仓库；真实测试后的 `%LOCALAPPDATA%\ForgeLine\preferences.json` 已恢复为 Dark/Normal/1280×800 的有效状态。
- 没有做新的 WPF 主题/导航视觉回归；本步主题切换和 Overview 正常，仅通过 CUA 观察。

**下一步 M0-07a**：定义 T0/T1/T2 和分段启动计时语义，加入轻量单调计时标记，写一次结构化启动汇总（无 PLC 时也成立），不先写未经测量的预算数字；随后 M0-07b 做 Release ≥10 次采样、p50/p95 与预算 ADR。详见 [M0 手册](iterations/M0.md)。

### M0-07a — 启动计时标记、T0/T1/T2 语义与单条 StartupSummary

**这一步回答：不靠启动画面或“感觉快”，怎样用低成本、单调时钟的标记测出启动各段，并只在就绪时写一条结构化汇总？**

#### 做了什么

- Infrastructure 新增 `Timing/StartupTimer.cs`：
  - `StartupStage`：AppStarted、ConfigurationCompleted、LoggingStarted、PreferencesCompleted、AppInitialized、ContainerRegistered、ThemeApplied、ShellConstructed、FirstFrameVisible、InterfaceReady、BackgroundCompleted。
  - `StartupSummary`（不可变 record，含各阶段从 T0 起的毫秒值、`T0StartedAtUtc`、`T0ToT1Ms`、`T0ToT2Ms`）。
  - `StartupTimer`：默认 `Stopwatch.GetTimestamp/Stopwatch.Frequency` 与 UTC 开始时间；内部构造函数可注入假时间戳/频率/UTC（测试用）；首次标记某阶段后重复标记不覆盖；未标记阶段为 null；`Snapshot()` 在锁内取一致快照。
- Host 接线：
  - `App` 第一个字段 `StartupTimer` 对象创建时取 T0（App 构造期最早可观测点，**不含 OS 进程创建/host/进入 App 前 JIT**）；在配置/日志/偏好/App 构造结束、`RegisterTypes` 结束、`CreateShell` 主题确认后、`MainWindow` 构造结束分别 Mark。
  - `RegisterTypes` 将 `StartupTimer` 和 `Serilog.ILogger` 注册到容器，`MainWindow` 注入。
  - `MainWindowViewModel` 在首次 `Overview` 导航成功（`NavigationResult.Result == true`）后触发 `InitialNavigationCompleted`。
  - `MainWindow` 订阅 `ContentRendered` 第一次发生时记 T1（`FirstFrameVisible`）；T1 与初始导航成功都完成后，通过 `Dispatcher.BeginInvoke(..., DispatcherPriority.ApplicationIdle)` 记 T2（`InterfaceReady`），并在同一时刻记 `BackgroundCompleted`（M0 无后台，`BackgroundWorkCount=0`）；之后只写一条 `StartupSummary {@StartupSummary} BackgroundWorkCount={BackgroundWorkCount}` 的 Information 日志，不逐点写盘/写日志。
- 新增《[STARTUP.md](conventions/STARTUP.md)》记录 T0/T1/T2、各阶段、测量口径、本次单次观测和未验证边界。
- 一个编译细节：Serilog 扩展方法 `Information` 的 `params object?[]` 不能用命名实参 `backgroundWorkCount:`，改为位置参数传入；未引入新包。

#### 实测结果

| 验证 | 实际结果 |
|---|---|
| 单测 | 新增 `StartupTimerTests` 3 项：所有阶段毫秒换算/缺失 null/首标记优先、4000Hz 换算、非法频率拒绝。Infrastructure 75/75 + UI 15/15，合计 **90 项**，Debug/Release 全通过 |
| 构建/还原 | Debug/Release 0 警告 0 错误；`CI=true --locked-mode` 通过；无本地 bin/obj |
| Release 实际启动（CUA 打开并关闭，Normal/Dark 偏好） | 日志 `StartupSummary` 事件一次，`BackgroundWorkCount=0`；`Properties.StartupSummary` 包含全部字段与 T0Utc；每次启动一条（两次 Release 启动各一条，无重复） |
| 本次单次值（不是预算结论） | Config 71.8 ms、Logging 143.9 ms、Preferences 178.8 ms、AppInitialized 179.0 ms、ContainerRegistered 542.9 ms、ThemeApplied 572.0 ms、ShellConstructed 806.6 ms、**T0ToT1≈1096.9 ms**、**T0ToT2≈1136.2 ms**、BackgroundCompleted≈1136.2 ms；`T0StartedAtUtc=2026-12-22T09:42:59.5968916Z` |
| 口径限制 | T0 为 App 内构造起点，不含 OS 进程创建/host/JIT；T1 是首次 `ContentRendered`；T2 是 T1+初始 Overview 导航成功后的 ApplicationIdle 回调（主界面就绪代理）；一次冒烟不是冷/热分类，不是 p50/p95，不能据此改预算/宣称达标 |
| 日志级别边界 | StartupSummary 在 Information 级别；若 `logging.minimumLevel` 设为 Warning 或以上，汇总会被过滤；M0-07b 采样需用默认 Information 配置并注明 |

#### 要理解的概念

1. **单调计时 > 墙上时钟**：从 T0 起的所有耗时用 `Stopwatch` 频率换算，不受系统时间调整影响；`T0StartedAtUtc` 只用于对齐 UTC。`StartupTimer` 接受假时间戳/frequency 是为了不靠 sleep 测逻辑。
2. **T0 的边界必须诚实**：代码只能从 App 对象构造开始计时；OS 进程创建、host 和 JIT 在它之前。M0-07b 若需要外部完整口径，要用外部启动器/Process.Start 采样，不能偷换 T0 定义。
3. **T1/T2 是代理指标**：T1 是首帧渲染事件；T2 要求 T1 与初始导航成功，再等 UI 调度器到 ApplicationIdle，代表可交互就绪；M0 无后台，BackgroundCompleted 与 T2 同步且明确 `BackgroundWorkCount=0`，不冒充 PLC 后台启动耗时。
4. **只在结束时写一条汇总**：各标记只做一次内存锁内 `Timestamp` 记录；在 T2 后做一次 `Snapshot()` + 一条 JSON 日志，避免逐点日志本身扰动启动计时。
5. **单次冒烟 ≠ 基线**：M0-07a 仅证明埋点/输出正确。至少 10 次 Release、冷/热分类、p50/p95 环境说明与预算 ADR 是下一微步骤 M0-07b，不能提前宣布 1.5 s/3 s 达标。

#### 本步没有验证/未包含什么

- 未做 ≥10 次采样、p50/p95、冷/热启动分类、预算 ADR 或优化；未测量 OS 进程创建到 App 构造的外部队列。
- 未做 UI 线程 >100 ms 阻塞的 ETW/dotnet-trace 专项；未验证无监控工具/卸载字段的其他环境。
- 未实现 PLC/后台服务就绪阶段；BackgroundCompleted 仅记录“无后台工作”的同刻状态。
- 本步真实 Release 启动再次验证了偏好让窗口恢复，但启动自动化窗口/鼠标拖动等仍沿用之前未验证边界；Dispatcher 异常注入未做。

**下一步 M0-07b**：在 Release 条件下目标机器测 ≥10 次，按默认配置与冷/热场景记录 T0→T1/T2 和分段，汇总 p50/p95 并在目标机器条件说明后写启动预算 ADR；必要时补外部进程创建计时口径。详见 [M0 手册](iterations/M0.md)。

### M0-07b — 当前开发机 Release 热启动基线、采样器与暂定启动预算 ADR

**这一步回答：如何用可重复的采样而不是单次冒烟，得到启动耗时的分布，并据此定预算？哪些数字还不能当作目标机/冷启动验收？**

#### 做了什么

- 新增 [scripts/measure-startup.ps1](../scripts/measure-startup.ps1)（PowerShell 7.5+，本机 7.6.5；`-Runs` 最少 10）：
  - 默认先 `dotnet build ForgeLine.slnx -c Release`（可 `-SkipBuild`）。
  - 对每次采样启动一个新 Release 进程；从共享读取的 JSON 日志中找该进程的新 `StartupSummary`（`T0StartedAtUtc` 作为唯一键）；再调用 `CloseMainWindow()`，验证退出码 0；样本间 200 ms。
  - 同时采集 **外部启动前→T2**：在 `Process.Start` 前用 `[DateTimeOffset]::UtcNow` 记录，再取日志事件的 `UtcTimestamp`；以及 **进程内 T0→T0 分段/T1/T2**（`StartupSummary` 的单调毫秒值）。外部指标包含 OS 进程创建/host/JIT，是近似口径；进程内是单调口径。
  - 1 次预热不计入；12 个有效热启动样本；按 `position=(n-1)*p` 线性插值算 p50/p95（n=12，p95 是排序第 11/12 值之间插值，不是 nearest-rank）。
  - 开始前按字节快照 `%LOCALAPPDATA%\ForgeLine\preferences.json`，在 finally 中恢复；不改其他用户数据；输出 JSON 到 `artifacts\startup-baseline\warm-startup.json`（本次另复制脱敏后的原始证据到 `docs/evidence/M0-07b-warm-startup.json`）。元数据只留仓库相对 exe 路径与 `%LOCALAPPDATA%` 占位，不含用户名。
  - 加入 sanity 校验：外部时间差非负、`externalStartToT2Ms >= externalStartToT0Ms`、T0→T1>0 且 T0→T2≥T0→T1。
- 首轮干跑发现并修正一个脚本 bug：PowerShell `ConvertFrom-Json` 默认把 ISO 时间字符串转成 DateTime，导致外部时间差出现约 -8 小时。改用 `ConvertFrom-Json -DateKind String` 保留原始 UTC 偏移后，外部→T0 约 200 ms、外部→T2 约 1.1 s，数量关系合理；该修正只影响采样器的外部口径，不影响 App 的单调 T0→T1/T2。
- 写入 [ADR-0007](../docs/adr/0007-startup-budget.md)：暂定热启动主预算为**外部启动前→T2 p95 ≤ 1500 ms**；当前开发机 12 样本 p95=1169.67 ms，满足但只在该范围内。不收紧门槛；保留 SCAFFOLD 的冷启动 3000 ms 为**待验证**目标，不声称达标；目标参考工控机与冷启动是 M0-07c。
- 更新 [STARTUP.md](../docs/conventions/STARTUP.md)（新增当前基线、采样器与命令说明）、ADR 索引、DEVELOPMENT_PLAN、M0 手册、AGENTS、README、BUILD、DEPENDENCIES、SCAFFOLD_PLAN。

#### 实测结果

环境：Windows 11 专业版 10.0.26200、Intel Core i7-10700F（8C/16T）、15.86 GB 内存、.NET SDK 10.0.401、PowerShell 7.6.5；Release exe SHA-256 `16CE56044FC10483C9AFB6388F69CB206D3403CEB3503A7F69CB44CCE15DC4AF`；默认 `logging.minimumLevel=Information`；偏好 Dark/Normal/1280×800；无 PLC/后台；当前开发机不是参考工业 PC。

| 指标（ms，n=12） | p50 | p95 | 最小 | 最大 |
|---|---:|---:|---:|---:|
| 外部启动前→T2（主预算指标） | 1113.83 | 1169.67 | 1069.43 | 1171.44 |
| 外部启动前→T0（补充观测） | 197.14 | 242.29 | 177.81 | 257.42 |
| T0→T1（首帧，观测项） | 862.24 | 910.09 | 839.10 | 914.73 |
| T0→T2（界面就绪，单调观测） | 905.42 | 961.15 | 872.24 | 972.58 |

分段 p50/p95（累计从 T0 起，ms）：Config 67.31/85.29、Logging 84.56/102.58、Preferences 119.72/137.23、AppInitialized 119.99/137.49、ContainerRegistered 324.81/338.50、ThemeApplied 352.33/372.78、ShellConstructed 583.09/614.23、FirstFrame 862.24/910.09、InterfaceReady 905.42/961.15、BackgroundCompleted 905.42/961.15。原始 12 个样本、1 个预热、元数据与百分位口径在 [M0-07b-warm-startup.json](../docs/evidence/M0-07b-warm-startup.json)。

其他验证：脚本默认构建 Release 成功（0 警告 0 错误）；两次采样运行均退出 0、每次采样进程正常关闭；完成后 `Get-Process ForgeLine.Desktop` 数为 0；偏好文件脚本前后字节恢复；没有重启系统。自动测试套件本步未改业务代码，仍为 Infrastructure 75 + UI 15 = **90 项**。

#### 要理解的概念

1. **两种口径要同时看**：进程内 T0→T2 是单调时钟、可分段、适合定位和回归；但 T0 从 App 对象构造开始，不含 OS 启动/host/JIT。外部“Process.Start 前→T2”更接近用户感知，却用 UTC 墙上时钟跨源相减，数值是近似值。ADR-0007 把外部指标作为主预算，把进程内指标作为单调观测，不混用。
2. **样本 vs 单次冒烟**：M0-07a 的单次 T2≈1136 ms 只证明管线通。M0-07b 做 1 次预热 + 12 个新进程样本，报告 p50/p95/min/max 和原始行，避免“挑最快一次”。n=12 的 p95 是插值，不是强统计保证，所以不据此收紧门槛。
3. **热 ≠ 冷，开发机 ≠ 目标工控机**：热是进程退出后再启动；冷是系统重启后的首次启动。开发机数据只能证明当前环节达标；目标机、冷启动、PLC 在线/离线仍需实测，不能默默替代。没有授权不重启机器。
4. **为什么预算先沿用 1500 ms**：实测 p95≈1.17 s 低于原暂定门槛约 22%，但单机单次 12 样本、未隔离环境不足以支持更激进阈值；先暂定接受原门槛，待目标机/冷启动复测再校准。
5. **脚本的日期陷阱**：PowerShell 7.6 的 `ConvertFrom-Json` 默认自动转日期；用 `-DateKind String` 保留原始 ISO 字符串再做 `DateTimeOffset.Parse(..., RoundtripKind)`，并加入非负/顺序断言，避免外部时间差被时区偏移污染。

#### 未验证/未包含

- 目标参考工控机热启动、系统重启后冷启动（≥10 次冷启动需要单独安排重启/采样协议）；目标机硬件、磁盘、驱动、杀软/系统服务影响未测。
- 冷启动 3000 ms 仍是待验证目标；未做出统计置信区间、多天/多构建复测、离群处理；未做 ETW/dotnet-trace 的 UI 线程 >100 ms 阻塞测量。
- 未测 Light 主题、无偏好首次启动、最大化窗口、多显示器/混合 DPI、PLC 在线/离线、带后台服务的启动；未改动产品业务代码。
- 外部时间差依赖运行期间系统时钟不跳变；目前是 UTC 墙上时钟跨源近似，不是外部单调时钟秒表。

**下一步 M0-07c（等待目标机与重启窗口）**：在目标参考工控机按同口径测 ≥10 次热启动并补测系统重启后的冷启动，复核暂定预算和门槛；完成后再关闭 M0-07，随后才进入 M0-08 CI/收口。详见 [M0 手册](../docs/iterations/M0.md) 与 [ADR-0007](../docs/adr/0007-startup-budget.md)。

### M0-06e — 中文只读日志查看脚本与首版事件词典

**这一步回答：日志文件保持机器可读的 JSONL，如何让人也能一眼看清“发生了什么、哪里错了”，而不破坏结构化日志和未来自动化？**

#### 做了什么

- 新增 [scripts/show-logs.ps1](../scripts/show-logs.ps1)（PowerShell 7.5+，`ConvertFrom-Json -DateKind String` 保留原始 UTC 偏移，当前 7.6.5）。脚本**只读** `%LOCALAPPDATA%\ForgeLine\Logs\forgeline-*.log`，不修改 JSONL、不改变应用运行时日志行为。
  - 默认输出最后 30 条匹配事件，每条一行中文摘要：`2026-12-22 17:32:58 [警告] 用户偏好加载警告...`。级别用颜色 + `[信息]/[警告]/[错误]/[致命]` 文字双重表达，不只靠颜色。
  - `-Level` 最低级别（默认 Information；Warning 包含 Warning/Error/Fatal）；`-Event` 事件名精确匹配、忽略大小写，支持逗号分隔或 PowerShell 数组；`-Tail` 过滤后取最后 N 条（0 在非 Follow 模式不显示历史，`-Tail 0 -Follow` 只看新行）；`-Details` 展示原始级别/UTC、异常堆栈、全部结构化字段（含 `StartupSummary.*`）和原始 JSON；`-Follow` 先显示 Tail 后以共享只读方式增量跟踪（Ctrl+C 停止）；`-NoColor` 纯文本用于管道/重定向。
  - 首版中文事件词典覆盖当前生产事件：ApplicationStarting、FileLoggingInitialized/Unavailable、ConfigurationLoaded/MissingUsingDefaults/ValidationError、PreferencesLoaded/MissingUsingDefaults/LoadError/Saved/SaveFailed/SaveUnavailable/RecoveredFromInvalid/UnavailableUsingDefaults、ThemePreferenceApplied/ApplyFailed、ApplicationExiting、StartupSummary、UnhandledUiException、UnhandledException、UnhandledNonExceptionObject、UnobservedTaskException。级别、主题（Dark/Light）、窗口状态（Normal/Maximized）、配置/偏好错误码都有中文；主题/错误码保留英文代码（如 `浅色 [Light]`、`值无效 [InvalidValue]`）。
  - 未知事件回退为 `未识别事件 {EventName}：{RenderedMessage}`；无效 JSON/缺关键字段的行跳过并 `Write-Warning`，不会让查看器崩溃。`MessageTemplate` 精确模板映射事件名（如 `Unhandled UI exception; application will shut down` → `UnhandledUiException`），未登记模板回退模板首词。
  - 只读共享文件，可一边运行应用一边查看；`-Follow` 用文件偏移读取增量，支持新文件/滚动文件从开头读取和截短重置；末尾不完整行等换行后再处理。脚本设置 UTF-8 控制台输出以便重定向中文正确。
- 两个在实际脚本测试中发现并修复的问题：
  1. 用 `pwsh -File show-logs.ps1 -Event A,B` 时，逗号值被 PowerShell 绑定成一个字符串；事件过滤器改为先按逗号拆分再 trim，直接 PowerShell 数组也继续兼容。
  2. 重定向子进程 stdout 时中文默认不是 UTF-8，`-NoColor` 输出乱码；脚本启动时设 `[Console]::OutputEncoding`/`$OutputEncoding` 为 UTF-8 无 BOM（某些宿主不可设置时忽略），Follow 重定向中文恢复正确。
- 文档：更新 [LOGGING.md](../docs/conventions/LOGGING.md) 新增“中文只读查看（M0-06e）”用法、事件词典表、验证和未包含边界；同时更新 DEVELOPMENT_PLAN、M0 手册、AGENTS、README、BUILD、DEPENDENCIES、conventions README、SCAFFOLD_PLAN、ADR-0006 的增补说明。M0-07c 按用户决定暂缓；M0-07 仍未关闭，不自动进入 M0-08。

#### 实测结果

| 验证 | 实际结果 |
|---|---|
| 真实日志默认/过滤 | 默认 `-Tail 5` 显示中文一行一条（文件日志/配置/偏好/启动完成/退出）；`-Level Warning -Tail 6` 只输出 4 条历史警告（配置校验/偏好加载）；`-Event StartupSummary -Tail 2` 只返回两条启动汇总并显示毫秒值 |
| `-Details` | `StartupSummary` 返回全部 `StartupSummary.*` 子字段与原始 JSON；合成的 `UnhandledUiException` 展示多行 Exception 堆栈；缺失字段仍能容错 |
| 合成日志词典 | `ConfigurationValidationError`、`PreferencesLoadError`、`PreferencesSaveFailed` 中文标题/错误码/JSONPath；`ThemePreferenceApplied`/`ApplyFailed`；`UnhandledUiException`/`UnobservedTaskException`；未知 `CustomEvent` 回退；损坏 JSON 行跳过并警告；`-Level Warning` 包含 Warning/Error/Fatal |
| 事件过滤 | 逗号分隔 `-Event ApplicationStarting,ApplicationExiting` 在 `pwsh -File` 下成功返回两条；未知 `CustomEvent` 在 `-Level Debug` 下以回退文本显示 |
| `-Follow` | 启动后追加一条 `PreferencesSaved`，stdout 只出现新行的中文摘要（旧 `ApplicationStarting` 不重复）；UTF-8 重定向正确；无残留 show-logs/pwsh 进程 |
| 回归 | 未改 C#、NuGet、运行时行为；90 项测试仍通过（Infrastructure 75 + UI 15）；仅新增/修改 PowerShell 脚本与文档 |

#### 要理解的概念

1. **存储与展示分离**：JSONL 是给 Serilog、后续自动化与诊断包的原始事实；中文展示是“视图”。直接把日志文件改成中文/缩进会破坏机器读取，也会让日志词典逻辑和写出逻辑耦合。现在原始 JSON 仍在 `-Details` 可见，中文只是摘要。
2. **事件词典而非逐条翻译**：模板/事件名稳定，错误码是枚举式值；同一词典可以给配置、偏好、启动、异常事件一致的中文。词典不认识的事件保留原始英文回退，保证向前兼容、不丢信息。未来 UI 查看器应复用同一事件名/中文摘要/详情分层。
3. **先给人结论，再给原始细节**：默认单行讲清“是什么 + 关键字段/路径 + 错误码”；`-Details` 才显示异常逐行堆栈、结构化字段和原始 JSON。这样扫日志能先找到问题事件，再下钻，不靠肉眼解析 JSON。
4. **只读与不阻塞应用**：脚本以共享只读打开日志，配合应用当前写入；不改文件、不发网络请求、不在启动关键路径加任何工作（只是开发/排障工具）。`-Follow` 用增量偏移，不用反复全量加载。
5. **脚本也有边界测试**：PowerShell 把逗号参数当字符串、重定向编码这类差异会造成“看似功能没问题但实际不能用”的陷阱；用真实 `pwsh -File` 调用验证过，才敢写进约定。

#### 未验证/未包含

- **UI 日志查看器仍未实现**（用户已知后续目标）：后续放诊断/维护页、按需加载、只读；不要将读文件/Serilog 依赖放进 `ForgeLine.UI`，也不要用启动画面或首屏成本换日志页。
- 没有日志上传、远程日志、脱敏矩阵、按设备/通道字段（M1 再添加）；没有颜色主题可配置/高亮搜索等 UI 功能；`-Follow` 未在长期跨午夜/高吞吐/10 MiB 滚动压力下测试。
- 词典是脚本内置，不是独立可版本化的数据文件；未来 UI 需抽取/复用这些映射。未知事件可读性仍依赖回退英文。
- 未改变 `GlobalExceptionBoundary`/Dispatcher 异常的实际注入覆盖（仍沿用 M0-06c 未验证边界）。

**状态**：M0-06e 已完成，M0-06 重新标记为全部完成；**M0-07c 已按用户要求暂缓**、M0-07 未关闭、M0-08 CI/收口等待。下一步由用户确认（恢复 M0-07c 或指定新的小步骤）。详见 [LOGGING.md](../docs/conventions/LOGGING.md)。
