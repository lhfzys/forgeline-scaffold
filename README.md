# ForgeLine

面向工业上位机、MES 客户端与产线监控的 .NET 10 WPF 脚手架。

目标：**可快速复用、安全可靠、统一视觉**。采用 WPF-UI 统一外观、Prism 组织模块与导航、MediatR 处理应用消息、Polly 管理按操作的容错；第一版只打通西门子 S7-1500 系列 1512 的可信数据链。

## 当前状态

**M0-03 已完成。** M0-02 的 WPF/WPF-UI/Prism/MediatR/Polly 临时验证已关闭并清理，结论见 [ADR-0005](docs/adr/0005-verified-stack-baseline.md)。正式仓库已建立 `.editorconfig`、`Directory.Build.props`、`Directory.Packages.props` 中央包管理、[构建约定](docs/conventions/BUILD.md) 与 [依赖边界](docs/conventions/DEPENDENCIES.md)；独立 `ForgeLine.UI` 类库与可启动的 `ForgeLine.Desktop` 空壳宿主均已通过构建。下一步 M0-04a：在 `ForgeLine.UI` 定义语义主题 token 与深/浅资源字典。

## 先读哪些文档

1. [AGENTS.md](AGENTS.md)：目录、依赖、启动/可靠性红线与工作方式。
2. [开发执行计划](docs/DEVELOPMENT_PLAN.md)：当前任务、验收条件、里程碑和调整记录。
3. [M0 微步骤手册](docs/iterations/M0.md)：当前迭代拆到什么粒度、每一步要理解和验证什么。
4. [脚手架方向方案](docs/SCAFFOLD_PLAN.md)：为什么是“小内核 + 可选模块”、UI/PLC/性能/许可取舍。
5. [ADR 索引](docs/adr/README.md)：已经落盘的关键决策。
6. [学习记录](docs/LEARNING_LOG.md)：每个微步骤做了什么、验证结果、应理解的概念与未验证边界。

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

所有产物集中到仓库根 `artifacts/`：`ForgeLine.UI` 类库与 `ForgeLine.Desktop` 宿主分别输出到 `artifacts/bin/<项目名>/debug/`、`.../release/`，中间文件在 `artifacts/obj/<项目名>/...`；子项目内不生成 `bin/`、`obj/`。`artifacts/` 被 Git 忽略，中央包版本只在 `Directory.Packages.props` 修改，详见 [构建约定](docs/conventions/BUILD.md)。当前 Desktop 只是无主题的空壳窗口；测试命令在首个测试项目建立后补入。
