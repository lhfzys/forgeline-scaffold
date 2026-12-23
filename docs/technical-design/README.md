# ForgeLine 核心设计文档包

本文件说明重新开启实现窗口时应携带、阅读的最小设计资料，以及它们的权威顺序。

## 必读的四份文档

1. [目标架构：理想最终形态](../architecture/FINAL_ARCHITECTURE.md)
   - 架构目标、分层、运行时、设备/链路模型、容量与现场边界。
2. [TD-001：Device Runtime 与 Device Capability SDK](TD-001-device-runtime-and-capability-sdk.md)
   - .NET 项目结构与程序集依赖矩阵、三进程边界、DriverHost/IPC、Worker 身份与管道 ACL、隔离分级、消息限制、Driver SDK。
3. [TD-002：命令安全与 PLC 握手协议](TD-002-command-safety-and-plc-handshake.md)
   - 所有写/控制命令的预写台账、生命周期、关键命令的 PLC 序号/回执握手、恢复对账、RPO/RTO。
4. [TD-003：租约、fencing 与审计完整性](TD-003-lease-fencing-and-audit-integrity.md)
   - 控制权租约、RuntimeEpoch/RuntimeInstanceId/LeaseSequence/FencingToken、发送门禁、审计威胁模型与防篡改。

**只用目标架构文档 + 旧 ADR 不足以开始实现**：项目/程序集边界、驱动 IPC、写命令握手和租约/fencing 的具体契约都在 TD-001–TD-003 中。不要把这三份技术设计遗漏。

## 现有 ADR（补充，不是新目标架构的完整替代）

现有 ADR 位于 `docs/adr/`，仍是既有仓库/技术基线的重要参考：仓库与模块化方向、WPF-UI/Prism 分工、Prism 8 许可路线、Siemens 1512 范围、验证过的技术栈、配置/偏好/日志边界、启动预算。它们形成于前一轮脚手架实施；其中的工程目录名、里程碑状态与“当前实现”描述不代表新目标架构。若旧 ADR 与新目标架构/TD 冲突，先记录新的架构决策再实施，不要把旧任务清单当作新实现基线。

## 新窗口建议的开场指令

> 先完整阅读 `docs/architecture/FINAL_ARCHITECTURE.md` 和 `docs/technical-design/TD-001`、`TD-002`、`TD-003`，并检查仓库当前状态。不要再从旧的里程碑任务单中寻找当前任务。下一阶段是工程验证：先做三进程骨架、程序集依赖的架构测试、DeviceRpc 握手/资源限制、Worker 身份与管道 ACL 验证；关键写命令实现必须等 TD-002/TD-003 的联合契约测试通过。不要重新打开架构讨论，除非发现与已确认契约的明确冲突。

## 实施前仍需确认的开放项

- 每 Worker 唯一 Windows 安全身份/DACL 机制的实测可行性（受限令牌/能力 SID 或等价低权限登录身份）。
- 具体设备/驱动的 PLC mailbox 物理布局、`PayloadHash` 规范化输入和测试向量，以及没有握手能力时的命令可用性配置。
- TPM/受保护密钥与独立审计锚点的实际部署方案；没有独立锚点时须记录较低的保障等级。
- RPO/RTO（RTO 4 小时、RPO 15 分钟、只读 API 15 秒、写恢复 15 分钟等）在目标硬件/备份方案上的实测值。
- 事件可靠性、快照订阅、Module SDK、现场部署参数等后续技术设计。

## 不属于本设计包的旧实施资料

旧迭代计划、M0 手册/任务看板、学习记录和旧实现代码是上一轮脚手架的实施资产，不是新目标架构的设计契约。新窗口若仍在同一仓库工作，可把代码/构建环境作为起点或对照；但不要用它们覆盖本目录已确认的架构决定。若要完全干净的环境，至少携带本页列出的四份文档及需要保留的 ADR/构建基线。
