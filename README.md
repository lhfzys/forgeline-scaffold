# ForgeLine

面向工业上位机、MES 客户端与产线监控的 .NET 10 WPF 脚手架。

目标：**可快速复用、安全可靠、统一视觉**。采用 WPF-UI 统一外观、Prism 组织模块与导航、MediatR 处理应用消息、Polly 管理按操作的容错；第一版只打通西门子 S7-1500 系列 1512 的可信数据链。

## 当前状态

**M0 准备中。** 已建立仓库、空解决方案、规划、ADR 和 `AGENTS.md`；尚未创建应用项目。下一步是 M0-02：验证 Prism 8.1.97（MIT）在 .NET 10 上的最小可用性。

## 先读哪些文档

1. [AGENTS.md](AGENTS.md)：目录、依赖、启动/可靠性红线与工作方式。
2. [开发执行计划](docs/DEVELOPMENT_PLAN.md)：当前任务、验收条件、里程碑和调整记录。
3. [脚手架方向方案](docs/SCAFFOLD_PLAN.md)：为什么是“小内核 + 可选模块”、UI/PLC/性能/许可取舍。
4. [ADR 索引](docs/adr/README.md)：已经落盘的关键决策。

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
- WPF-UI 4.3.0（MIT）；Prism.Wpf / Prism.DryIoc 8.1.97（MIT，待 M0-02 验证）；MediatR 12.4.1（Apache-2.0）；Polly 8.9.1（BSD-3-Clause）。
- 不把 Prism 9 的 Community/Commercial 双许可假设成“个人外包免费”；当前不采用 Prism 9。

## 构建

M0 尚未建立应用项目；目前只有空解决方案。应用项目建立后，构建、测试和发布命令由仓库脚本实测后写入这里和 `AGENTS.md`，不提前编造。
