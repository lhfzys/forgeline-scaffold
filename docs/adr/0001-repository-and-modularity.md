# ADR-0001：仓库位置、分层与编译期模块

- 状态：Accepted
- 日期：2026-12-22

## 决策

- 仓库根为 ForgeLine 工作副本（本机 `D:\workspace\dsh-wpf\ForgeLine`，其他电脑可克隆到任意路径），远程 `origin` 为 `git@github.com:lhfzys/forgeline-scaffold.git`。参考项目位于当前工作区同级的 `_review`，不纳入版本管理。
- 目录按职责分层：`platform/hosts`、`core`、`contracts`、`infra`、`ui`、`drivers`、`modules`、`tests`，细节见 [开发计划](../DEVELOPMENT_PLAN.md) 和根 `AGENTS.md`。
- 初版扩展单元是编译期 Prism 模块，不加载磁盘 DLL，不建可回收 AssemblyLoadContext；运行期插件在有真实独立交付需求前不做。
- `ForgeLine.UI` 是独立通用 UI 库，只依赖 WPF、WPF-UI 与必要的通用 .NET 库，不依赖 Prism、MediatR、Polly、领域契约或实现项目。
- 组合根只有宿主 `ForgeLine.Desktop` 一处；功能项目按明确边界创建，不提前建空项目。

## 理由

参考项目的运行期插件体系带来反射扫描、隔离上下文、类型一致性和启动成本；我们的核心目标是可快速复用和安全可靠，不是第三方插件市场。先保持契约清晰、模块可加，必要时再增加运行期宿主。

## 后果

- 新模块需重新编译/发布，但启动路径更小、部署更简单。
- 依赖方向以代码评审与边界测试保护；UI 库可给其它 WPF 项目单独引用。
- 若未来必须运行期加载，需另立 ADR，且不得破坏现有模块和契约用法。
