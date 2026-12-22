# 最小结构化文件日志（M0-06c）

> 状态：M0-06c 已实现并实测；M0-06e 已新增只读的[中文命令查看脚本](#6-中文只读查看m0-06e)。JSONL 文件格式保持不变；UI 日志查看器、日志上传和远程日志尚未包含。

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

## 6. 中文只读查看（M0-06e）

日志文件仍是 UTF-8 JSONL（机器/自动化的权威存储），**展示与存储分离**：不改日志内容，不把 `MessageTemplate` 改成中文，也不把重写后的文本写回文件。中文只读脚本 [scripts/show-logs.ps1](../../scripts/show-logs.ps1) 负责把一行 JSON 变成一个中文摘要；未来 UI 日志查看器复用相同的事件名/中文表述/详情分层。

### 用法

```powershell
# 默认：最后 30 条匹配事件的中文单行摘要；问题级别用颜色 + [警告]/[错误]/[致命] 文字双重提示
pwsh -NoProfile -File .\scripts\show-logs.ps1
pwsh -NoProfile -File .\scripts\show-logs.ps1 -Level Warning -Tail 50
pwsh -NoProfile -File .\scripts\show-logs.ps1 -Event StartupSummary,PreferencesSaveFailed -Details
pwsh -NoProfile -File .\scripts\show-logs.ps1 -Follow -Tail 0
```

- PowerShell 7.5+（`ConvertFrom-Json -DateKind String` 保留 ISO 时间字符串的 UTC 偏移；本机 7.6.5）。
- 默认目录 `%LOCALAPPDATA%\ForgeLine\Logs`，只读 `forgeline-*.log`；`-LogDirectory` 可指向测试/其它日志目录。脚本不改日志文件。
- `-Tail` 默认 30（过滤后取最后 N 条；0 表示非跟随模式不显示历史，`-Follow -Tail 0` 只看新行）；`-Level` 是**最低级别**（默认 `Information`，`Warning` 含 Warning/Error/Fatal）；`-Event` 是事件名精确匹配（忽略大小写，可逗号分隔或 PowerShell 数组）；`-Details` 打印原始级别/UTC、异常堆栈、全部结构化字段和原始 JSON 行；`-Follow` 先显示匹配的 Tail，再每 250 ms 跟踪新增行（Ctrl+C 停止）；`-NoColor` 输出纯文本，便于管道/重定向。
- 无效 JSON 行和缺少关键字段的行会跳过并写 `WARNING:`，不使查看器崩溃；未知事件回退为 `未识别事件 EventName：RenderedMessage`，不会因词典缺项丢日志。级别、主题（Dark/Light）、窗口状态、错误码和已知事件翻译成中文；主题/错误码同时保留英文代码（如 `浅色 [Light]`）便于检索。
- 输出编码设为 UTF-8（重定向/管道一致）；`-Follow` 只读共享允许应用继续写入，新文件/滚动文件从开头读取，文件被截短时从头重读。没有改动应用运行时的日志写入或 UI。

### 首版事件词典（M0-06e）

| 事件名 | 中文摘要（不逐字） |
|---|---|
| `ApplicationStarting` | 应用启动，含程序名/版本 |
| `FileLoggingInitialized` / `FileLoggingUnavailable` | 文件日志已启用 / 已降级为 Trace |
| `ConfigurationLoaded` / `ConfigurationMissingUsingDefaults` | 基础配置已加载 / 未找到配置，用默认值 |
| `ConfigurationValidationError` | 基础配置校验失败，字段路径 + 错误码 + 详情 |
| `PreferencesLoaded` / `PreferencesMissingUsingDefaults` | 偏好已加载 / 未找到偏好，用默认值 |
| `PreferencesLoadError` | 偏好加载警告，字段路径 + 错误码 + 详情 |
| `PreferencesSaved` / `PreferencesSaveFailed` / `PreferencesSaveUnavailable` | 偏好已保存 / 保存失败 / 保存不可用 |
| `PreferencesRecoveredFromInvalid` | 损坏偏好已备份并写入有效偏好（含备份路径） |
| `PreferencesUnavailableUsingDefaults` | 用户数据目录不可用，用默认偏好且无法保存 |
| `ThemePreferenceApplied` / `ThemePreferenceApplyFailed` | 已应用保存的主题 / 应用主题失败 |
| `ApplicationExiting` | 应用退出码 |
| `StartupSummary` | 启动完成：T0→T1 首帧、T0→T2 界面就绪、配置/容器/Shell 累计时间和后台工作数 |
| `UnhandledUiException` | 界面出现未处理异常，应用即将关闭（模板原文 `Unhandled UI exception; application will shut down`） |
| `UnhandledException` / `UnhandledNonExceptionObject` | 未处理异常 / 非 Exception 对象（含是否终止） |
| `UnobservedTaskException` | 未观察的任务异常 + 内部异常数量 |
| 未知事件 | 回退显示 `未识别事件 {EventName}：{RenderedMessage}` |

映射代码在脚本中（`$TemplateEventNames`、中文摘要 switch 与 `$ErrorCodeZh` 等）；测试模板/未来新增事件在词典补齐前走回退，不影响读取。**UI 日志页仍未实现**：后续放在诊断/维护功能里按需加载，复用同一套事件名、中文摘要和详情字段，且不要把读文件/Serilog 依赖放进 `ForgeLine.UI`。

### 本步验证（M0-06e）

- 真实日志（`%LOCALAPPDATA%\ForgeLine\Logs\forgeline-20261222.log`，含启动/配置/偏好/警告/启动汇总/退出）：默认 `-Tail 5` 是中文单行；`-Level Warning -Tail 6` 只返回 4 条警告/错误级别事件；`-Event StartupSummary -Tail 2` 只返回两条启动汇总（包含毫秒值）；`-Details -Event StartupSummary -Tail 1` 输出全部 `StartupSummary.*` 字段与原始 JSON。
- 合成事件日志验证：`ConfigurationValidationError`/`PreferencesLoadError`/`PreferencesSaveFailed` 字段与错误码翻译、`ThemePreferenceApplied`、`ThemePreferenceApplyFailed`、`UnhandledUiException` 的 `Exception` 多行堆栈、`UnobservedTaskException`、未知 `CustomEvent` 回退、损坏 JSON 行跳过警告、逗号分隔 `-Event` 数组、`-Level Warning` 包含 Warning/Error/Fatal。
- `-Follow -Tail 0` 实测：启动查看器后向日志追加一条 `PreferencesSaved`，只输出新追加的中文摘要（旧 `ApplicationStarting` 不重复）；UTF-8 重定向中文正确；随后清理临时测试进程/目录。
- 未改 C#/NuGet/应用运行行为；测试套件仍为 Infrastructure 75 + UI 15 = **90 项**。

## 7. 尚未包含

- UI 内的日志查看器/保存失败提示、日志上传、日志字段脱敏策略的完整矩阵、按设备/通道等业务字段的记录（后续诊断/维护功能或 M1 再添加）。
- 14 文件/10 MiB/跨天滚动压力和低磁盘空间处理的专项测试；未保证在 `%LOCALAPPDATA%` 不可写时界面有可见提示（仅 Trace fallback + 结构化摘要由后续 UI/诊断补）。
- 未以 `Log.Logger` 静态全局方式暴露；未在模块/业务项目中使用日志。
