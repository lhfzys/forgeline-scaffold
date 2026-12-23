# ForgeLine 开发执行计划

> 这是可更新的执行看板；稳定的方向与取舍见 [SCAFFOLD_PLAN.md](SCAFFOLD_PLAN.md)，AI/协作者必须遵守的规则见根目录 [AGENTS.md](../AGENTS.md)。
>
> 最后更新：2026-12-22。M0-06e 中文只读日志查看已完成（[LOGGING.md](conventions/LOGGING.md)）；M0-07a/07b 当前开发机热启动基线已完成（[ADR-0007](adr/0007-startup-budget.md)）。**M0-07c 目标参考工控机与冷启动已按用户要求暂时搁置**，M0-07 仍未关闭；未安排下一自动微步骤（M0-08 CI/收口需等待 M0-07 关闭）。微步骤见 [M0 执行手册](iterations/M0.md)，学习摘要见 [学习记录](LEARNING_LOG.md)，计时口径见 [STARTUP.md](conventions/STARTUP.md)，配置/偏好/日志见 [CONFIG.md](conventions/CONFIG.md) / [LOGGING.md](conventions/LOGGING.md) / [ERROR_HANDLING.md](conventions/ERROR_HANDLING.md) / [PREFERENCES.md](conventions/PREFERENCES.md)。

状态：`[x]` 已完成并留下证据；`[~]` 当前进行；`[ ]` 未开始；`[!]` 阻塞，需先决策。每次只推进一个 `[~]`；同一里程碑内可以调整次序，但必须先更新本文件。

> 目标形态全景（评审稿，2026-12-23）：[ARCHITECTURE.md](ARCHITECTURE.md)。它不是新的 ADR；评审确认后再同步为计划/决策更新。

## 1. 执行方式

每个任务按同一个小循环走：

1. **读约束**：本任务的验收条件、相关 ADR、`AGENTS.md` 红线。检查工作区是否干净。
2. **先做最小验证**：不先铺一堆空项目或抽象。能用最小样例回答的问题，不靠猜。
3. **实现并自检**：构建、测试、手动检查哪些项写清楚；失败就记录，不把失败写成通过。
4. **留下证据**：命令结果、日志/截图、关键性能数字或 ADR。只在任务确实完成后把状态改为 `[x]`。
5. **提交并更新看板**：一个任务一个可独立回滚的提交；更新本表“结果/证据”和下一焦点，再进入下一步。

**粒度规则**：只把当前和下一项任务拆到“一次能做完、能验证、能说明白”的微步骤；后面的里程碑保持粗粒度，临近时再拆，避免提前写死实现。每完成一个微步骤，除了报告结果，还要用本项目实际代码解释一个关键概念；未验证不能标完成。详细学习节奏见 [M0 执行手册](iterations/M0.md)。

每个里程碑结束做一次短复盘并校准后续计划：

- 哪些工作比预估慢，原因是工具/许可/硬件/设计不清，还是范围膨胀？
- 启动预算、测试时间、构建时间有没有回退？有数据才优化。
- 哪些工作应该合并、删除或后移？写入“计划调整记录”，不直接堆功能。
- 新想法先放“待评估/停车场”，没被当前里程碑需要就不实现。

## 2. 当前基线与决策

| 项目 | 已确定 |
|---|---|
| 产品 / 仓库 | ForgeLine；本机工作副本 `D:\workspace\dsh-wpf\ForgeLine`，其他电脑可克隆到任意路径，仓库不依赖绝对盘符 |
| 远程 | `git@github.com:lhfzys/forgeline-scaffold.git`，`origin` |
| 平台 | .NET 10（当前 SDK 10.0.401）；WPF；目标 `net10.0-windows` |
| UI | WPF-UI 4.3.0（MIT）；默认深色、完整浅色，主题可切换 |
| 组合 / 消息 | Prism 8.1.97（MIT，技术验证通过待收口）；MediatR 12.4.1（Apache-2.0）；Polly.Core 8.9.1（按操作建管道） |
| 模块方式 | 编译期 Prism 模块先做；运行期 DLL 插件后置 |
| PLC | 先做西门子 S7-1500 系列的 1512；实际 CPU 型号/固件待现场确认，不阻塞 M0 |
| v0.1 | 小内核：壳、主题、配置日志、连接/采集、基本类型读写、测试与交付；数据库/安全/配方/报表/图表后置 |

已落盘决策：[ADR 索引](adr/README.md)。Prism 8 的最终采用以 M0-02 实测结果为准；若失败，先停下重新评估，不自动升级到 Prism 9。跨电脑环境与接续见 [ENVIRONMENT.md](ENVIRONMENT.md)；我作为 AI 助手推进单步时使用仓库内的 [forgeline-step 技能](../.agents/skills/forgeline-step/SKILL.md)。

## 3. 里程碑总览

| 里程碑 | 目标 | 状态 |
|---|---|---|
| P0 / M0 基线 | 仓库、规则、中央包管理、独立 UI 类库、兼容性验证、能启动的壳 | `[~]` M0-03/04/05/06 已完成（含 M0-06e 日志可读化）；M0-07a/07b 当前开发机热启动基线已完成；M0-07c 目标机/冷启动按用户要求暂缓 |
| M1 数据闭环 | 假通道、连接监督、1512 读、点表/采集/质量、无重试写、诊断 | `[ ]` |
| M2 可复用界面 | 截图风格仪表盘、独立 UI 组件、设备中心、模块模板、启动回归 | `[ ]` |
| M3 交付 v0.1 | 发布脚本/包、CI、许可清单、文档、tag | `[ ]` |

## 4. 任务看板

### M0 — 仓库基线与可启动的壳

| ID | 任务 | 交付与验收 | 依赖 | 状态 |
|---|---|---|---|---|
| P0-01 | 仓库定位与文档迁移 | `ForgeLine/` 为独立仓库根；`AGENTS.md`、规划、ADR、开发计划在仓库内；参考目录留在仓库外。 | — | `[x]` |
| P0-02 | Git 基线 | `main` 初始提交、`origin` 已关联；`git ls-files` 无参考项目/生成物/密钥。 | P0-01 | `[x]` |
| P0-03 | 跨电脑接续与单步工作流 | `ENVIRONMENT.md`、`check-environment.ps1`、项目级 `forgeline-step` 技能与 M0 微步骤手册；第二台电脑可以只凭仓库恢复上下文、检查工具并知道下一单步。 | M0-01 | `[x]` |
| M0-01 | 空解决方案与技术基线 | `ForgeLine.slnx`、`global.json`、`.gitignore`；记录 SDK 与仓库约定。 | P0-01 | `[x]` |
| **M0-02** | **Prism 8.1.97 兼容性验证** | 用临时最小 WPF 工程按 [M0 手册](iterations/M0.md) 的 6 个微步骤验证：`.NET 10` 下 Prism.DryIoc.Wpf 8.1.97 可启动；模块注册、Region 导航、VM 注入正常；WPF-UI 4.3 主题可切换；MediatR 12.4.1、Polly 8.9.1 能在同一组合根注册并被解析。结果、限制与版本写入 ADR；临时工程不进入正式解决方案。 | M0-01、P0-03 | `[x]` 验证门通过，spike 已清理，ADR-0005 落盘 |
| M0-03 | 正式项目骨架与构建约束 | 只创建本阶段需要的项目（宿主、UI、测试等）；目录和项目引用符合 AGENTS；`Directory.Build.props` 与仓库根中央包管理 `Directory.Packages.props` 落盘（`PackageReference` 不写 `Version`）；不出现空壳功能。 | M0-02 通过 | `[x]` 03a/03b/03c 全部通过，Desktop 启停已实测 |
| M0-04 | 通用 UI 基础 | `ForgeLine.UI` 独立项目：深浅两套主题资源、语义 token、最小基础样式；依赖只有 WPF/WPF-UI/通用库；资源键完整性可检查。 | M0-03 | `[x]` 04a/04b 已完成：深/浅色板 + 运行时主题切换 |
| M0-05 | Shell 与导航 | `ForgeLine.Desktop` 可启动；单一 Prism 导航；WPF-UI 只负责菜单/外观；至少两个占位页可切换，选中态与返回不走两套路由。 | M0-04 | `[x]` 05a/05b 已完成：静态 Shell + 两页经唯一 Prism 导航切换 |
| M0-06 | 配置、日志与偏好 | 只读基础配置 + 用户主题/窗口偏好；原子保存、校验错误可定位；最小日志/全局异常边界；首屏前不读数据库/不连 PLC。 | M0-03 | `[x]` M0-06a/06b/06c/06d/06e 全部完成 |
| M0-07 | 启动计时与首轮基线 | 记录 T0/T1/T2 和分段耗时；在目标机器 Release 条件测 ≥10 次；记录 p50/p95，校准预算 ADR；无 PLC 时也测。 | M0-05、M0-06 | `[~]` M0-07a/07b 当前开发机热启动基线已完成；M0-07c 目标机/冷启动**按用户要求暂缓** |
| M0-08 | CI 与里程碑收口 | Windows CI 还原/构建/测试；README、启动/主题规范；复盘并更新 M1 估算；打 M0 检查点。 | M0-02～M0-07 | `[ ]` |

**M0 退出条件**：完整冷启动不靠启动画面遮挡；深浅主题无缺失资源；Shell 无需 PLC/数据库即可操作；实际起停时间有记录；组合根、依赖边界与许可基线有 ADR；新增项目没有把后置能力带进来。

### M1 — 西门子 1512 可信数据闭环

| ID | 任务 | 交付与验收 | 依赖 | 状态 |
|---|---|---|---|---|
| M1-01 | 契约最小集 | `Contracts.Core`/`Contracts.Devices`：结果/错误、质量、时间戳、连接状态、点表/快照 DTO；不引用 WPF/驱动/DI 容器。 | M0 收口 | `[ ]` |
| M1-02 | 连接运行时与假通道 | 每设备状态机、串行通道、监督器、退避与抖动、停止上限；假通道可注入失败/延迟/丢失响应；单测覆盖状态迁移和停机关闭。 | M1-01 | `[ ]` |
| M1-03 | S7 库决策与适配器读路径 | 记录候选库比较（1512 兼容、类型/批量读、错误语义、维护/许可），选定后只进入 Siemens 项目；地址/类型解析有单测；假通道读通。 | M1-02 | `[ ]` |
| M1-04 | 点表、采集与质量 | 逻辑点名→设备/地址/类型/周期；按周期合批的采集器；最新值存储；断线后坏质量/陈旧，重连后恢复 Good；UI 刷新节流接口。 | M1-03 | `[ ]` |
| M1-05 | 安全写路径 | 读写权限检查在边界；写只发送一次，超时返回未知/待确认；重连不重放；批量写不重放；假通道测试覆盖。 | M1-04 | `[ ]` |
| M1-06 | 设备配置与诊断页 | 可配置 IP/端口/机架/插槽/超时/心跳与基础点表；测试连接有短超时/取消；状态、最后错误、下一重试、质量可见；配置非优化 DB 提示。 | M1-04、M0 UI | `[ ]` |
| M1-07 | 1512 真机/仿真验收 | 连接、值读写、断线/恢复、错误配置、退出、无重试写按清单通过；记录型号/固件/TIA 条件、日期、原始结果；未做项目显式写未验收。 | M1-05、M1-06 + 现场条件 | `[ ]` |

**M1 退出条件**：PLC 不可达时 Shell 启动不受影响；正常读/断线/恢复/写安全由自动化测试和真机（或注明仿真的结果）共同支持；不存在直接调用协议库的 UI/应用服务。

### M2 — 可复用界面与模块

| ID | 任务 | 交付与验收 | 依赖 | 状态 |
|---|---|---|---|---|
| M2-01 | 可复用组件与主题矩阵 | KPI 卡、状态徽标、信息卡、表格、表单、空/忙/错状态；深浅两主题逐项验收；状态不只靠颜色。 | M0 UI、M1-06 | `[ ]` |
| M2-02 | 仪表盘样例模块 | 参考截图的深色信息层级和配色，布局自适应 1366×768 及以上；用真实采集/设备状态，不以假业务数据冒充；图表后置。 | M2-01、M1-04 | `[ ]` |
| M2-03 | 模块模板与扩展指南 | 真实验证：用模板新增一个可见模块，不改 Shell 导航逻辑；说明如何注册页面、配置、服务和测试；符合依赖红线。 | M2-02 | `[ ]` |
| M2-04 | 启动/交互回归与复盘 | 重测启动预算和导航/主题切换；检查 UI 阻塞、资源泄漏与刷屏日志；复盘削减不必要工作，更新 v0.1 发布清单。 | M2-02、M2-03 | `[ ]` |

### M3 — 可交付 v0.1

| ID | 任务 | 交付与验收 | 依赖 | 状态 |
|---|---|---|---|---|
| M3-01 | 发布与安装基线 | 框架依赖 win-x64 发布脚本/包；干净机器按 README 可运行；应用数据与安装目录分离；不默认开启未经验证的裁剪/R2R/自包含。 | M2 收口 | `[ ]` |
| M3-02 | CI 与发布检查 | CI 构建/测试/打包产物；版本、锁文件、依赖许可清单；检查发布包不含参考文件、私钥、现场数据和不应交付的依赖。 | M3-01 | `[ ]` |
| M3-03 | 文档与交接演练 | 新同学按文档能从克隆到运行、切换主题、连仿真、读点表、查诊断、定位故障；记录缺少前提时如何降级；更新 AGENTS/规范。 | M3-01、M3-02 | `[ ]` |
| M3-04 | v0.1.0 发布 | 全量验收、许可和已知限制清单；annotated tag；远程 push。 | M3-01～M3-03 | `[ ]` |

## 5. 迭代进展与下一步

**M0-02 已于 2026-12-22 完成并关闭。** 仓库外临时工程和检查用控制台均清理，正式骨架不含探针代码。已通过：最小 WPF、WPF-UI 主题、Prism 宿主/DI、模块/Region/导航、MediatR/Polly 同容器。验证矩阵、限制与正式实现规则汇总在 [ADR-0005](adr/0005-verified-stack-baseline.md)。

1. `[x]` `M0-02a` 仓库外最小 WPF 工程启动——2026-12-22 已通过。
2. `[x]` `M0-02b` WPF-UI 4.3 深浅主题切换——2026-12-22 已通过（中央包管理、截图与问题记录见学习记录）。
3. `[x]` `M0-02c` Prism 8.1.97 宿主、组合根、构造注入——2026-12-22 已通过。
4. `[x]` `M0-02d` 模块、Region 与 Prism 导航——2026-12-22 已通过。
5. `[x]` `M0-02e` MediatR 请求/处理器与 Polly pipeline 在同一组合根可用——2026-12-22 已通过。
6. `[x]` `M0-02f` 整合 ADR、清理临时工程、更新计划——2026-12-22 已完成。

### M0-03 微步骤

1. `[x]` `M0-03a` 仓库级构建与包基线——2026-12-22 已通过：根 `.editorconfig`、`Directory.Build.props`、`Directory.Packages.props` 落盘，中央管理 WPF-UI 4.3.0、Prism.DryIoc 8.1.97、MediatR 12.4.1、Polly.Core 8.9.1；详情见 [BUILD.md](conventions/BUILD.md) 与学习记录。
2. `[x]` `M0-03b` `ForgeLine.UI` 独立项目骨架——2026-12-22 已通过：仅引用 WPF-UI、无项目引用；真实还原/构建验证中央包管理与锁文件；构建产物集中到根 `artifacts/`；详见 [学习记录](LEARNING_LOG.md)。
3. `[x]` `M0-03c` `ForgeLine.Desktop` 正式宿主与可构建启动——2026-12-22 已通过：仅项目引用 `ForgeLine.UI`；顶层包为 Prism.DryIoc、MediatR、Polly.Core；PrismApplication 最小组合根 + 构造注入；Debug/Release 0 警告 0 错误；窗口实际启动并正常退出。

### M0-04 微步骤

1. `[x]` `M0-04a` 深/浅语义色板与资源键检查——2026-12-22 已通过：`ForgeLine.UI/Themes/Palette.Dark.xaml`/`Palette.Light.xaml` 各 30 个语义 brush，颜色按截图深海军蓝方向设计并校准对比度；新增 `ForgeLine.UI.Tests` 15 项测试（Debug/Release 全通过）；中央测试包版本落盘；规则见 [UI_THEME.md](conventions/UI_THEME.md)。
2. `[x]` `M0-04b` WPF-UI 基础字典与主题切换服务——2026-12-22 已通过：新增 `ThemeService`（WPF-UI 基础主题 + 自有色板成对更新），Desktop 默认加载深色三字典，最小窗口按钮绑定 `ToggleThemeCommand`；CUA 实测默认 Dark → 点击切 Light → 再点回 Dark，WPF-UI 控件与自有 token 同步变化，无残留进程。

### M0-05 微步骤

1. `[x]` `M0-05a` Shell 静态骨架与窗口 chrome——2026-12-22 已通过：`FluentWindow` 设置 `ExtendsContentIntoTitleBar="True"` 并加入 `ui:TitleBar`；标题栏拖拽区与最小化/最大化/关闭按钮已实测（标题栏命中 `HTCAPTION`、按钮命中 `HTMAXBUTTON`/`HTCLOSE`，CUA 调按钮最大化/还原/最小化/关闭成功）；左侧静态 `NavigationView` 两项菜单、顶部页头、空白 `ContentRegion` 宿主、独立占位覆盖层与底部主题入口均落地。CUA 实测运行中 Dark↔Light 切换，无残留进程。详见 [SHELL.md](conventions/SHELL.md) 与 [学习记录](LEARNING_LOG.md)。
2. `[x]` `M0-05b` 两个占位页与 Prism 导航——2026-12-22 已通过：新增 `OverviewView`/`DeviceCenterView` 并注册为导航视图，`MainWindowViewModel` 通过 `IRegionManager.RequestNavigate(ContentRegion, route, callback)` 发起唯一导航；菜单项是 WPF-UI `NavigationViewItem` 的 Command 绑定、无 `TargetPageType`，所以不会触发 WPF-UI 自带导航；`IsActive` 只在 Prism 回调 `Result == true` 后更新，首次成功后隐藏 `ContentPlaceholder`。CUA 实测启动自动进入 Overview，切 Device center / 切回 Overview、页头与选中态同步，重复激活当前项不新增视图；主题 Dark→Light 后导航状态保持；关闭无残留。

M0-05 当前验收闭合，无需额外 M0-05c。

### M0-06 微步骤

1. `[x]` `M0-06a` 配置、偏好与日志边界 ADR——2026-12-22 已通过（文档决策，不是实现验收）：[ADR-0006](adr/0006-settings-preferences-and-logging.md) Accepted，确定 `ForgeLine.Infrastructure` 归属与依赖、只读基础配置 `config/forgeline.json` 与用户偏好 `%LOCALAPPDATA%\ForgeLine\preferences.json` 的分离、v1 schema/严格校验/结果对象、同目录临时文件 + `File.Replace` 原子保存与损坏文件备份策略、全局异常边界、首屏顺序。日志选型待 M0-06c 实测：Serilog 4.4.2 + Serilog.Sinks.File 8.0.0 已查 NuGet 元数据（Apache-2.0、net10.0 目标、后者依赖前者），本步未新增包/代码、未还原。
2. `[x]` `M0-06b` 基础设施与基础配置 v1——2026-12-22 已通过：创建 `platform/infra/ForgeLine.Infrastructure`（net10.0、无项目/包引用、无 WPF/Prism）与 `ForgeLine.Infrastructure.Tests`（显式引用 Infrastructure + 现有测试包，无 WPF）。新增 `BaseConfigurationLoader.Load(filePath)` 只读加载、v1 schema（`schemaVersion` + 可选 `logging.minimumLevel`）、默认值、严格校验（未知/重复字段、大小写、版本/类型/根类型、BOM、尾随逗号/损坏 JSON）、`ConfigurationError`（FilePath/Code/Message/JsonPath/LineNumber/BytePositionInLine）与 `Loaded`/`Missing`/`Invalid`/`Unreadable` 状态；无效整份回退默认，不创建/修改文件，无写 API。33 项新测试 Debug/Release 全通过（总 48 项）；构建 0 警告 0 错误；`CI=true --locked-mode` 通过。尚未接 Desktop、未写偏好、未加日志包。详见 [CONFIG.md](conventions/CONFIG.md) 与 [学习记录](LEARNING_LOG.md)。
3. `[x]` `M0-06c` 日志与全局异常边界——2026-12-22 已通过：中央包管理与锁文件正式加入 `Serilog 4.4.2` + `Serilog.Sinks.File 8.0.0`（Apache-2.0，实际还原/构建）。`AppLoggingFactory` 写 `%LOCALAPPDATA%\ForgeLine\Logs\forgeline-YYYYMMDD.log`（JSON 行、UTF-8 无 BOM、`Properties.UtcTimestamp`、每日+10 MiB 滚动、保留 14、1 秒 flush、级别来自基础配置）；目录/创建失败降级 Trace，不抛。`GlobalExceptionBoundary` 处理 AppDomain（Fatal，含 IsTerminating，终止时 flush）与未观察任务异常（Error 后 SetObserved）。Host `App` 构造期读基础配置、创建日志、安装异常边界和 Dispatcher 未处理异常处理并在退出时释放；`config/forgeline.json` 模板已复制到输出目录。新增日志/异常/路径测试后 Infrastructure 51 项 + UI 15 项 = 66 项 Debug/Release 全通过；构建 0 警告 0 错误；`CI=true --locked-mode` 通过；真实启动产出 JSON 日志并可正常退出，临时坏输出配置仍打开 Shell 且记录字段级 `ConfigurationValidationError`；Dispatcher 崩溃弹窗/退出路径已接线但未真实注入测试。不接 Desktop 主题/窗口偏好。详见 [LOGGING.md](conventions/LOGGING.md) / [ERROR_HANDLING.md](conventions/ERROR_HANDLING.md) 与 [学习记录](LEARNING_LOG.md)。
4. `[x]` `M0-06d` 用户偏好 v1、原子保存与首屏应用——2026-12-22 已通过：新增 `UserPreferencesStore`（偏好 v1 JSON、加载状态 Loaded/Missing/Invalid/UnsupportedVersion/Unreadable、字段级错误、同目录临时文件 + WriteThrough/Flush + `File.Replace` 原子替换、损坏 v1 首次保存前备份 `preferences.invalid-*`、未知版本/不可读不覆盖、保存失败保留旧目标并清临时文件）与 `WindowPlacementResolver`（主工作区居中/越界回退/裁剪/最小可见区域/最大化）。Host App 构造期加载偏好、记录 `Preferences*` 日志；`CreateShell` 解析主窗口前应用主题；`MainWindow` 构造期应用普通 bounds/最大化，关闭时保存 `RestoreBounds` 与状态；主题切换保存；`UserPreferencesCoordinator` 串行保存并记录 `PreferencesSaved`/`PreferencesSaveFailed`。新增 21 项偏好/窗口测试，Infrastructure 72 项 + UI 15 项 = **87 项** Debug/Release 全通过；构建 0 警告 0 错误；`CI=true --locked-mode` 通过。真实 CUA 三次启动 + 损坏文件恢复：Light+Maximized 重启保持；还原后 Dark+Normal+1280×800 重启保持；坏 `theme`/`width` 回退默认并备份恢复（测试后恢复原偏好并清理 invalid 备份）。尚未做保存失败 UI 提示、跟随系统、多显示器混合 DPI。详见 [PREFERENCES.md](conventions/PREFERENCES.md) 与 [学习记录](LEARNING_LOG.md)。

5. `[x]` `M0-06e` 中文只读日志查看——2026-12-22 已通过：新增 `scripts/show-logs.ps1`（PowerShell 7.5+、`ConvertFrom-Json -DateKind String` 保留 UTC 偏移），只读 `%LOCALAPPDATA%\ForgeLine\Logs\forgeline-*.log`，默认最后 30 条中文单行摘要；支持 `-Level` 最低级别、`-Event` 逗号/数组事件过滤、`-Tail`、`-Details`（异常、原始字段、原始 JSON）、`-Follow`（共享只读增量跟踪，新/滚动文件）和 `-NoColor`；中文事件词典覆盖当前配置/偏好/日志/主题/启动/异常生产事件，未知事件与字段保留英文回退，损坏 JSON 行跳过并警告；级别同时用颜色+中文标签。不改 JSONL 存储格式、不改 C#/NuGet/应用行为。真实日志验证默认/`-Level Warning`/`-Event StartupSummary`/`-Details`，合成日志验证异常堆栈/错误码/主题翻译/未知事件/坏行/逗号事件过滤，`-Follow -Tail 0` 实测只显示新追加行；UTF-8 重定向正确，无残留进程。详见 [LOGGING.md](conventions/LOGGING.md) 与 [学习记录](LEARNING_LOG.md)。UI 日志查看器仍未包含。

### M0-07 微步骤

1. `[x]` `M0-07a` 启动计时标记与单条汇总——2026-12-22 已通过：新增 Infrastructure `StartupTimer`/`StartupStage`/`StartupSummary`（单调 `Stopwatch` 时间戳、首次标记优先、缺失为 null、内部假时钟可测），T0 定义为 App 构造期可观测起点（不含 OS 进程创建/host/JIT，已在 [STARTUP.md](conventions/STARTUP.md) 明确）；Host 标记 AppStarted/ConfigurationCompleted/LoggingStarted/PreferencesCompleted/AppInitialized/ContainerRegistered/ThemeApplied/ShellConstructed/FirstFrameVisible(T1)/InterfaceReady(T2)/BackgroundCompleted；T1=首次 ContentRendered，T2=T1+初始 Overview 导航成功后的 ApplicationIdle 回调；M0 无后台服务，BackgroundCompleted 与 T2 同步且 `BackgroundWorkCount=0`；T2 时只写一条 Information 的 `StartupSummary`，不逐点日志。新增 3 项计时单测 → Infrastructure 75 + UI 15 = **90 项** Debug/Release 全通过；构建 0 警告；Release 实际 CUA 启动一次观测到完整汇总（T0ToT1≈1096.9 ms，T0ToT2≈1136.2 ms，仅冒烟非预算）；不是冷/热基线，不含 OS 进程创建。
2. `[x]` `M0-07b` 当前开发机 Release 热启动采样与暂定预算——2026-12-22 已通过：新增 `scripts/measure-startup.ps1`（PowerShell 7.5+，`-Runs` ≥10；默认 Release 构建；每次新进程启动并等待新的 `StartupSummary`，优雅关闭并验证退出码 0；开始前快照/结束后恢复用户偏好；`ConvertFrom-Json -DateKind String` 保留原始 UTC 偏移并校验外部时间非负、T2≥T1）。1 次预热不计，**12 个有效热启动样本**（当前开发机 Windows 11 10.0.26200、i7-10700F 8C16T、15.86 GB、默认 Information、无 PLC/后台、Dark/Normal/1280×800；Release exe SHA-256 `16CE5604…C4AF`）：主预算指标**外部启动前→T2 p50 1113.83 ms / p95 1169.67 ms**（min 1069.43，max 1171.44）；外部启动前→T0 p50 197.14/p95 242.29；T0→T1 p50 862.24/p95 910.09；T0→T2 p50 905.42/p95 961.15。按 `position=(n-1)*p` 线性插值。新增 [ADR-0007](adr/0007-startup-budget.md)：暂定热启动外部→T2 p95≤1500 ms（本机样本满足），不收紧门槛；保留 SCAFFOLD 冷启动 3000 ms 为**待验证**目标；目标参考工控机与冷启动明确未测；原始证据 [M0-07b-warm-startup.json](evidence/M0-07b-warm-startup.json)。90 项自动测试维持通过（本步没有新增业务代码/单测）；脚本实测退出码 0，无残留进程；未重启系统。默认日志级别高于 Information 时无 `StartupSummary` 样本，不用于采样。
3. `[ ]` `M0-07c` **按用户决定暂缓（2026-12-22）**：在参考工控机上按同一 Release/默认配置/无 PLC 口径测 ≥10 次热启动并补测系统重启后的冷启动；复核 [ADR-0007](adr/0007-startup-budget.md) 的暂定门槛/目标机冷启动 3000 ms；确认后 M0-07 才能关闭，M0-08 CI/收口随后。当前不做未经授权的系统重启，也不把开发机数据冒充目标机/冷启动；恢复条件为目标机与重启窗口可用并由用户重新安排。

## 6. 优化规则与停车区

- **先测再优化**。启动、吞吐、内存、界面卡顿都要有基线；优化前后用同一条件对比。
- 只优化实测瓶颈；例如首屏前的插件扫描、图表初始化、同步 I/O 才值得首先删除，不能因为“异步听起来快”就把所有初始化丢进 `Task.Run`。
- 不并行化对同一 PLC 连接的调用；并发是为了隔离不同设备或非关键后台，不是为了绕过协议库的串行约束。
- 每个里程碑只允许少量必要范围调整；新增功能先进停车区，不挤掉当前退出条件。
- 发现可复用的临时技巧先写进规范并用第二个真实例子验证，再抽成模板；不要提前造抽象。
- **每里程碑做一次架构复盘**，只问四件事：有没有越过依赖红线？有没有重复造第二套导航/总线/容器/主题？这个抽象已有几处真实使用，是否该合并或删除？当前最难改的地方是什么、需要 ADR 还是先测？结论写回复盘摘要和下一里程碑调整，不为了“架构优雅”增加没人用的层。
- 跨模块改动先改决策再写代码；旧 ADR 用 Superseded 关联新 ADR，不静默改写历史。每步保持构建/测试绿灯，允许重构，但重构与本步验收一起说明，不夹带无关重写。
- 学习不是开发的旁支：每个微步骤解释一个关键概念；若用户对某步不理解，就补一个最小实验或拆得更小，不在没理解时继续堆代码。

**停车区（有需求再评估）**

| 想法 | 触发/评估条件 |
|---|---|
| 运行期 DLL 插件/热更新 | 客户或部署方式要求模块独立交付、独立升级，编译期模块无法满足。 |
| SQLite/历史库/ORM | 需要保存报警、配方、审计或历史趋势；先定查询/保留/备份需求。 |
| 图表库、历史回放、OEE | 已有可靠采集和历史数据，并明确页面刷新与资源预算。 |
| 登录/RBAC/审计 | 真实权限或合规要求；不在首屏前初始化。 |
| 配方、报表、扫码枪、其它 PLC 品牌、MES/gRPC | v0.1 完成或有明确客户项目驱动；从真实需求提炼接口。 |
| 安装器、自动更新、多语言 | v0.1 主链路与发布基线稳定后。 |

## 7. 计划调整记录

| 日期 | 调整 | 原因 |
|---|---|---|
| 2026-12-22 | 建立 P0 仓储/规范基线与 M0～M3 任务看板；当前只到空解决方案。 | 用户要求先整理计划、按步骤执行，并持续优化。 |
| 2026-12-22 | Prism 基线锁定 8.1.97 MIT 路线，M0-02 先验证；Prism 9 不自动升级。 | 个人外包与脚手架复用的许可风险。 |
| 2026-12-22 | 项目根定为 `ForgeLine/`，参考目录留在仓库外。 | 用户确定名称与仓库地址。 |
| 2026-12-22 | 把 M0-02 拆成 6 个微步骤；新增跨电脑环境文档、自检脚本与 `forgeline-step` 技能；以后临近里程碑再拆细。 | 用户要边做边理解，并可在公司/家里两台电脑接续；避免一次做太大和文档/技能重复。 |
| 2026-12-22 | M0-02 关闭；M0-03 拆为 03a 构建/包基线、03b 正式 UI 项目、03c 正式 Desktop 宿主。 | 临时技术验证全部通过并清理；正式骨架从干净文件开始，避免把烟测代码带进产品。 |
| 2026-12-22 | 正式项目构建产物改由仓库根 `Directory.Build.props` 的 SDK artifacts 输出统一管理：`artifacts/bin/<项目>/<配置>/`。 | 避免每个子项目各自生成 bin/obj，也避免所有项目共用扁平 bin/Release 造成覆盖/旧文件混淆；集中但按项目隔离。 |

## 8. 完成记录（只写已验证事实）

| 日期 | 任务 | 证据 | 结论 |
|---|---|---|---|
| 2026-12-22 | P0-01 文档迁移 | 仓库内 `AGENTS.md`、`docs/`；参考在 `..\..\_review` 外。 | 通过 |
| 2026-12-22 | M0-01 空解决方案 | `ForgeLine.slnx` 无项目；`dotnet sln list` 返回无项目；`dotnet build` 为 0 错误、1 个预期的“找不到可还原的项目”警告。 | 通过 |
| 2026-12-22 | P0-03 跨电脑接续 | `check-environment.ps1` 在 pwsh 7 与 Windows PowerShell 5.1 均返回 READY（仅因改动未提交出现 1 条预期 WARN）；技能在 `.agents/skills/forgeline-step/`；环境/工作流文档与端口无关。 | 通过 |
| 2026-12-22 | M0-02a 最小 WPF 工程 | 仓库外 `%TEMP%\forgeline-m0-02a-wpf`，`net10.0-windows`/`UseWPF`，无第三方包；Debug 构建 0 警告 0 错误；实际窗口标题正确、Responding=True，正常关闭退出码 0。起窗观察 757 ms 含 100 ms 轮询，仅作烟测，不作启动预算基线。 | 通过 |
| 2026-12-22 | M0-02b WPF-UI 4.3.0 主题 | 临时工程用 `Directory.Packages.props` 中央管理 WPF-UI 4.3.0（项目 `PackageReference` 无 Version）；Debug 0 警告 0 错误；同一窗口 Dark→Light，实际背景 `#FF202020`→`#FFFAFAFA`；首轮截图发现次级文字未随主题更新，改显式 DynamicResource 后两主题文字均完整可读；命名空间以 `.Wpf` 结尾导致 `Wpf.Ui` 解析冲突，已改根命名空间 `ForgeLine.Spike.UiSmoke`。 | 通过（范围仅外观烟测）；详见学习记录 |
| 2026-12-22 | M0-02c Prism 8.1.97 宿主与依赖注入 | 中央管理新增 `Prism.DryIoc 8.1.97`；实际顶层 Prism.DryIoc 8.1.97 + WPF-UI 4.3.0，传递 Prism.Wpf/Core 8.1.97、DryIoc.dll 4.7.7、Microsoft.Xaml.Behaviors.Wpf 1.1.31；Debug 0 警告 0 错误；PrismApplication/组合根构造 MainWindow 与 VM，同一容器解析的 VM 和 IGreetingService 与界面所用实例引用一致；普通启动可响应并正常退出，主题回归仍通过。 | 通过（模块 / Region / MediatR / Polly 尚未验证）；详见学习记录 |
| 2026-12-22 | M0-02d Prism 模块、Region 与导航 | `SmokeModule : IModule` 注册两个导航视图，并在 `OnInitialized` 发起首次导航；`ContentControl` 用 `prism:RegionManager.RegionName="ContentRegion"` 承载。冒烟：Region 存在，初始 FirstPanel → SecondPanel → FirstPanel，三次 `NavigationResult.Result=True`、`Error=none`，Region.Views 从 1 增到 2；同一个 MainWindow，VM/服务容器引用一致；Dark/Light 截图可读。未使用 WPF-UI 导航服务。 | 通过（仅模块/Region/导航，MediatR/Polly 未验证）；详见学习记录 |
| 2026-12-22 | M0-02e MediatR 12.4.1 与 Polly 8.9.1 | 顶层新增 MediatR 12.4.1、Polly.Core 8.9.1（项目引用无 Version）；把 DryIoc 容器注册为 `IServiceProvider`，同一容器中注册 `IMediator`、`ISender`、`IPublisher` 和 `CompositionProbeHandler`；MediatR 请求 20+22 返回 42/处理器名正确。Polly 显式 retry pipeline 对合成瞬态异常重试两次、总尝试 3 次后成功；Probe 与容器单例引用一致。构建 0 警告 0 错误；模块/导航、主题回归与普通启动均通过。 | 通过（仅合成烟测，无真实业务/PLC 策略）；详见学习记录 |
| 2026-12-22 | M0-02f 收口与清理 | 新增 ADR-0005（已验证版本、组合规则、未验证边界）；ADR-0003 验证门关闭；删除全部 10 个仓库外临时目录（spike、包/截图、检查控制台），复查无残留、无 spike 进程；正式解决方案仍无项目。 | 通过；M0-02 完成 |
| 2026-12-22 | M0-03a 构建与中央包基线 | 新增 `.editorconfig`、`Directory.Build.props`、`Directory.Packages.props` 与 `docs/conventions/BUILD.md`。XML 有效；`dotnet msbuild` 实际求值 LangVersion=latest、Nullable=enable、ImplicitUsings=enable、TreatWarningsAsErrors=true、Deterministic=true、RestorePackagesWithLockFile=true；`CI=true` 时 RestoreLockedMode/ContinuousIntegrationBuild=true；中央 PackageVersion 为 WPF-UI 4.3.0、Prism.DryIoc 8.1.97、MediatR 12.4.1、Polly.Core 8.9.1；空解决方案 build 0 错误、1 个“找不到可还原项目”的预期警告；无项目被创建。 | 通过；下一步 M0-03b |
| 2026-12-22 | M0-03b ForgeLine.UI 独立类库与统一输出 | 新增 `platform/ui/ForgeLine.UI`（net10.0-windows、UseWPF、仅 WPF-UI 包引用、无项目引用；含 `ThemeInfo` 标记），添加到 `ForgeLine.slnx` 的 `/platform/ui/` 文件夹。根 `Directory.Build.props` 增加 `UseArtifactsOutput=true`、`ArtifactsPath=$(MSBuildThisFileDirectory)artifacts`。首次还原生成 `packages.lock.json`（WPF-UI 4.3.0 + WPF-UI.Abstractions 4.3.0）；`CI=true dotnet restore --locked-mode` 成功；Debug/Release 构建均 0 警告 0 错误；产物位于 `artifacts/bin/ForgeLine.UI/{debug,release}`，项目目录无 bin/obj，artifacts 被 Git 忽略。 | 通过；下一步 M0-03c |
| 2026-12-22 | M0-03c ForgeLine.Desktop 正式宿主骨架 | 新增 `platform/hosts/ForgeLine.Desktop` WinExe（net10.0-windows、UseWPF），仅项目引用 `ForgeLine.UI`，顶层包 MediatR 12.4.1、Polly.Core 8.9.1、Prism.DryIoc 8.1.97，无 WPF-UI 直接引用（经 UI 项目传递）。`App : PrismApplication` 重写 `CreateShell`/`RegisterTypes`，`MainWindow(MainWindowViewModel)` 构造注入并设置 DataContext；尚无 MediatR handler/Polly pipeline 注册、主题或业务。`packages.lock.json` 生成并通过 `CI=true --locked-mode`；Debug/Release 构建 0 警告 0 错误；从 `artifacts/bin/ForgeLine.Desktop/debug/ForgeLine.Desktop.exe` 启动后窗口标题 ForgeLine、Responding=True、WaitForInputIdle=True，关闭退出码 0、无残留进程；项目目录无 bin/obj。 | 通过，M0-03 完成；下一步 M0-04a |
| 2026-12-22 | M0-04a 语义色板、资源键检查与首个测试项目 | `Palette.Dark.xaml`/`Palette.Light.xaml` 各 30 键，BAML 编译产物在 `artifacts/obj/ForgeLine.UI/debug/Themes/`；新增 `platform/tests/ForgeLine.UI.Tests`（xUnit 2.9.3、runner 3.1.4、Test SDK 17.14.1，均入中央包管理与锁文件），15 项测试覆盖预期键、键成对一致、颜色格式、正文/强调/状态/数据系列/焦点环对比度；Debug 与 Release 测试均 15/15 通过；`CI=true dotnet restore --locked-mode` 通过；尚未接入 Desktop 主题或 WPF-UI 基础字典。 | 通过；下一步 M0-04b |
| 2026-12-22 | M0-04b 主题组合、ThemeService 与运行时切换 | `ForgeLine.UI` 新增 `ThemeService`（`ThemeMode`、`ThemeService(ResourceDictionary)`、`CurrentTheme`、`Apply`、UI 线程检查）；Desktop `App.xaml` 合并 WPF-UI Dark 主题字典/控件字典与 Palette.Dark，`RegisterTypes` 用应用 Resources 创建并注册 ThemeService；`MainWindowViewModel` 继承 BindableBase，`ToggleThemeCommand` 调用 ThemeService 并更新文字；窗口为 `FluentWindow`，自绘区域用 token 的 DynamicResource，控件用 WPF-UI。真实 CUA 操作：默认显示 Dark，点击 Switch to light theme 后文字/画布/Card/按钮/输入框全部变浅，再点回 Dark；无残留进程。构建 0 警告 0 错误，15 项测试与锁定还原通过。 | 通过；M0-04 完成；下一步 M0-05a |
| 2026-12-22 | M0-05a Shell 静态布局、可拖动标题栏与窗口控制 | Desktop 主窗口改为真正的 Shell 静态布局：WPF-UI `FluentWindow` + `ExtendsContentIntoTitleBar=True` + `ui:TitleBar`（ShowMinimize/Maximize/Close），左侧 `NavigationView` 固定 Overview/Device center 两项（static、禁输入），页头、空 `ContentControl` Region `ContentRegion`（Prism adapter 要求 Content 为空）、独立占位覆盖层、底部主题入口。CUA 验证 TitleBar 三按钮：最大化到 1920×1040、还原 1280×800、最小化、关闭；主题 Dark↔Light 正常。`WM_NCHITTEST` 探查标题栏返回 2/HTCAPTION，按钮区域返回 9/20；CUA 无系统输入，后台定向 drag 不移动窗口，真实鼠标拖动仍需手测。首次启动因 Region Content 非空崩溃，已通过分离占位层修复。Debug/Release 构建 0 警告 0 错误，15 项测试通过。 | 通过；下一步 M0-05b |
| 2026-12-22 | M0-05b 两个占位页、单一 Prism 导航与选中态回写 | 新增 `Navigation/NavigationRoutes.cs`、`Views/OverviewView.xaml`、`Views/DeviceCenterView.xaml`；`RegisterTypes` 显式 `RegisterForNavigation` 两个视图。菜单项从静态 `IsActive=True` 改为 `Command="{Binding NavigateCommand}"` + 路由常量，`TargetPageType` 保持 null，WPF-UI 因此不调用自己的导航；VM 注入 `IRegionManager`，通过 `RequestNavigate(ContentRegion, route, callback)`，按 `NavigationResult.Result == true` 更新当前路由、页头文案、`IsOverviewActive`/`IsDeviceCenterActive` 与 `IsContentPlaceholderVisible`。启动后在 Window Loaded 的 ContextIdle 发起 Overview 初始导航；`ContentPlaceholder` 改由布尔可见性绑定，首次成功后隐藏。CUA 实测初始 Overview→Device center→Overview，视图/页头/高亮一致，重复激活当前项不叠加，主题切换保持路由，关闭无残留进程。Debug/Release 0 警告 0 错误，15 项测试与锁定还原通过。 | 通过；M0-05 完成；下一步 M0-06a |
| 2026-12-22 | M0-06a 配置、偏好与日志边界 ADR | 新增 [ADR-0006](adr/0006-settings-preferences-and-logging.md) 并更新 ADR 索引。决定创建 `platform/infra/ForgeLine.Infrastructure`（net10.0、无 WPF/Prism）；只读基础配置位于 `<AppContext.BaseDirectory>/config/forgeline.json`（v1 仅 `schemaVersion` + `logging.minimumLevel`），用户偏好在 `%LOCALAPPDATA%\ForgeLine\preferences.json`（v1：theme `Dark/Light` + normal window bounds/state）；两处 JSON 用内置 System.Text.Json，严格校验、字段级错误、无效回退默认、未知版本不覆盖；偏好同目录临时文件 + `File.Replace` 原子保存，损坏 v1 备份后再写；日志选 Serilog 4.4.2 + Serilog.Sinks.File 8.0.0（NuGet 元数据已查为 Apache-2.0、net10.0 目标、后者依赖前者；尚未加入/还原/构建），文件日志 JSON Lines、每日/10 MiB 滚动、保留 14 文件；定义 Dispatcher/AppDomain/UnobservedTask 全局异常边界与首屏顺序。本步仅文档，无代码/包改动；链接与 diff 检查通过。 | 通过（决策验收，不是实现验收）；下一步 M0-06b |
| 2026-12-22 | M0-06b Infrastructure 与只读基础配置 v1 | 新增 `platform/infra/ForgeLine.Infrastructure`（net10.0、无项目/包引用、无 WPF/Prism）与 `platform/tests/ForgeLine.Infrastructure.Tests`，加入 `ForgeLine.slnx` 并生成锁文件（Infrastructure 无 NuGet 包）。`BaseConfigurationLoader.Load(filePath)` 只读解析基础配置 v1（schemaVersion=1 + logging.minimumLevel 默认 Information，允许 Verbose…Fatal 六级别）；`BaseConfigurationLoadResult` 返回 Loaded/Missing/Invalid/Unreadable + 默认值 + 字段级 `ConfigurationError`（FilePath/Code/Message/JsonPath/LineNumber/BytePositionInLine）；无效整份回退默认值，不创建/修改文件。严格拒绝未知/重复字段、大小写错误、错误类型/版本/根类型、UTF-8 BOM、注释/尾随逗号/损坏 JSON；IO 失败返回 Unreadable 不抛。新增 33 项测试全部通过（Debug/Release，与原 UI 15 项合计 48）；Debug/Release 构建 0 警告 0 错误；`CI=true --locked-mode` 通过；无本地 bin/obj。未接 Desktop、未写偏好、未加日志包。 | 通过；下一步 M0-06c |
| 2026-12-22 | M0-06c Serilog 文件日志、配置级别与全局异常边界 | `Directory.Packages.props` 正式加入 Serilog 4.4.2、Serilog.Sinks.File 8.0.0（Apache-2.0），Infrastructure 加包引用、Desktop 引用 Infrastructure；锁文件与实际还原/构建通过。新增 `AppPaths`、`AppLoggingFactory/AppLogging`（JSON 行、UTF-8 无 BOM、UtcTimestamp、每日+10 MiB 滚动、保留 14、1 秒 flush，级别来自基础配置；目录失败降级 Trace）、`GlobalExceptionBoundary`（AppDomain Fatal/IsTerminating/终止 flush + UnobservedTask Error/SetObserved）。Host App 构造期读基础配置并初始化日志、安装异常边界与 Dispatcher 异常处理，OnExit 写退出事件并释放；`config/forgeline.json` 模板复制到输出。Debug/Release 测试 66/66 通过（Infrastructure 51 + UI 15），构建 0 警告 0 错误，锁定还原通过；真实启动 log 含 ApplicationStarting/FileLoggingInitialized/ConfigurationLoaded/ApplicationExiting 和 UtcTimestamp；临时改坏输出配置仍打开 Shell 且日志含 InvalidValue `$.logging.minimumLevel` 与 UnknownProperty `$.typo`，输出已恢复。WPF Dispatcher 异常处理路径已接线/编译但未做真实异常注入。未实现用户偏好/首屏偏好接线/原子保存。 | 通过；下一步 M0-06d |
| 2026-12-22 | M0-06d 用户偏好 v1、原子保存与首屏主题/窗口应用 | 新增 `UserPreferencesStore`（v1 theme/window schema、严格校验与字段级错误、Loaded/Missing/Invalid/UnsupportedVersion/Unreadable、同目录临时文件 + WriteThrough/Flush + `File.Replace`、损坏 v1 首次保存前备份 `preferences.invalid-<UTC>.json`、未知版本/不可读不覆盖、保存失败保留旧目标并清理 temp）与 `WindowPlacementResolver`（主工作区居中、最小可见 160×96、越界回退默认、裁剪、最大化状态）。Host App 构造期加载偏好并记录 `PreferencesLoaded`/`PreferencesMissingUsingDefaults`/`PreferencesLoadError`；`CreateShell` 解析窗口前应用保存主题；`MainWindow` 构造期应用普通 bounds/最大化，关闭时保存 `RestoreBounds`；主题切换由 `UserPreferencesCoordinator` 保存并记录 `PreferencesSaved`/`PreferencesSaveFailed`。新增 21 项偏好/窗口测试；Infrastructure 72 + UI 15 = 87 项 Debug/Release 全通过；构建 0 警告 0 错误；`CI=true --locked-mode` 通过。真实 CUA：三次启动验证 Light+Maximized 保持与还原后 Dark+Normal 保持（重启 bounds 1280×800）；损坏 theme/width 的 preferences 回退默认、日志含字段错误、切换主题触发备份并写新有效文件；测试后恢复原偏好并删除测试 invalid 备份。未做保存失败 UI 提示/跟随系统/多显示器混合 DPI。 | 通过；M0-06 完成；下一步 M0-07a |
| 2026-12-22 | M0-07a 启动计时标记与单条 StartupSummary | 新增 `ForgeLine.Infrastructure.Timing.StartupTimer`/`StartupStage`/`StartupSummary`：Stopwatch 单调时间戳、首次标记优先、可空缺失、测试用假时钟/频率。Host 在 App 字段构造（T0）、配置/日志/偏好/App 构造结束、RegisterTypes 结束、CreateShell 主题后、MainWindow 构造结束标记；MainWindow 首次 `ContentRendered` 记 T1，T1+初始 Overview 导航成功后 ApplicationIdle 记 T2 与 BackgroundCompleted（M0 无后台，BackgroundWorkCount=0）；只写一条 `StartupSummary {@StartupSummary} BackgroundWorkCount` Information 日志。STARTUP.md 定义口径：T0 为进程内 App 构造起点，不含 OS 进程创建/host/JIT；T1/T2 是观测代理，非预算。新增 3 项计时测试；Infrastructure 75 + UI 15 = **90 项** Debug/Release 全通过；构建 0 警告；`CI=true --locked-mode` 通过；Release 实际 CUA 启动一次得到完整 StartupSummary（T0ToT1≈1096.9ms，T0ToT2≈1136.2ms，单次冒烟不作预算，不含 OS 进程创建/未分类冷热）。不提前写预算 ADR；M0-07b 做 ≥10 次采样/统计。 | 通过；下一步 M0-07b |
| 2026-12-22 | M0-07b 当前开发机 Release 热启动采样与暂定预算 ADR | 新增 `scripts/measure-startup.ps1`：默认 Release 构建，≥10 次新进程热启动，读新 `StartupSummary`、优雅关闭并验证退出码 0，快照/恢复用户偏好；PowerShell 7.6.5 用 `ConvertFrom-Json -DateKind String` 保留 UTC 原值，修正首轮外部时间差 8h 负值问题；外部时间为 Process.Start 前 UTC→日志事件 UtcTimestamp（近似，含 OS/host/JIT），内部 T0→T1/T2 为单调。1 次预热排除，12 个有效热启动样本（Win11 10.0.26200/i7-10700F 8C16T/15.86GB/默认 Information/无 PLC/后台/Dark-Normal-1280×800）：外部→T2 p50 1113.83ms、p95 1169.67ms（min 1069.43/max 1171.44）；外部→T0 p50 197.14/p95 242.29；T0→T1 p50 862.24/p95 910.09；T0→T2 p50 905.42/p95 961.15；线性插值百分位。写 ADR-0007：暂定热启动 p95≤1500ms（本机样本满足），不收紧；冷启动 3000ms 仍待验证、目标参考工控机和冷启动未测、M0-07 未关闭；原始证据 docs/evidence/M0-07b-warm-startup.json。未新增单测，90 项维持通过；脚本实测成功、无残留进程；未重启系统。 | 当前开发机热启动基线通过；下一步 M0-07c（目标机/冷启动待补测），M0-07 未完全关闭 |
| 2026-12-22 | M0-06e 中文只读日志查看与首版事件词典 | 新增 `scripts/show-logs.ps1`（PowerShell 7.5+，只读 JSONL，不改日志/存储）：默认最后 30 条中文单行摘要；`-Level`（最低级别）、`-Event`（忽略大小写精确匹配，支持逗号分隔/数组）、`-Tail`、`-Details`（异常堆栈/结构化字段/原始 JSON）、`-Follow`（共享只读增量跟踪，处理新文件/截短）、`-NoColor`；级别颜色+文字标签，UTF-8 输出；错误码/主题/窗口状态和全部当前生产事件中文词典，未知事件英文回退，损坏行跳过并警告；发现并修正 `-Event A,B` 经 `pwsh -File` 传参时的逗号拆分和重定向 UTF-8 问题。真实日志验证默认/Warning/StartupSummary/Details；合成日志验证异常/错误码/未知事件/坏行/多事件；`-Follow -Tail 0` 只输出新追加行；无残留测试进程。未改 C#/NuGet/应用行为，90 项测试维持通过。UI 日志查看器、上传/脱敏/远程日志仍未包含（后续诊断/维护页复用同一事件词典）。M0-07c 按用户要求暂缓；M0-07 未关闭。详见 [LOGGING.md](conventions/LOGGING.md) 与 [学习记录](LEARNING_LOG.md)。 | 通过；M0-06 全部完成；下一自动微步骤待定（M0-07c 暂缓） |
