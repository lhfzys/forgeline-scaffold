# AGENTS.md — 工业软件脚手架协作约定

> 适用范围：本仓库全部文件。更新日期：2026-12-22。
>
> 当前状态：**M0-06e 已完成中文只读日志查看；M0-07a/07b 已完成当前开发机 Release 热启动基线（暂定预算见 [ADR-0007](docs/adr/0007-startup-budget.md)）；M0-07c 目标参考工控机与系统重启冷启动按用户要求暂缓，M0-07 未关闭，暂无自动排定的下一微步骤**。配置/偏好/日志边界见 [ADR-0006](docs/adr/0006-settings-preferences-and-logging.md)；已实现只读基础配置 v1（[CONFIG.md](docs/conventions/CONFIG.md)）、Serilog 文件日志/异常边界与中文只读查看脚本（[LOGGING.md](docs/conventions/LOGGING.md) / [ERROR_HANDLING.md](docs/conventions/ERROR_HANDLING.md)）、用户偏好 v1 原子保存与首屏主题/窗口应用（[PREFERENCES.md](docs/conventions/PREFERENCES.md)）、启动计时标记/采样器与热启动基线（[STARTUP.md](docs/conventions/STARTUP.md)）。Desktop 有可导航的两页主题 Shell；尚无业务或 PLC 连接，未实现跟随系统/保存失败 UI 提示/UI 日志查看器；目标机/冷启动预算未验证。构建/包规则见 [BUILD.md](docs/conventions/BUILD.md)，依赖边界见 [DEPENDENCIES.md](docs/conventions/DEPENDENCIES.md)，主题规则见 [UI_THEME.md](docs/conventions/UI_THEME.md)，Shell 约定见 [SHELL.md](docs/conventions/SHELL.md)。先读 [docs/DEVELOPMENT_PLAN.md](docs/DEVELOPMENT_PLAN.md) 与 [M0 微步骤手册](docs/iterations/M0.md) 确认当前任务。

## 1. 项目目标与边界

本项目是从头搭建的 .NET 10 + WPF + Prism + MediatR + Polly 工业软件脚手架，用于复用到上位机、MES 客户端和产线监控项目。目标一致于参考项目，但不是复制其全部功能：可快速复用、安全可靠、统一视觉。

- WPF-UI 是唯一的 WPF 控件主题库；默认深色，浅色同等完整，可运行时切换。
- 第一版只实现西门子 S7-1500 系列的 1512 适配器，但设备运行时按设备实例设计。
- v0.1 是小内核：壳、导航、主题、配置日志、设备连接、点表采集、测试与交付规范。
- 数据库、登录/RBAC、审计、配方、报表、图表、扫码枪、其它 PLC 品牌、gRPC 都后置。
- 先做编译期 Prism 模块，不做运行期 DLL 插件、热插拔或可回收 AssemblyLoadContext。

`../_review/AP-Scaffold/` 是仓库外的只读参考资料，不属于本项目，也不在 Git 仓库内。不得修改其中文件，不得复制其 `.git`、`bin`、`obj`、日志、现场数据或许可状态不明的代码到新项目。

## 2. 开始工作前

1. 阅读 [docs/DEVELOPMENT_PLAN.md](docs/DEVELOPMENT_PLAN.md) 的当前焦点与退出条件、[docs/iterations/M0.md](docs/iterations/M0.md) 中当前微步骤，以及 [docs/SCAFFOLD_PLAN.md](docs/SCAFFOLD_PLAN.md) 中与任务相关的部分。推进单步流程时按仓库内 [forgeline-step 技能](.agents/skills/forgeline-step/SKILL.md) 执行；若当前工具/工作目录未自动加载该技能，直接读这个文件。它只规定流程，不替代本文件和 ADR。
2. 查看 `docs/adr/` 与 `docs/conventions/` 中已经落盘的决策和规范；尚未创建的文件视为“还没决定”，不要凭假设写死。
3. 若代码、现有文档与本文冲突，先停下核实，修正文档或实现后再继续；不要把冲突静默留给下一个人。
4. 先检查 Git 工作区与远程同步状态，保持别人的未提交改动不受影响。换电脑时按 [docs/ENVIRONMENT.md](docs/ENVIRONMENT.md) 检查环境，不复制另一台电脑的生成物、私钥、用户配置或本地数据。

## 3. 目标目录与依赖红线

项目名已定为 ForgeLine。以下目录是目标边界；尚未全部创建，不要求一次性建空项目，每个项目在对应任务有明确职责时再创建。

```text
platform/
  hosts/ForgeLine.Desktop/              WPF 宿主：组合根、启动、Shell、品牌
  core/ForgeLine.Core/                  设备监督、采集、策略编排；无 WPF
  contracts/ForgeLine.Contracts.Core/   通用结果、错误、质量、时间戳
  contracts/ForgeLine.Contracts.Devices/ 设备、通道、点表、快照契约
  infra/ForgeLine.Infrastructure/       配置、日志、原子文件写入、时钟
  ui/ForgeLine.UI/                      通用 WPF UI 库
  drivers/ForgeLine.Plc.Siemens/        S7-1500/1512 适配器
  modules/ForgeLine.Modules.Overview/   仪表盘模块
  modules/ForgeLine.Modules.DeviceCenter/ 设备配置与诊断模块
  tests/                                与边界对应的测试项目
docs/                                   计划、ADR、规范、指南
templates/                              模块模板；M2 验证后再固化
```

必须遵守的依赖方向：

- **UI 可独立复用**：`ForgeLine.UI` 只依赖 WPF、WPF-UI 与必要的通用 .NET 库。不得引用 Prism、MediatR、Polly、Contracts、Core、驱动、模块或宿主；不得出现领域模型。
- `Contracts.*` 不依赖 WPF、Prism、MediatR、协议库或任何实现项目。
- `Core` 不依赖 WPF、WPF-UI、驱动实现、协议库或 `Infrastructure`。
- 驱动只实现契约并使用 Core 中公开的连接原语；不引用 UI、模块、宿主或其它驱动。
- 模块（Prism `IModule`）只引用 Contracts、UI 和 Prism；不能引用驱动或 `Infrastructure` 实现，不能引用其它模块。
- `Desktop` 只做组合与 Shell；业务规则、设备逻辑、协议细节和视觉样式分别进入正确项目。
- `ForgeLine.Infrastructure` 是 `net10.0` 非 WPF 项目（M0-06b 创建，M0-06c 加入 Serilog 4.4.2 / Serilog.Sinks.File 8.0.0）：目前包含基础配置 v1、日志初始化与全局异常边界；无项目引用，不引用 UI/WPF/Prism，UI 也不引用它。Desktop 已引用 Infrastructure；Serilog 与文件路径不得泄漏到 UI 库。
- **构建产物统一到仓库根 `artifacts/`**：根 `Directory.Build.props` 已启用 `UseArtifactsOutput` 并把 `ArtifactsPath` 指向仓库根；不要在项目级覆盖 `OutputPath`/`BaseOutputPath`/`IntermediateOutputPath`/`ArtifactsPath`，不要改回各子项目内的 `bin`/`obj`。程序集按 `<项目名>/<配置>` 分目录（如 `artifacts/bin/ForgeLine.UI/debug`）；`artifacts/` 不入库，发布路径另行 ADR/脚本确定。不要使用所有项目共用的扁平 `bin/Release`。
- `MediatR` 负责应用层命令/查询/通知；Prism EventAggregator 只负责 UI/导航消息，不重复承载同一件事。
- `Polly` 按操作建管道：读可有总时限的重试/退避；写默认一次；连接恢复由设备监督器负责；不层层嵌套超时与重试。

## 4. 启动与可靠性不变量

- 首屏关键路径：最小日志 → 读取用户主题/窗口偏好 → 建组合根和 Shell → 应用主题 → 显示可操作界面。之后才启动 PLC 连接、采集或任何后台服务。
- 启动计时按 [STARTUP.md](docs/conventions/STARTUP.md)：`StartupTimer` 在 App 字段构造时取 T0（单调时钟，不含 OS 进程创建/host/JIT）；T1=首次 `ContentRendered`，T2=T1 与初始 Overview 导航成功后 ApplicationIdle 回调；当前无后台服务，`BackgroundWorkCount=0`。只在 T2 写一条 `StartupSummary`（Information），不逐点日志。ADR-0007 仅暂定接受当前开发机 Release 热启动外部启动前→T2 p95≤1500 ms（12 样本 p95 1169.67 ms）；不收紧门槛，冷启动 3000 ms 与目标参考工控机未验证（M0-07c），不把单次冒烟/开发机热启动数当目标机验收。
- 首屏前不得做数据库备份/迁移、种子数据、报表调度、PLC 连接、历史归档或图表库初始化；启动画面不得用来遮住慢初始化。
- 不扫描插件目录 DLL，不全局反射扫描全部程序集找处理器，不在启动时构造不可见页面或图表运行时。
- 设备通信按设备实例串行，不并发访问同一个 S7 会话；超时必须使旧通道失效，不能让遗留调用与下一次调用重叠。
- 断线后所有受影响值标记为坏质量/陈旧；重连取得新数据后才能恢复 Good。旧值不得继续显示成实时值。
- 写操作绝不自动重试；写超时表示结果未知，必须待确认/读回，不能重放。批量写同样如此。
- 协议地址和 S7 类型只存在于点表配置与西门子适配器；UI 和应用服务只使用逻辑点名。
- 驱动库只能出现在 Siemens 适配器项目中，必须能替换；先做基本类型的真实验证，不静默转换不支持的类型。
- UI 只通过 `ForgeLine.Brush.*` 语义主题资源取色，不在页面硬编码颜色；背景/文字等前景优先显式使用 `DynamicResource` 主题刷子（M0-02b 实测 `ui:TextBlock` 的 Secondary/Tertiary 快捷外观在切换后未刷新，不能只依赖它）；状态同时用文字/图标表达，不只靠颜色。色板键/值/对比度规则见 [UI_THEME.md](docs/conventions/UI_THEME.md)，改 token 必须同时改深/浅字典与测试。
- 运行时主题切换只走 `ForgeLine.UI.Theming.ThemeService.Apply`（在 UI 线程）：它把 WPF-UI 基础主题和 `Palette.Dark/Light.xaml` 成对更新，并同步 `CurrentTheme`。不要在其它模块直接调用 `ApplicationThemeManager.Apply` 或单独替换 Palette；`App.xaml` 默认合并 WPF-UI Dark 字典 + `Palette.Dark`。M0-06d 起保存主题偏好并在 `CreateShell` 前应用；跟随系统尚未实现。
- Shell 的 WPF-UI `FluentWindow` 必须保留 `ExtendsContentIntoTitleBar="True"` 与带 `ShowMinimize/ShowMaximize/ShowClose` 的 `ui:TitleBar`（M0-05a 已验证）；没有它就没有窗口按钮和可拖动的标题栏命中区。Prism 的 `ContentControlRegionAdapter` 要求 Region 宿主的 `Content` 初始为空：`ContentRegionHost` 保持空，静态占位放独立覆盖层（详见 [SHELL.md](docs/conventions/SHELL.md)）。
- WPF-UI `NavigationViewItem` 只做菜单外观：**不设置 `TargetPageType`**（否则 WPF-UI 会调用自带 `NavigateInternal`），通过 `Command` 发起 Prism `RequestNavigate`；菜单 `IsActive` 只由 Prism 导航成功结果（`NavigationResult.Result == true`）回写，不能在点击时先行改变选中态。首次成功导航后隐藏 `ContentPlaceholder`；同一路由重复激活不重复导航。当前没有返回/前进 UI 或 WPF-UI 导航服务。
- 配置、用户偏好与日志遵循 [ADR-0006](docs/adr/0006-settings-preferences-and-logging.md)：基础配置只读、用户偏好与日志分开放 `%LOCALAPPDATA%\ForgeLine\`；UI 库不读文件/不引用 Infrastructure/Serilog；JSON 严格校验、schemaVersion 变更、同目录临时文件 + 原子替换；日志/异常边界不能变成全局吞异常。M0-06 已实现基础配置 v1、Serilog 日志/异常边界、偏好原子保存/损坏备份与首屏主题/窗口应用；保存失败 UI 提示、跟随系统、多显示器混合 DPI 仍未实现。
- 日志文件保持 UTF-8 JSONL，展示不写回/不改格式；人读优先用 `scripts/show-logs.ps1`（只读、中文事件词典、未知事件英文回退、`-Details` 保留异常/原始 JSON）。UI 日志查看器仍未实现，后续放诊断/维护页并复用同一事件词典；不要把读日志文件或 Serilog 依赖带进 `ForgeLine.UI`。
- WPF-UI 提供外观控件，Prism 提供模块/Region/导航。不要同时启用 WPF-UI 的页面导航服务，避免两套路由和返回栈。

## 5. 版本与许可基线

- .NET SDK 在 `global.json` 固定；目标框架 `net10.0-windows`。当前开发机 SDK 为 10.0.401。
- WPF-UI 4.3.0（MIT）为基线；只能有一套 WPF 控件主题，不引入 MaterialDesign/MahApps。
- **Prism 采用 8.1.97（最后 MIT 版本），已同意该路线；M0-02c/02d 已在 .NET 10 上通过 PrismApplication、组合根、构造注入、模块、Region 与导航验证，M0-02e 已通过 MediatR/Polly 同容器验证。** Prism 9.0.537 是 Community/Commercial 双许可，在未取得覆盖外包/脚手架复用的明确许可前不采用；若 8.1.97 验证失败，先停下来记录问题并重新决策，不擅自切到 Prism 9。
- MediatR 固定 12.4.1（Apache-2.0）；不能自动升级到改为 RPL/商业许可的新版本。
- Polly 基线 8.9.1（BSD-3-Clause）。
- MediatR 与 Prism 共用同一个 DryIoc 容器：把 DryIoc 容器本身注册为 `IServiceProvider`，显式注册 `IMediator` 和所需的请求处理器；不建第二套 Microsoft DI 容器，不调用默认 `AddMediatR` 做全程序集扫描（M0-02e 已验证该路径）。Polly 用 `ResiliencePipelineBuilder` 按操作显式建管道；写操作仍不得自动重试。
- NuGet 版本统一由仓库根 `Directory.Packages.props` 中央管理（中央包管理），项目里的 `PackageReference` 不写 `Version`；新增/升级包只改中央版本文件并记录理由/许可。正式仓库的中央文件、`Directory.Build.props`（警告按错误、nullable、锁文件）与 `.editorconfig` 已在 M0-03a 落盘；细则见 [BUILD.md](docs/conventions/BUILD.md)。
- M0-03b 首次真实验证：`ForgeLine.UI` 的 `packages.lock.json` 已入库（WPF-UI 4.3.0 + 传递 WPF-UI.Abstractions 4.3.0）；`CI=true` 下 `dotnet restore --locked-mode` 通过；以后每个正式项目的锁文件也必须提交。
- M0-06c 已正式加入并验证日志基线：`Serilog 4.4.2` + `Serilog.Sinks.File 8.0.0`（Apache-2.0，中央包管理/锁文件/还原/Debug+Release 构建通过，Infrastructure 直接引用；不引入 Microsoft.Extensions.Logging 宿主或第二容器）。
- WPF-UI 集成注意：临时/测试项目根命名空间不要以 `.Wpf` 结尾，否则生成的 `Wpf.Ui.*` 会被解析到项目子命名空间；正式 `ForgeLine.UI`/`ForgeLine.Desktop` 不受此影响。
- S7 协议库未定；M1 比较验证 1512 真机兼容性、类型/批量读、错误语义、维护状态与许可后再定版。
- 新增依赖必须说明用途、许可和为什么现有依赖不够；升级主版本前先查许可和兼容性，并记录 ADR。
- 这是工程约定，不是法律意见。许可不确定时先向权利方取得书面说明，不默默假设可以使用。

## 6. 工作方式与完成标准

- 一次只做小而有价值的变化；保持 `main` 每次提交可构建。使用 Conventional Commits 风格，提交应能独立回滚；参考目录在仓库外，不得通过复制或移动进入仓库。
- 按当前微步骤单步推进：先说明目的/不做什么/验收，再实现、验证、提交并推送；不要一次完成整个里程碑。每步用通俗中文说明一个本次涉及的关键概念，指出对应代码位置，并把验证证据/学习摘要记入 `docs/LEARNING_LOG.md`，帮助用户边做边理解并支持跨电脑恢复。
- 任务先写清验收条件；相关单测/契约测试与文档同步更新，不把“能编译”当完成。
- 新功能优先证明既有边界够用，不先加抽象层、空项目或“以后可能用”的接口。
- 不为了最新版同时升级 Prism、MediatR、WPF-UI 等大件；每次只做一个可验证的升级。
- 日志使用结构化字段（设备 Id、点名、错误码）；不要逐周期记录正常轮询值；不要记录口令或完整敏感连接信息。
- async 全链路并传取消令牌；禁止 UI 线程 sync-over-async、无界 `.Result`/`.Wait()` 和后台线程同步调用 UI。
- 测试默认不依赖真机。假通道只能用于测试/明确标记的演示；真机未测的项目必须写“未验收”，不能写成“已支持”。
- 新增主题、控件或模块指南必须由真实演练验证；`AGENTS.md` 保持短小稳定，状态与细节放 ADR/里程碑文档。
- 环境自检命令 `pwsh -NoProfile -File .\scripts\check-environment.ps1` 已实测；应用构建、测试、发布命令在对应脚本建立并验证后再写入本文件，不编造不存在的脚本。
- 当前已实测命令：`dotnet restore ForgeLine.slnx`、`dotnet build ForgeLine.slnx -c Debug`、`dotnet build ForgeLine.slnx -c Release`、`dotnet test ForgeLine.slnx -c Debug --no-build`（M0-07a：90/90 通过，其中 UI 15、Infrastructure 75；Release 同样通过）；`pwsh -NoProfile -File .\scripts\measure-startup.ps1 -Runs 12 -WarmupRuns 1`（M0-07b 实测，PowerShell 7.5+；需可关闭的桌面窗口，结束时恢复偏好；默认会先 Release 构建，可加 `-SkipBuild`）；`pwsh -NoProfile -File .\scripts\show-logs.ps1`（M0-06e 实测，只读中文日志；`-Level Warning` / `-Event StartupSummary` / `-Details` / `-Follow` 已验证）；启动 Debug 宿主为 `artifacts\bin\ForgeLine.Desktop\debug\ForgeLine.Desktop.exe`（M0-06d 已验证标题 ForgeLine、写日志、保存偏好并正常关闭）。Debug/Release 产物在 `artifacts/bin/<项目>/<debug|release>/`。

## 7. 当前约束与待确认

- **M0-07c 目标参考工控机与冷启动已按用户要求暂时搁置**；不能以开发机热启动基线代替，也不擅自重启；M0-07 未关闭，因此 M0-08 CI/里程碑收口仍在等待。当前没有自动排定的下一微步骤；下一步由用户确认（恢复 M0-07c 或指定新的小步骤），不要自行跳过缺口宣称 M0 关闭。
- 1512 现场信息（不阻塞 M0）：1512C-1 PN 还是 1512SP-1 PN、完整订货号/固件、网口/IP、TIA 条件、是否有测试 PLC 或仿真。
- 目标 Windows 版本、分辨率/DPI、是否需要登录和安装器；未确认前不把登录或安装器加入 v0.1。
- 任何计划外的新能力先记入开发计划的待评估区，不直接扩大当前任务范围。
