# ForgeLine

面向工业上位机、MES 客户端与产线监控的 .NET 10 WPF 脚手架。

目标：**可快速复用、安全可靠、统一视觉**。采用 WPF-UI 统一外观、Prism 组织模块与导航、MediatR 处理应用消息、Polly 管理按操作的容错；第一版只打通西门子 S7-1500 系列 1512 的可信数据链。

## 当前状态

**M0-06e 已完成中文只读日志查看，M0-07a/07b 已完成当前开发机 Release 热启动基线；M0-07 尚未关闭，M0-07c 目标机/冷启动按用户要求暂缓。** 日志文件保持 JSONL，`scripts/show-logs.ps1` 可把配置/偏好/启动/异常事件显示为中文单行摘要，并支持级别/事件过滤、详情和实时跟踪（[用法](docs/conventions/LOGGING.md)）。12 个有效 Release 热启动样本：外部启动前→T2 p50≈1113.8 ms、p95≈1169.7 ms；暂定热启动 p95≤1500 ms 见 [ADR-0007](docs/adr/0007-startup-budget.md)，原始证据在 [热启动样本](docs/evidence/M0-07b-warm-startup.json)。当前 90 项测试通过；仍未有业务或 PLC 连接，UI 日志查看器/跟随系统/保存失败提示等未实现。

## 先读哪些文档

> 先看最终目标全景：[ForgeLine 目标架构（v0.1 最终形态 · 评审稿）](docs/ARCHITECTURE.md)——分层、项目边界、运行时数据链、最终界面、后置范围与评审问题，一页确认是否按此方向推进。

1. [AGENTS.md](AGENTS.md)：目录、依赖、启动/可靠性红线与工作方式。
2. [开发执行计划](docs/DEVELOPMENT_PLAN.md)：当前任务、验收条件、里程碑和调整记录。
3. [M0 微步骤手册](docs/iterations/M0.md)：当前迭代拆到什么粒度、每一步要理解和验证什么。
4. [脚手架方向方案](docs/SCAFFOLD_PLAN.md)：为什么是“小内核 + 可选模块”、UI/PLC/性能/许可取舍。
5. [ADR 索引](docs/adr/README.md)：已经落盘的关键决策。
6. [学习记录](docs/LEARNING_LOG.md)：每个微步骤做了什么、验证结果、应理解的概念与未验证边界。
7. [主题与语义颜色约定](docs/conventions/UI_THEME.md)：色板 token、对比度门槛与资源键检查规则。
8. [基础配置 v1 约定](docs/conventions/CONFIG.md)：只读 JSON、严格校验、字段级错误与测试。
9. [文件日志与中文查看约定](docs/conventions/LOGGING.md)：Serilog JSONL、配置级别与降级、`show-logs.ps1` 中文事件词典和用法。
10. [全局异常边界](docs/conventions/ERROR_HANDLING.md)：Dispatcher / AppDomain / 未观察任务异常处理与已验证范围。
11. [配置、用户偏好与日志边界 ADR](docs/adr/0006-settings-preferences-and-logging.md)：JSON v1、原子保存、Serilog 边界与全局异常。
12. [用户偏好与首屏应用](docs/conventions/PREFERENCES.md)：v1 偏好 schema、原子保存/损坏恢复、窗口位置与主题首屏应用。
13. [启动计时约定](docs/conventions/STARTUP.md)：T0/T1/T2、阶段标记、单条 `StartupSummary` 与测量边界。
14. [启动预算 ADR](docs/adr/0007-startup-budget.md)：当前开发机 Release 热启动基线、暂定门槛与目标机/冷启动未验证边界。

## 公司电脑 / 家里电脑切换

以 GitHub 仓库为唯一事实源，不在电脑之间复制 `bin/`、`obj/`、私钥、日志或本地用户配置。每台电脑单独安装 Git 和 .NET SDK 10.0.4xx，单独配置 SSH 密钥，然后克隆仓库并运行只读的环境检查：

```powershell
pwsh -NoProfile -File .\scripts\check-environment.ps1
```

完整步骤、开工/收工清单和状态存放位置见 [docs/ENVIRONMENT.md](docs/ENVIRONMENT.md)。AI 助手继续单步开发时可按仓库内 [forgeline-step 技能](.agents/skills/forgeline-step/SKILL.md) 的流程推进（DSH 以仓库根为工作目录时自动发现；否则让它先读该文件）：它规定怎样找到当前唯一任务、验证、说明概念、提交并推送；规则本身仍以 `AGENTS.md`、开发计划和 ADR 为准，不形成第二份真相。

## 目标结构

```text
ForgeLine/
  AGENTS.md
  ForgeLine.slnx
  docs/
  platform/
    hosts/ForgeLine.Desktop/              WPF 宿主、组合根、Shell
    core/ForgeLine.Core/                  设备监督、采集、策略，无 WPF
    contracts/                            Core 与 Devices 契约
    infra/ForgeLine.Infrastructure/       配置、日志、本地存储、时钟
    ui/ForgeLine.UI/                      独立可复用的 WPF UI 库
    drivers/ForgeLine.Plc.Siemens/        S7-1500/1512 适配器
    modules/                              Overview、DeviceCenter 等 Prism 模块
    tests/                                边界与行为测试
```

项目边界与依赖规则见 [AGENTS.md](AGENTS.md)；在对应任务开始前不提前创建空项目。

## 仓库与许可基线

- 远程：`git@github.com:lhfzys/forgeline-scaffold.git`
- WPF-UI 4.3.0（MIT）；Prism.DryIoc 8.1.97（MIT，M0-02 验证通过）；MediatR 12.4.1（Apache-2.0）；Polly.Core 8.9.1（BSD-3-Clause）。
- NuGet 版本由仓库根 `Directory.Packages.props` 集中管理，正式项目引用包时不重复写版本号；M0-02b 的临时工程已验证该方式。
- 不把 Prism 9 的 Community/Commercial 双许可假设成“个人外包免费”；当前不采用 Prism 9。

## 构建

在仓库根执行：

```powershell
dotnet restore ForgeLine.slnx
dotnet build ForgeLine.slnx -c Debug
dotnet build ForgeLine.slnx -c Release
```

所有产物集中到仓库根 `artifacts/`：`ForgeLine.UI`、`ForgeLine.Desktop`、`ForgeLine.Infrastructure`、`ForgeLine.UI.Tests`、`ForgeLine.Infrastructure.Tests` 分别输出到 `artifacts/bin/<项目名>/debug/`、`.../release/`，中间文件在 `artifacts/obj/<项目名>/...`；子项目内不生成 `bin/`、`obj/`。`artifacts/` 被 Git 忽略，中央包版本只在 `Directory.Packages.props` 修改，详见 [构建约定](docs/conventions/BUILD.md)。测试命令：`dotnet test ForgeLine.slnx -c Debug`（当前 90 项：UI 15 + Infrastructure 75；导航/窗口仍由人工 CUA 运行验证，自动化窗口测试尚未建立）。采样命令：`pwsh -NoProfile -File .\scripts\measure-startup.ps1 -Runs 12 -WarmupRuns 1`（Release、PowerShell 7.5+，仅热启动）。日志查看：`pwsh -NoProfile -File .\scripts\show-logs.ps1`（默认中文摘要；`-Level Warning`、`-Event StartupSummary`、`-Details`、`-Follow`）。日志在每用户 `%LOCALAPPDATA%\ForgeLine\Logs`，偏好文件在 `%LOCALAPPDATA%\ForgeLine\preferences.json`；CI 后续继续补齐。
