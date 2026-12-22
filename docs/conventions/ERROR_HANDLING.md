# 全局异常边界（M0-06c）

> 状态：M0-06c 已实现 .NET 进程级边界、WPF Dispatcher 处理接线与单元测试；尚未做真实鼠标/真实异常注入的 WPF Dispatcher 崩溃演练，也没有恢复/重试 UI。预期业务错误仍应就地处理，不依赖这里。

## 1. 边界与行为

| 边界 | 位置 | 行为 |
|---|---|---|
| WPF UI 线程未处理异常（`Application.DispatcherUnhandledException`） | [App.xaml.cs](../../platform/hosts/ForgeLine.Desktop/App.xaml.cs) 构造函数订阅 | 写入 `Fatal` 日志；`e.Handled=true`；显示**一次**简短中文错误提示；调用 `Shutdown(1)`，以非零退出码关闭，不继续未知 UI 状态。若处理程序重入，直接 `Shutdown(1)`；日志/弹窗自身失败仅写 `Trace`，不递归。 |
| 进程级未处理异常（`AppDomain.UnhandledException`） | Infrastructure 的 [GlobalExceptionBoundary.cs](../../platform/infra/ForgeLine.Infrastructure/Logging/GlobalExceptionBoundary.cs)，Host 构造时安装 | 有 `Exception` 时写 `Fatal`（带异常与 `IsTerminating` 属性）；非 Exception 对象写 `Fatal` 消息和类型；若 `IsTerminating=true`，尽力通过 `Action` flush（Host 传入 `_logging.Dispose`）。不能阻止/恢复进程终止，也不显示对话框。 |
| 未观察的任务异常（`TaskScheduler.UnobservedTaskException`） | 同一 `GlobalExceptionBoundary` | 写 `Error`（带聚合异常与 `ExceptionCount`），调用 `e.SetObserved()`；不弹窗、不退出 UI。 |
| 日志初始化失败 | `AppLoggingFactory.Create` | 切换为 `System.Diagnostics.Trace` fallback，记录 `FileLoggingEnabled=false` + `InitializationFailure`；不使启动崩溃。 |

所有异常日志都经过结构化字段；不记录口令/令牌/连接串。边界处理程序本身用 `try/catch` 包住，失败只写 `Trace`，避免异常处理链再次抛异常。

## 2. 生命周期与依赖

- `GlobalExceptionBoundary` 在 Infrastructure（非 WPF）订阅两个进程级事件，构造函数要求 `Serilog.ILogger` 和一个可选的致命 flush 回调；`Dispose()` 取消订阅且幂等。
- `App` 在构造函数中先创建日志、再创建异常边界、再订阅 WPF Dispatcher 事件，然后才进入 `InitializeComponent`/Prism 启动。`OnExit` 取消订阅、dispose 边界、flush/dispose logger。
- `GlobalExceptionBoundary` 的可测试处理方法是 internal；`ForgeLine.Infrastructure.Tests` 通过 `InternalsVisibleTo` 测试；这些测试不会真的引发 AppDomain 终止。
- 全局边界不是异常处理替代品：配置校验用结果对象，普通 IO/业务错误在发生处处理；不要把 `try/catch` 写在各处吞异常。

## 3. 已验证

- `GlobalExceptionBoundaryTests`（4 项）通过：
  - 终止型 AppDomain 异常 → `Fatal`、同一异常对象、`IsTerminating=True`、flush 回调调用 1 次；
  - 非终止型 → `Fatal`、不 flush；
  - 未观察任务异常 → `Error`、`ExceptionCount=2`、`Observed=true`；
  - 重复 Dispose 不抛。
- 日志下降/降级测试（见 [LOGGING.md](LOGGING.md)）覆盖日志目录失败仍可写 fallback、重复释放。
- 真实 Desktop 启动/关闭与坏基础配置仍打开 Shell 的证据见 [LOGGING.md](LOGGING.md) 第 5 节（不代表 Dispatcher 异常处理路径被注入测试）。
- 完整测试：M0-06d 后 Infrastructure 72 + UI 15 = 87 项 Debug/Release 全通过；构建 0 警告 0 错误；`CI=true --locked-mode` 通过。

## 4. 尚未验证/未包含

- 没有在真实 WPF UI 线程故意抛出异常来验证中文错误对话框、退出码与只弹一次的行为；代码已编译并接线，但属于未实测路径。后续需要专用非生产测试开关或独立测试宿主再验证，不能在正式应用里留故障注入入口。
- 无崩溃转储、自动重启、错误上报或恢复按钮；日志文件是唯一持久诊断。
- 没有覆盖多线程同时触发未观察任务异常压测；仅验证单次聚合异常。
