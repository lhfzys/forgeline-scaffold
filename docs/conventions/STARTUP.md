# 启动计时约定（M0-07a）

> 状态：M0-07a 已实现计时标记、一次 `StartupSummary` 日志与测试；预算/ADR 与 ≥10 次 Release 采样属于 M0-07b，尚未完成。本文件只定义测量口径，不提前定门槛。

## 1. 时间点定义

| 标记 | 含义 |
|---|---|
| **T0** | `App` 对象的 `StartupTimer` 字段构造时（`App` 构造函数/配置读取之前）取得 `Stopwatch` 单调时间戳，并记录 `T0StartedAtUtc`。**不含 OS 进程创建、apphost/.NET host 启动、`Main` 入口与进入 App 构造前的 JIT**。M0-07b 若需要“从进程创建到 T2”的外部口径，须由启动采样器记录进程启动时间/原始日志另行说明，不能把这里的 T0 冒称 OS 进程开始。 |
| **T1** | `MainWindow` 第一次触发 `ContentRendered`（首个 WPF 内容渲染完成）的时刻；汇总字段 `FirstFrameVisibleMs` / `T0ToT1Ms`。 |
| **T2** | 主界面就绪代理点：T1 已发生 **且** 初始化导航成功进入 `OverviewView` 后，在 `DispatcherPriority.ApplicationIdle` 回调开始时记录；汇总字段 `InterfaceReadyMs` / `T0ToT2Ms`。此时窗口已显示、保存的主题和主工作区窗口 bounds 已应用、Overview 视图已加载、无阻塞遮罩。 |
| 后台完成 | M0 当前没有后台服务；`BackgroundCompletedMs` 在 T2 回调里紧接 T2 记录，日志同时带 `BackgroundWorkCount=0`。它不是 PLC/后台性能的验收数据。 |

所有相对毫秒值都从 T0 单调时钟起算（不依赖系统时钟跳变）；`T0StartedAtUtc` 是用于对齐/跨机器对照的 UTC 时间。标记只在内存中记录，首次写入某阶段后不会被重复覆盖。`StartupTimer.Snapshot()` 返回不可变 `StartupSummary`；未标记字段为 null。

## 2. 阶段标记

按调用顺序（值可能相等/顺序略有变化，均按初值-首次标记）：

1. `AppStarted`：`StartupTimer` 构造时自动 0 ms。
2. `ConfigurationCompleted`：基础配置读取返回后（成功/缺失/无效/不可读都会继续）。
3. `LoggingStarted`：`AppLoggingFactory.Create` 返回后。
4. `PreferencesCompleted`：偏好文件读取与 `UserPreferencesCoordinator` 创建后（缺失/无效回退也算完成）。
5. `AppInitialized`：`App` 构造函数末尾（异常边界已安装、日志/偏好已就绪）。
6. `ContainerRegistered`：`RegisterTypes` 末尾。
7. `ThemeApplied`：`CreateShell` 中应用/确认保存主题后、解析 `MainWindow` 前。
8. `ShellConstructed`：`MainWindow` 构造函数末尾（窗口 placement 已设置；尚未 Loaded/显示）。
9. `FirstFrameVisible`（T1）：窗口首次 `ContentRendered`。
10. `InterfaceReady`（T2）：T1 与初始 `OverviewView` 导航成功都完成后，在 `DispatcherPriority.ApplicationIdle` 调度回调中记录。
11. `BackgroundCompleted`：同在 T2 回调里，`BackgroundWorkCount=0`。

T1/T2 的汇总是单一日志事件：`StartupSummary {@StartupSummary} BackgroundWorkCount={BackgroundWorkCount}`，级别 **Information**。不逐点写日志、不在每个标记做磁盘 I/O。若基础配置把日志最低级别改得高于 Information（Warning/Error/Fatal），该汇总会被级别过滤——M0-07b 采样用默认 Information 配置，并在每次记录里注明日志级别与构建配置。

结构化日志里的 `StartupSummary` 对象包含：`T0StartedAtUtc`、`ConfigurationCompletedMs`、`LoggingStartedMs`、`PreferencesCompletedMs`、`AppInitializedMs`、`ContainerRegisteredMs`、`ThemeAppliedMs`、`ShellConstructedMs`、`FirstFrameVisibleMs`、`InterfaceReadyMs`、`BackgroundCompletedMs`、`T0ToT1Ms`、`T0ToT2Ms`；日志同时带 `BackgroundWorkCount` 和 `UtcTimestamp`。

## 3. 代码位置

- [StartupTimer.cs](../../platform/infra/ForgeLine.Infrastructure/Timing/StartupTimer.cs)：`StartupStage`、`StartupSummary`、单调计时 `StartupTimer`（默认 `Stopwatch.GetTimestamp/Stopwatch.Frequency/DateTimeOffset.UtcNow`；测试用内部构造注入假时钟）。
- [App.xaml.cs](../../platform/hosts/ForgeLine.Desktop/App.xaml.cs)：T0 字段、配置/日志/偏好/App 初始化/容器/主题标记；注册 `StartupTimer` 与 `ILogger`；`RegisterTypes` 结束标记。
- [MainWindowViewModel.cs](../../platform/hosts/ForgeLine.Desktop/ViewModels/MainWindowViewModel.cs)：首次 `Overview` 导航成功后触发 `InitialNavigationCompleted`。
- [MainWindow.xaml.cs](../../platform/hosts/ForgeLine.Desktop/Views/MainWindow.xaml.cs)：`ShellConstructed`、`ContentRendered` → T1、等待初始导航成功后 ApplicationIdle → T2；写一条 `StartupSummary`。

## 4. 本次验证（M0-07a）

- `ForgeLine.Infrastructure.Tests` 新增 `StartupTimerTests` 3 项：全部标记从 T0 的毫秒转换、首次标记不被重复覆盖、缺失标记返回 null、频率换算（4000 Hz）、T0 UTC 保留、非法频率拒绝。Debug/Release：Infrastructure **75/75**、UI **15/15**，合计 **90 项**全部通过；构建 0 警告 0 错误；`CI=true --locked-mode` 通过。
- Release 构建一次实际 CUA 启动/关闭，日志出现一条 `StartupSummary` 事件，`BackgroundWorkCount=0`，字段完整（JSON `Properties.StartupSummary` 含上述所有字段）。这次观测到的值（仅作管线冒烟，**不是预算结论**）：

| 字段 | ms |
|---|---:|
| T0 | 0（`T0StartedAtUtc=2026-12-22T09:42:59.5968916Z`） |
| ConfigurationCompletedMs | 71.7983 |
| LoggingStartedMs | 143.9378 |
| PreferencesCompletedMs | 178.7756 |
| AppInitializedMs | 179.0413 |
| ContainerRegisteredMs | 542.8649 |
| ThemeAppliedMs | 572.0341 |
| ShellConstructedMs | 806.5986 |
| FirstFrameVisibleMs / T0ToT1Ms | 1096.9055 |
| InterfaceReadyMs / T0ToT2Ms | 1136.2425 |
| BackgroundCompletedMs | 1136.2435 |
| BackgroundWorkCount | 0 |

- 观测条件：当前开发机 `net10.0` Release、默认 Information 配置、一次 CUA 启动（非正式冷/热分类，不含 OS 进程创建；未做 ≥10 次统计，不据此更改 SCAFFOLD_PLAN 的暂定预算或写 ADR）。
- M0-07a 不实现 Release 多次统计、p50/p95、冷热分类、外部 `Process.Start` 计时或启动预算 ADR；这些是 M0-07b。UI 线程 >100 ms 阻塞的 ETW 测量也尚未做。
