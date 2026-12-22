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
