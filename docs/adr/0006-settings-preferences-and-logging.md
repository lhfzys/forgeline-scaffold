# ADR-0006：基础配置、用户偏好与日志的边界

- 状态：Accepted
- 日期：2026-12-22
- 关联：[ADR-0001](0001-repository-and-modularity.md)、[ADR-0005](0005-verified-stack-baseline.md)、[M0-06](../iterations/M0.md)

## 背景与范围

M0-06 要建立最小但正确的“配置、用户偏好、日志”边界：只读基础配置、可写的用户主题/窗口偏好、原子保存和能定位到字段的校验错误、最小结构化日志与全局异常边界，同时不能在首屏前读数据库或连接 PLC。

本 ADR 决定边界与契约；**本微步骤不创建项目、不写实现、不新增包**。实现、包引入、锁文件与运行验证放在后续微步骤并分别留证。

明确不在本 ADR 内：

- 设备、通道、点表、采集周期等设备配置（M1；它们不能用这里的通用偏好存储代替）。
- 登录/密钥/数据库/多用户档案、配置加密、云端或远程日志、配置管理界面。
- “跟随系统”主题、窗口位置持久化之外的多显示器/高 DPI 完整策略、单实例互斥；未实现前不得写成已支持。
- 日志查看器、日志上传、诊断包或性能埋点细节（启动计时见 M0-07）。

## 决策

### 1. 归属与依赖方向

- 在 M0-06b 创建 **`platform/infra/ForgeLine.Infrastructure`**（`net10.0`，不引用 WPF/UI/Prism/DryIoc/WPF-UI）。它拥有：基础配置模型与校验、用户偏好模型与校验、原子文件写入、路径解析 helper、日志初始化。
- `ForgeLine.Desktop` 是唯一组合根：解析路径、创建存储与 logger、把验证后的偏好映射为 UI 动作；`ForgeLine.UI` 不读取文件、不知道 JSON、不引用 Infrastructure/Serilog，也不出现磁盘路径。
- Infrastructure 的主题偏好类型（如 `ThemePreference`，值为 `Dark`/`Light`）与 UI 的 `ForgeLine.UI.Theming.ThemeMode` 分开，由 Host 做显式映射；Infrastructure 不引用 UI。
- M0 只有 Host/Infrastructure 使用日志。将来模块需要日志时，其抽象放进模块被允许引用的公共契约（保持“模块不得引用 Infrastructure 实现”）；不要让模块直接引用 Serilog 或 Infrastructure。

### 2. 三类数据分开

| 数据 | 示例/内容 | 路径 | 运行期写权限 | 归属/说明 |
|---|---|---|---|---|
| 只读基础配置 | 日志级别等部署默认值 | `<AppContext.BaseDirectory>/config/forgeline.json` | **只读**；应用永不改写 | 随程序发布；管理员可编辑；用户可读到的示例文件在仓库模板中（实现时加入输出复制） |
| 用户偏好 | 主题、普通窗口 bounds、最大化状态 | `%LOCALAPPDATA%\ForgeLine\preferences.json` | 可由用户操作触发原子保存 | 每用户；不写到安装目录、仓库或 `artifacts/` |
| 运行日志 | 启动/配置校验/异常/就绪等事件 | `%LOCALAPPDATA%\ForgeLine\Logs\forgeline-<日期/序号>.log` | 追加/滚动，由 logger 写 | 不含配置/偏好的完整内容；不入库 |

- `%LOCALAPPDATA%` 通过 `Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)` 解析；为空或不可写时不崩、不偷偷写到安装目录：使用内存默认值并记录/降级日志。
- 存储和日志 API 接收明确路径/目录（便于测试），不要在小类里散落 `Environment.GetFolderPath`。路径解析集中在 Infrastructure 并可由 Host 注入。
- 偏好与日志不得写进仓库、`artifacts/`、程序安装目录或点表现场配置目录；这些目录也不随 Git 同步用户数据。

### 3. JSON 格式与基础配置 v1

用内置 `System.Text.Json`，不新增 JSON 包。文件为 **UTF-8 无 BOM**、camelCase 属性名、2 空格缩进、无注释/尾随逗号；枚举按稳定名称（拒绝未知值和大小写错误），未知字段和未知版本按校验错误处理，不能静默吞掉拼写错误。

基础配置 `config/forgeline.json` 初版只允许当前有消费者的字段：

```json
{
  "schemaVersion": 1,
  "logging": {
    "minimumLevel": "Information"
  }
}
```

- `schemaVersion`：必需，当前只接受整数 `1`。
- `logging.minimumLevel`：可选，默认 `Information`；允许 serilog 级别的稳定名称：`Verbose`、`Debug`、`Information`、`Warning`、`Error`、`Fatal`。
- 文件缺失：用全部默认值，写一条简短的 `ConfigMissing`/默认说明日志，不算异常。
- 读取失败、JSON 语法错误或任一项不符合 v1：**整份配置按默认值使用**，不改原文件；记录带 JSON 路径/行位置的结构化错误。以后扩大字段必须提升 schemaVersion 并先更新 ADR/测试。
- 应用不改写基础配置。若以后引入“用户覆盖的机器配置”，必须是新的文件/版本决策，不能把用户偏好写回这里。

### 4. 用户偏好 v1

`%LOCALAPPDATA%\ForgeLine\preferences.json`：

```json
{
  "schemaVersion": 1,
  "theme": "Dark",
  "window": {
    "left": 320,
    "top": 116,
    "width": 1280,
    "height": 800,
    "state": "Normal"
  }
}
```

- `schemaVersion`：必需，当前只接受整数 `1`。
- `theme`：可选，`Dark` 或 `Light`，默认 `Dark`；M0 不保存 `System`/跟随系统。
- `window`：可选；`left`/`top` 为有限 WPF 设备无关坐标（DIP），必须成对出现或都省略；`width` 缺省 1280、`height` 缺省 800；`state` 可为 `Normal`/`Maximized`，默认 `Normal`。`width`/`height` 必须为有限数且不低于当前 Shell 最小值（宽度 ≥ 1040、高度 ≥ 680），上限 sanity bound 16384。
- 保存的窗口 bounds 始终是**恢复态（normal）bounds**：最大化时也保存最大化前的 `left/top/width/height`，`state` 单独记 `Maximized`。`left/top` 省略时由宿主居中默认位置（不固定写死屏幕坐标）。
- 缺失文件/缺失字段：使用默认值。任何字段校验失败：整份 v1 偏好拒绝、全部采用默认值，并列出每个可发现的字段错误（至少 `file`、`jsonPath`、规则/期望、实际值摘要）；UI 仍打开，不崩。
- 读入后的应用由 Host 负责：若保存位置在当前显示器工作区之外（例如显示器拔掉）、少于可操作的可见区域或尺寸超过当前工作区，回退到居中的默认 bounds 并裁剪到可用工作区；不能把窗口恢复到不可见区域。M0 先验证当前屏幕的普通/最大化恢复；多显示器混合 DPI 的完整矩阵属未验证边界。
- 不保存当前路由/页面、不保存临时选择或其他业务状态；主题/窗口之外的偏好新增须另外说明字段和校验。

### 5. 校验错误与失败策略

- 预期内的非法输入用**结果对象** `{ value/defaults, errors }` 返回，不靠抛异常；每条错误定位到 `file` + `jsonPath`（如 `$.window.width`）或 JSON 解析位置（行/字节）+ 简短可理解的原因。UI/日志不得打印整份配置或用户目录以外的敏感内容。
- 文件缺失用默认值，不算错误；权限/IO 失败、损坏 JSON、未知字段、未知 schemaVersion、未知枚举/范围错误都属于可记录的问题，启动不因这些失败而终止。
- 偏好文件是**较新 schemaVersion** 或完全不可读时：本会话用默认值，**不自动覆盖**该文件（防止降级/破坏未知的新格式）；保存请求返回失败并记录原因。
- v1 偏好有校验错误：加载时保留原文件；第一次成功保存前，先把原文件保留为同目录的 `preferences.invalid-<UTC 时间戳>.json`（不删除、不改名丢失），备份失败则拒绝保存。备份成功后才原子写入新 v1 文件，并记录 `PreferencesRecoveredFromInvalid`（只记路径/错误码，不记全文）。
- 保存失败（权限、磁盘满、替换失败、备份失败）必须保留旧偏好文件，返回可记录的错误并清掉本次临时文件；不得让应用崩溃或把半截 JSON 写入目标。UI 层的非阻塞提示在实现步骤补齐，M0-06 不把它伪装成已存在。

### 6. 偏好原子保存算法

1. 在**目标文件同目录**创建唯一临时文件（例如 `preferences.<guid>.tmp`），写完整 v1 JSON；UTF-8 无 BOM，必要时 `FileStream.Flush(flushToDisk: true)`。
2. 同卷内原子替换：目标存在用 `File.Replace(temp, target, backup: null, ignoreMetadataErrors: true)`；目标不存在用 `File.Move(temp, target)`。不直接截断/覆盖目标文件，不先删目标。
3. 替换成功才算保存成功；任何异常 `finally` 中尽力删除临时文件，返回失败并保留旧目标；文件同步/替换的异常由 Host/Infrastructure 捕获并写结构化日志，不穿透为未处理 UI 异常。
4. 保存按**完整快照**进行；同一时刻只有一个写入操作（Host 的偏好协调器串行化）。窗口拖动/缩放事件不逐帧写盘：只记录最新的普通 bounds/最大化状态，在关闭时（或明确的节流点）保存；主题切换可立即请求保存。M0 不承诺多进程同时写同一用户偏好的冲突合并——原子替换至少保证不出现半份 JSON。
5. 首次目录不存在时按用户默认权限创建；不设置全局可写权限。偏好里不放密码/令牌/连接串，M0 不加密该文件（只含主题/窗口信息）；将来若加入敏感信息必须另立加密/权限 ADR。

### 7. 日志：Serilog 文件 sink + 结构化字段

- 计划在 M0-06c 加入并实测的包基线：**`Serilog` 4.4.2** 与 **`Serilog.Sinks.File` 8.0.0**（NuGet 元数据核查：均 Apache-2.0，均有 `net10.0` 目标；Sinks.File 8.0.0 依赖 Serilog 4.4.2）。版本经仓库根中央包管理、锁文件与实际构建测试后生效；本 ADR 不声称它们已经被还原。
- 选 Serilog 的原因：原生 message template + 结构化属性，成熟的文件滚动/保留；现有 WPF-UI/Prism/MediatR/Polly 没有提供文件结构化日志。M0 不使用 `Microsoft.Extensions.Logging` 的通用宿主/DI，不建第二个容器。
- 文件：`%LOCALAPPDATA%\ForgeLine\Logs\forgeline-.log`，滚动中每天一个（日期后缀）并在单文件达到 **10 MiB** 时滚动，保留 **14 个文件**（sink 的 `retainedFileCountLimit`；超过上限按 sink 规则清理最旧文件）。
- 格式：**每行一个 JSON 事件**（Serilog JSON formatter，UTF-8），包含 UTC 时间、级别、message template/渲染消息、结构化属性与异常（如有）。不把异常 stack trace 当消息拼接塞进字段。
- 最小级别来自基础配置 `logging.minimumLevel`；配置读取失败/日志初始化失败时使用 `Information` 并尽量记录降级原因。日志目录/文件打不开绝不能让应用崩溃或阻塞 Shell：降级到 `Trace`/debug 输出并让启动继续，同时不静默。
- 记录的事件示例（字段名是实现时要固定并测试的词汇）：`ApplicationStarting`、`ConfigurationLoaded`（状态/schema 版本/错误码集合）、`PreferencesLoaded`（状态/错误字段路径）、`UnhandledException`、`ShellReady`；正常 PLC 轮询 M1 才出现，且不得逐周期记录正常值。M0 不打印窗口坐标/偏好全文；不记录口令、令牌、完整连接串等敏感信息。
- 首屏前不要把日志用于重型初始化或逐事件同步磁盘刷写阻塞；若选择同步 flush，只用于启动汇总/异常等少量关键事件，具体在 M0-06c 实测并记录。

### 8. 全局异常边界

- 在 `App` 尽可能早的位置（构造期、第一次配置/偏好读取之前）安装并启动最小日志；处理程序注册失败不能静默。
- `Application.DispatcherUnhandledException`：记录带异常类型/消息/堆栈的结构化致命事件；给用户一次简短、非技术性的错误提示，然后以非零退出码关闭应用；不把未知状态继续运行，不把“已显示提示”当作恢复。设置 `Handled=true` 前确保只显示一次，处理程序内部异常只能降级到 `Trace`，不能递归弹窗。
- `AppDomain.CurrentDomain.UnhandledException`：尽力同步写入 `Fatal` 日志/flush（包括是否终止的标志），无法可靠阻止进程终止；不承诺对话框或状态恢复。
- `TaskScheduler.UnobservedTaskException`：记录所有异常（Error 级、带聚合信息），调用 `SetObserved()` 避免未观察异常升级；不弹窗、不中断正在运行的 UI。
- 异常边界是最后一道线，不代替每处的预期错误处理/校验；上游未知异常不能被静默吞掉。第一次完整验证包含“启动/UI 线程异常记录并安全退出”和“未观察任务异常已记录但应用继续”（具体在 M0-06c 的测试步骤做）。

### 9. 启动顺序（与 AGENTS 对齐）

```text
T0 进程启动
  → App 构造早段：最小日志与全局异常处理
  → 读只读基础配置：成功/失败结果；应用日志级别
  → 读用户偏好（主题/窗口）：缺失/非法回退默认，收集定位错误
  → 建 Prism 容器与 Shell；登记 ThemeService、存储/logger
  → 在首帧前应用保存的主题（Dark/Light；无偏好默认 Dark）
  → Shell 显示前/初始化时应用验证过的窗口 bounds（不把窗口放到不可见区域）
  → Shell 首帧可见；记录 ShellReady/后续启动汇总（M0-07 加 T0/T1/T2 计时）
  → 首屏之后才允许 PLC/采集/后台重活（M0 本阶段尚无 PLC）
```

主题/窗口偏好/基础配置都只是小文件读取；配置或偏好无效不能挡住 Shell 打开。具体 Prism 生命周期挂点（例如 App 构造/`OnStartup`/`CreateShell`）在 M0-06d 接线时以实际代码和运行结果验证，不能假设。

## 备选方案与否决

- **把所有东西（配置/偏好/日志）放程序目录**：安装目录可只读，且用户偏好/日志不应与机器/发行物混合；否决。
- **用注册表或二进制偏好**：难审查/难迁移/不利于测试与跨机器问题定位；M0 用可读 JSON。
- **自定义 JSON 序列化/手写文本日志器**：配置简单但日志滚动、保留、属性编码要重复造轮子；选 Serilog 成熟文件 sink。若 M0-06c 实测 Serilog 不兼容 .NET 10/锁文件/构建，则停下来记录事实并重新决策，不静默换库。
- **直接覆盖写目标文件**：断电/异常会留下半截 JSON；用同卷临时文件 + 原子替换，失败保留旧文件。
- **全局吞掉所有异常继续运行**：会掩盖损坏状态；只对未观察任务异常 `SetObserved`，UI 线程未处理异常记录后安全退出。

## 后果与实现步骤（M0-06 的后续微步骤）

1. **M0-06b（建议下一步）**：创建 `ForgeLine.Infrastructure`（net10.0）与基础配置 v1 的模型、只读加载、校验错误与测试；暂不接 Desktop/主题/窗口。
2. **M0-06c**：加入并验证 Serilog 文件日志初始化、基础配置的日志级别、全局异常边界与测试。
3. **M0-06d**：用户偏好 v1 存储/原子保存、Host 在首屏前应用主题与窗口偏好、关窗保存、错误/恢复策略与真实 CUA 验证。
4. 为 JSON 校验路径、未知字段/版本、原子失败保留旧文件、损坏文件备份、主题/窗口失败回退、日志降级等补 `ForgeLine.Infrastructure.Tests`（测试项目在首个实现微步骤创建）。

**仍未验证（本步）**：Serilog 包未加入/还原/编译；Infrastructure 项目、配置/偏好存储、原子写、日志/异常边界、首屏前主题/窗口应用、多显示器/DPI、单实例并发均尚未实现或测试。本 ADR 是边界决定，不是这些能力的完成证据。

## 实现进度

### M0-06b — 基础配置 v1 已实现（2026-12-22）

- 已创建 `platform/infra/ForgeLine.Infrastructure`（`net10.0`，无项目/包引用）与 `ForgeLine.Infrastructure.Tests`；`BaseConfigurationLoader.Load(filePath)` 只读解析 v1 并返回 `BaseConfigurationLoadResult`（`Loaded`/`Missing`/`Invalid`/`Unreadable` + 默认值 + `ConfigurationError` 列表）。
- 严格校验补充：UTF-8 BOM 拒绝、重复字段拒绝、JSON 注释/尾随逗号拒绝；错误带 `JsonPath`，语法错误带行/字节位置；读取/解析问题不抛异常。实现细节见 [CONFIG.md](../conventions/CONFIG.md)。
- 验证：Debug/Release 测试 Infrastructure 33 项 + UI 15 项全部通过；Debug/Release 构建 0 警告 0 错误；`CI=true dotnet restore --locked-mode` 通过。尚未接 Desktop、未写用户偏好、未加 Serilog、未做日志/异常边界。
- 本 ADR 中剩余的 M0-06c/06d 未验证项仍然有效。

### M0-06c — Serilog 文件日志与全局异常边界已实现（2026-12-22）

- 正式加入中央版本与锁文件：`Serilog 4.4.2`、`Serilog.Sinks.File 8.0.0`（Apache-2.0，net10.0）；实际还原/构建通过，Infrastructure 通过 PackageReference 使用，Desktop 经 ProjectReference 得到并显式引用 Infrastructure。
- 新增 `AppLoggingFactory` / `AppLogging`：`%LOCALAPPDATA%\ForgeLine\Logs\forgeline-YYYYMMDD.log`，JSON Lines（`JsonFormatter(renderMessage: true)`）、UTF-8 无 BOM、UTC 字段 `Properties.UtcTimestamp`、每日 + 10 MiB 滚动、保留 14 个文件、1 秒 flushToDiskInterval；按基础配置 `logging.minimumLevel` 映射到 Serilog 级别。日志目录不可用/打开失败时降级为 `Trace` sink，`FileLoggingEnabled=false` 且 `InitializationFailure` 记录原因，不抛异常。
- 新增 `GlobalExceptionBoundary`：`AppDomain.UnhandledException` → Fatal（带 `IsTerminating`，终止时调用 flush 回调）、`TaskScheduler.UnobservedTaskException` → Error（带 `ExceptionCount`）并 `SetObserved()`；自身异常只写 Trace。
- Host 接线：`App` 构造函数最前读基础配置、创建日志与异常边界、订阅 `DispatcherUnhandledException`；`OnExit` 写 `ApplicationExiting` 并释放/取消订阅。`config/forgeline.json` 模板复制到输出目录。Dispatcher 处理路径：Fatal、一次简短中文弹窗、`Shutdown(1)`；**未进行真实 UI 异常注入，仍是未实测路径**。
- 验证：Infrastructure 测试 51 项 + UI 15 项 = 66 项，Debug/Release 全通过；构建 0 警告 0 错误；`CI=true --locked-mode` 通过。真实 Desktop 启动写出 ApplicationStarting/FileLoggingInitialized/ConfigurationLoaded/ApplicationExiting（含 `UtcTimestamp`）；临时坏输出配置仍打开 Shell 并在日志记录字段级 `ConfigurationValidationError`。保存偏好、窗口/主题首屏应用仍未实现（M0-06d）。

### M0-06d — 用户偏好、原子保存与首屏应用已实现（2026-12-22）

- 新增 `UserPreferencesStore`（`Preferences/`，Infrastructure）：v1 偏好加载状态 `Loaded`/`Missing`/`Invalid`/`UnsupportedVersion`/`Unreadable`、严格字段校验与字段级 `ConfigurationError`；`Save` 用同目录临时文件 + WriteThrough/Flush + `File.Replace`/`File.Move` 原子替换，失败保留旧目标并清理临时文件；损坏 v1 首次保存前备份为 `preferences.invalid-<UTC>.json`；未知 schemaVersion/不可读不覆盖；不可读/未知版本保存返回失败；无外部并发合并。
- 新增 `WindowPlacementResolver`：基于主工作区（`SystemParameters.WorkArea`）居中保存的尺寸、最小可见面积 160×96、越界回退默认 bounds、裁剪超大尺寸、部分越界夹回工作区、保存普通 bounds + `Maximized` 状态。M0 仅验证主显示器；非主显示器保存位置会按越界回退，混合 DPI 未验证；最小化关闭按 Normal 保存。
- Host 接线：App 构造期加载偏好（错误写 `PreferencesLoadError` 结构化字段，不写坐标/全文）；`CreateShell()` 解析窗口前把 `ThemePreference` 映射到 `ThemeMode` 并应用；`MainWindow` 构造期应用普通 bounds/最大化，`OnClosing` 用普通/`RestoreBounds` 保存；`UserPreferencesCoordinator` 在主题切换/关闭时保存并记录 `PreferencesSaved`/`PreferencesSaveFailed`。保存失败/偏好不可用目前只记日志，无界面提示。
- 验证：Infrastructure 72 项 + UI 15 项 = **87 项** Debug/Release 全通过；构建 0 警告 0 错误；`CI=true --locked-mode` 通过。真实 CUA 三次启动：无偏好→Dark 1280×800；切 Light、最大化关闭→文件保存 Light+普通 bounds+Maximized；重启 Light 最大化；切回 Dark、还原关闭→重启 Dark 1280×800；损坏 theme/width 的偏好启动后回退默认并记录字段错误，切 Light 后产生 invalid 备份并写有效新文件（测试后恢复原偏好、清理测试备份）。详见 [PREFERENCES.md](../conventions/PREFERENCES.md)。
- 全部 M0-06 已实现；未验证/未包含：跟随系统、多显示器混合 DPI、最小化关闭保留此前最大化状态、保存失败 UI 提示、跨进程并发合并。
- M0-06e 增补：`scripts/show-logs.ps1` 只读展示 JSONL 日志，中文事件词典/级别颜色/筛选/详情/跟踪；不改日志文件格式与 Serilog 边界。UI 日志查看器仍未包含，后续放诊断/维护页并复用事件词典。
