---
name: forgeline-step
description: Advance the ForgeLine scaffold by exactly one verified development step. Use when continuing or resuming ForgeLine work on any computer, when the user says continue/next step, or before implementing the next milestone task.
---

# ForgeLine 单步推进

本技能是推进工作的**流程**，不是架构知识的第二份副本。规则以仓库根 `AGENTS.md` 为准，当前任务以 `docs/DEVELOPMENT_PLAN.md` 为准，已接受的取舍以 `docs/adr/` 为准。

## 1. 开始前先恢复事实

1. 确认当前目录在 ForgeLine Git 仓库内，读取 `AGENTS.md`、开发计划中“当前焦点”和对应任务、相关 ADR。
2. 检查工作区：`git status --short --branch`。如果落后远程且工作区干净，执行 `git fetch origin --prune`，再执行 `git merge --ff-only origin/main`；有未提交改动时先弄清归属，不覆盖、不顺手提交。
3. 找到唯一的 `[~]` 任务，或按依赖顺序取第一个未完成且可执行的任务。若任务大于一次可验证的小改动，先在对应 `docs/iterations/` 手册里拆出微步骤，不要一次做完整里程碑。
4. 如果环境变化或刚换电脑，按 `docs/ENVIRONMENT.md` 检查工具；不要复制另一台电脑的 `bin`、`obj`、私钥、用户配置或本地数据目录。

## 2. 动手前先对齐

先用简短中文说明：

- 当前任务 ID 和这次只做哪一步；
- 为什么现在做、依赖哪个 ADR；
- 这次**不做什么**；
- 可验证的完成条件。

如果发现范围、验收条件或架构边界不清楚，先更新计划/向用户确认；不要凭“做着看”扩大范围。用户没要求时，不与当前任务无关地顺手重构。

## 3. 小步实现与验证

- 只改完成任务所必需的文件，遵守 `AGENTS.md` 的依赖/启动/可靠性红线。
- 新包/新主版本先查许可与必要性；Prism 8.1.97 是当前路线，不擅自换成 Prism 9 或新 MediatR 主版本。
- 临时 spike 放仓库外或明确忽略的临时位置，不把试验代码混入正式项目；结论写 ADR。
- 运行与任务相称的验证：构建、测试、真实运行或手动检查。失败就记录失败和原因，不把预期警告/未验证项写成通过。
- 需要改动稳定规则才改 `AGENTS.md`；需要做取舍写新的 ADR 或更新状态，不在聊天里留“口头约定”。

## 4. 每一步都要帮用户理解

完成或遇到阻碍后，用中文简要回报：

1. **做了什么**：具体文件和结果。
2. **为什么这样做**：它解决什么问题，替代方案为什么不选。
3. **本次理解点**：一个最关键的框架/架构概念，用本项目里的实际代码路径解释，而不是背定义。
4. **怎么验证的**：命令结果或人工观察，不编造。
5. **限制与下一步**：当前风险、未验收项和下一项小任务。

同时把本步的摘要追加到 `docs/LEARNING_LOG.md`：做了什么、验证证据、应理解的概念和未验证边界，让另一台电脑或下一次会话也能恢复学习上下文。

不要贴大段无关日志或源代码；引用改动文件与关键行即可。

## 5. 结束前让两台电脑都能接着做

- 更新 `docs/DEVELOPMENT_PLAN.md`：仅在证据齐全时将状态改 `[x]`，写结果/证据；保持“当前焦点”准确。
- 一个任务/微步骤一个 Conventional Commit（如 `feat(ui): add theme tokens`）。只提交本任务相关的文件，不提交构建产物、本地日志、密钥、机器配置。
- 在提交已验证的工作后推送到 `origin main`；无网络时保留本地提交并在下次开始前推送，不能在两台电脑上同时推进同一个未合并步骤。
- 最终给出当前提交短哈希、工作区状态与下一任务。若用户说“继续”，默认只推进下一微步骤，不擅自跳到下一里程碑。
