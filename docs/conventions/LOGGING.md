# 最小结构化文件日志（M0-06c）

> 状态：M0-06c 已实现并实测。只包含最小启动/配置日志、日志级别和失败降级；用户偏好、UI 日志查看与远程日志尚未包含。

## 1. 依赖基线

`Directory.Packages.props` 中通过中央包管理固定：

| 包 | 版本 | 许可 | 用途 |
|---|---|---|---|
| `Serilog` | 4.4.2 | Apache-2.0 | 结构化事件/日志扩展点 |
| `Serilog.Sinks.File` | 8.0.0 | Apache-2.0 | JSON 行文件 sink、滚动与保留 |

两者实际还原并在 Infrastructure/Desktop Debug+Release 构建、锁文件中验证；没有引入 `Microsoft.Extensions.Logging` 或第二个 DI 容器。`Serilog`/`Serilog.Sinks.File` 属于 Infrastructure；UI 库不引用它们。

## 2. 路径、滚动与格式

- 目录：`%LOCALAPPDATA%\ForgeLine\Logs`（Host 通过 [AppPaths.cs](../../platform/infra/ForgeLine.Infrastructure/Storage/AppPaths.cs) 解析）。
- 文件：`forgeline-YYYYMMDD.log`（sink 路径模式 `forgeline-.log` + `RollingInterval.Day`）。达到 **10 MiB** 时按大小继续滚动，保留上限 **14 个文件**（sink 会清理最旧文件）。
- 写入：UTF-8 无 BOM、每行一个 JSON 对象、`buffered: false`、`flushToDiskInterval: 1 秒`；正常关闭时 `Dispose()` flush。行内容由 Serilog `JsonFormatter(renderMessage: true)` 产生。
- 字段：`Timestamp`（带本地偏移的 ISO-8601）、`Level`、`MessageTemplate`、`RenderedMessage`、`Properties`、`Exception`（如有）。`Properties.UtcTimestamp` 由 `UtcTimestampEnricher` 添加，是带 `Z` 的 UTC 时间，供跨时区/机器检索；不要把 `Timestamp` 当作必然为 UTC。
- 位置/轮转日志目前没有实测 14 文件上限、10 MiB 滚动和跨天切换的长期压力测试；这些由 sink 配置决定，列入后续回归。

## 3. 初始化与级别

代码：[AppLogging.cs](../../platform/infra/ForgeLine.Infrastructure/Logging/AppLogging.cs)。

- `AppLoggingFactory.Create(string? logDirectory, AppLogLevel minimumLevel)` 创建 `AppLogging`：
  - 创建日志目录；
  - 创建 `Serilog.Core.Logger`，使用 `JsonFormatter(renderMessage: true)` 和上述文件配置；
  - `AppLogging.Logger` 是 `Serilog.ILogger`，`FileLoggingEnabled`/`LogDirectory`/`InitializationFailure` 描述结果；
  - `Dispose()` 可重复调用，最后一次有效调用 flush 并释放 logger。
- 级别映射：`AppLogLevel.Verbose/Debug/Information/Warning/Error/Fatal` → `LogEventLevel` 同名级别；基础配置 `logging.minimumLevel` 控制过滤。默认 `Information`。
- **降级**：日志目录为 null/空/空白，或创建目录/打开日志文件抛错（权限、把目录路径指向文件等）时，返回只写 `System.Diagnostics.Trace` 的 fallback logger；`FileLoggingEnabled=false`、`InitializationFailure` 给出原因，不向调用者抛出。日志事件本身写出的异常不会让 UI 崩溃。
- 只在 Host 顶层初始化一个实例；没有静态 `Log.Logger` 全局可变单例。将来模块需要日志时按 ADR-0006，通过被允许的公共抽象接入，不直接引用 Serilog/Infrastructure。

## 4. Host 接线（M0-06c）

- [App.xaml.cs](../../platform/hosts/ForgeLine.Desktop/App.xaml.cs) 在构造函数最前面加载基础配置、创建 `AppLogging`、安装 `GlobalExceptionBoundary` 和 WPF `DispatcherUnhandledException`，然后才让 `InitializeComponent` / Prism 构建 Shell。
- 配置路径为 `AppContext.BaseDirectory/config/forgeline.json`；仓库模板 `platform/hosts/ForgeLine.Desktop/config/forgeline.json` 通过 `CopyToOutputDirectory=PreserveNewest` 复制到输出目录。应用只读它，永不写回。
- Host 启动事件（字段由结构化属性携带）：
  - `ApplicationStarting` → `FileLoggingInitialized`（或 `FileLoggingUnavailable`）→ `ConfigurationLoaded`；配置缺失为 `ConfigurationMissingUsingDefaults`，配置无效为每条字段错误一条 `ConfigurationValidationError`（含 `ConfigurationStatus`、`ErrorCode`、`JsonPath`、`ConfigurationPath`、`Detail`）；退出时 `ApplicationExiting {ExitCode}`。
  - 没有记录完整配置文件、用户偏好或设备/连接信息；M0 没有业务数据或密码。
- 这样 Host 的首屏前已有最小日志；实际启动行为说明见下表。App 退出时 `OnExit` 取消异常边界并 flush/dispose logger。

## 5. 验证

- `ForgeLine.Infrastructure.Tests` 新增日志/异常/路径测试；M0-07a 后完整 Debug/Release 测试：Infrastructure 75 项 + UI 15 项 = **90 项全部通过**。
- 覆盖：JSON 行/结构化属性/异常字段、`UtcTimestamp` 为 UTC、UTF-8 无 BOM、Warning 级别过滤 Information、六种级别映射、日志目录失败→Trace fallback 不抛、空日志目录 fallback、重复 Dispose、AppPaths 路径。
- `CI=true dotnet restore ForgeLine.slnx --locked-mode` 通过；Debug/Release 构建 0 警告 0 错误；Desktop/Infrastructure 已实际包含 Serilog 4.4.2、Serilog.Sinks.File 8.0.0。
- 真实启动 Desktop（CUA 打开/关闭，未改 UI 行为）：在 `%LOCALAPPDATA%\ForgeLine\Logs\forgeline-20261222.log` 实际出现 `ApplicationStarting`、`FileLoggingInitialized`、`ConfigurationLoaded`、`ApplicationExiting`，逐行 JSON、无 BOM，`Properties.UtcTimestamp` 带 `Z`；关闭后无残留进程。
- 真实降级验证：仅把输出目录 `artifacts/.../debug/config/forgeline.json` 临时改为带 `"minimumLevel":"trace"` 与未知 `typo` 的文件（未改源模板），Desktop 仍打开 Overview/SHELL 正常；日志出现 `ConfigurationValidationError`（`InvalidValue`/`$.logging.minimumLevel` 和 `UnknownProperty`/`$.typo`），随后恢复输出配置。源模板保持有效。

## 6. 尚未包含

- 用户偏好、窗口/主题持久化（M0-06d）；UI 中显示日志错误或保存失败提示。
- 日志查看器、日志上传、日志字段脱敏策略的完整矩阵、按设备/通道等业务字段的记录（M1 再添加）。
- 14 文件/10 MiB/跨天滚动压力和低磁盘空间处理的专项测试；未保证在 `%LOCALAPPDATA%` 不可写时界面有可见提示（仅 Trace fallback + 结构化摘要由后续 UI/诊断补）。
- 未以 `Log.Logger` 静态全局方式暴露；未在模块/业务项目中使用日志。
