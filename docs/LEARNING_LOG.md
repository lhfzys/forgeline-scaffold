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
