# ForgeLine 核心技术契约设计 02

## 命令安全与 PLC 握手协议

| 文档信息 | 内容 |
|---|---|
| 文档性质 | P0 技术设计，供实现评审与契约测试对照 |
| 日期 | 2026-12-23 |
| 前置设计 | Device Runtime / Capability SDK 的进程、驱动和 IPC 边界已经确定 |
| 范围 | 所有设备写/控制命令的预写台账、关键命令的 PLC 执行回执握手、状态机、恢复对账与 RPO/RTO |
| 不在本文范围 | 租约/fencing 的具体生成与授权校验（另有设计）、具体 PLC 地址分配、各厂商协议库实现、WPF 页面 |

## 0. 结论先行

1. **所有会改变设备状态的设备写/控制命令都先落本地命令台账并成功刷盘，之后才允许发送**；包括点写、配方下载、触发、复位、脉冲、规则/配方/工作流发起的写入。读/查询不走命令台账。
2. **关键命令**（脉冲、复位、一次性、不可逆、时序敏感、普通读回不能确认结果的动作）除预写台账外，还必须具备 PLC 程序的执行回执握手，或者被标记为“需人工确认”且不能假装成功。
3. **S7、Modbus 没有原生幂等键**；不能把命令 ID、命令序号或普通读回当作自动幂等。命令的幂等性必须在 PLC 程序中通过“写参数 → 最后写触发序号 → PLC 只执行一次 → 写回执”的约定实现。
4. **执行序号放在 PLC 掉电保持区**。恢复或从备份重建时，PLC 的 `LastConsumedSequence` 和回执是设备已处理到哪里的权威信息；本地旧备份不能把序号倒退或覆盖 PLC 的序号状态。
5. **未知不是失败，也不是成功**：超时、断线、服务崩溃、Worker 被杀、回执不可读，都保留 `WriteOutcome.Unknown`。只有新的可核验事实（PLC 回执、经授权的读回确认、现场人工确认）才能追加 `Resolution` 事件；历史记录不覆盖、不删除。
6. 所有设备写/控制命令（包括授权用户发起的停止类软件命令）都要求预写台账/审计与刷盘；台账写失败就拒绝发送。真正的急停和安全联锁由独立 PLC/硬接线安全回路实现，不受本协议可用性影响。

---

## 1. 术语、命令分类与落盘范围

### 1.1 统一术语

与《Device Runtime 与 Device Capability SDK》的命名冻结一致：

| 术语 | 含义 |
|---|---|
| `CommandId` | Runtime 命令层生成的全局唯一 ID（128 位；存储于台账及 PLC 参数区/回执）；所有设备写/控制命令必有 |
| `CommandSequence` | 单设备、单 PLC 握手协议中的单调递增序号（uint64）；只用于需要执行回执握手的命令。不是 `CommandId`，不由 DriverHost/驱动随意生成 |
| `CommandType` | 由驱动 manifest 声明的、经 PLC 程序识别的命令类型码/标识 |
| `PayloadVersion` | 命令参数结构版本（与 CommandType 匹配） |
| `Payload` | 规范化后的命令参数（设备/驱动约定的字节或字段结构） |
| `PayloadHash` | 对 `CommandType + PayloadVersion + PayloadLength + Payload` 等约定内容计算的 SHA-256；具体规范由驱动/PLC 约定并提供测试向量 |
| `WriteOutcome` | Runtime 层的终态：`Confirmed`、`Failed`、`Rejected`、`Unknown`；不含 `Accepted` 作为终态 |
| `ExecutionStatus` / `ExecutionResult` / `ExecutionTimestamp` | PLC 回执字段：PLC 侧执行状态、业务结果和时间；由 Runtime 映射为 `WriteOutcome` |
| `Resolution` | 对 `Unknown` 命令的后续追加确认/否定事实；不覆盖原 Unknown 记录 |

### 1.2 命令分类

| 类型 | 定义 | 预写台账 | 执行回执握手 | 其他要求 |
|---|---|---|---|---|
| 读/查询 | 不改变设备状态；只读点、快照、诊断查询 | 不需要命令台账 | 不需要 | 访问审计按安全策略；故障/质量规则另述 |
| 设备写/控制命令 | 所有改变设备状态的命令：普通点写、置值、触发、下载配置、配方/计划任务/规则写入、停止类软件命令等 | **全部需要**：授权检查后写入本地追加型台账并刷盘；失败则拒绝发送 | 仅“关键命令”需要 | 一次发送，不自动重试；结果按 `WriteOutcome`；批量逐项返回 |
| 关键命令（Critical） | 设备写/控制命令的子集：脉冲、复位、一次性、不可逆、时序敏感、多步/序贯动作、普通读回无法确认结果或质量关键的操作；具体命令在驱动 manifest/设备配置中声明，运行时不能降级 | 需要 | **必须**用 PLC 序号+回执握手，或标记 `NeedsManualConfirmation` 并禁止宣称自动成功 | 可能需要加强授权/二次确认；同一设备同一时刻最多一个关键命令在途 |
| 停止类命令（StopClass） | 设备能力元数据中预定义的停止/暂停/安全降级类软件命令；不是硬接线急停/安全联锁的替代 | 需要（与所有写/控制命令相同） | 若同时被声明为关键命令则仍需握手或人工确认 | **免控制租约**（独立权限、身份、审计仍必须）；优先于普通排队；不能绕过台账 fail-closed |

- **安全边界**：即使平台命令层不可用，现场硬接线急停、安全 PLC 安全功能必须由 PLC/安全控制系统独立实现；软件“停止类命令免租约”不等于安全认证的急停，不承诺替代安全回路。
- 命令分类是设备能力/配置的一部分；调用者/操作员不能自称为“普通写”规避握手。对同一能力的多个别名命令，按最严格分类。

### 1.3 台账成功的含义

- “落盘成功”指追加完完整命令/审计记录，并完成向持久介质的同步刷盘（`Flush(flushToDisk: true)` 或等价耐久保证）；不是写入操作系统缓存即算成功。
- 台账服务/磁盘不可写、写满、权限错误或 fsync 失败时：本次写/控制命令**拒绝发送**，返回明确错误。不能因为中心审计库故障就放行，也不能退回到“内存记一下”。
- 台账保留本地权威；中心审计是异步副本。中心不可用不影响本地台账落盘。
- 该规则适用于所有设备写/控制命令，包括停止类软件命令；硬接线安全回路不受平台影响。

---

## 2. 命令生命周期与本地命令台账

### 2.1 Runtime 命令状态机

```text
Requested
  → Validated（参数、类型、能力、目标、payload 版本/hash）
  → Authorized（权限 + 控制租约/fencing 在候选时点有效）
  → SequenceBaseline（仅关键命令：读取 PLC 握手头/最后序号）
  → SequenceAllocated（仅关键命令：S = 分配序号）
  → IntentRecorded  ◄── 必须刷盘成功；失败则 RejectedBeforeSend，绝不发送
  → Dispatching（参数写入/读回校验/最终触发写入或普通点写）
  → AwaitingResult / AwaitingReceipt
  → Confirmed | Failed | Rejected | Unknown

任何在 IntentRecorded 前失败的路径 → RejectedBeforeSend / CancelledBeforeSend（没有设备写）
Unknown 之后只能追加 Resolution 事件，不能“改回 Confirmed”或自动重发。
```

- **`IntentRecorded` 是发送的硬门禁**：以下所有发送动作都必须在它的 fsync 完成后发生。门禁在 DriverGateway/命令分发层强制执行，不靠驱动自觉。
- **序列号分配只发生在台账意图持久化前**；分配失败/PLC 握手头不可信时进入拒绝或等待状态，不发送。
- **同一设备同一时刻最多一个关键命令在途**（同一命令邮箱/脉冲/复位等）。下一条关键命令必须等上一条进入终态/Resolution，且该设备的写分发门禁清空；普通点写与关键命令也不能在 mailbox 相关的同一事务资源上并发。
- 如果 `IntentRecorded` 持久化后、实际发送前崩溃：恢复后按第 4 节读取 PLC 状态；只有在确认握手状态完整、触发序号未写入且 PLC 未处理该序号时才能记为“未发送/失败”；无法证明时保持 Unknown。
- 命令终态/回执记录也写入本地台账。若发送后追加终态失败：服务进入受影响设备的写阻断（写门禁关闭）并告警，不能假装成功或自动重发；恢复后依据 PLC 回执/人工 Resolution 补齐。
- `Rejected` 代表发送前或发送时被明确拒绝（参数/hash/授权/租约/PLC 校验等），`Failed` 代表已确认执行但结果失败，`Unknown` 代表无法确认动作是否发生/成功。

### 2.2 本地命令/审计台账记录

台账采用追加型分段日志（详见《租约、fencing 与审计完整性》的持久化格式）。命令记录的逻辑字段至少包含：

| 类别 | 字段 |
|---|---|
| 信封 | `recordId`、`recordSeq`、`prevHash`、`recordHash`/认证标签、`timestampUtc`、`recordType`、`schemaVersion` |
| 意图 Intent | `CommandId`、`DeviceId`、`LinkId`、驱动 ID/版本、`CommandType`、`CommandClass`（Critical/Normal/Stop）、`PayloadVersion`、`PayloadLength`、`PayloadHash`、序列化 payload 或受保护引用（敏感值不落明文）、`PrincipalId`、`SessionId`、`LeaseId`、`FencingToken`（epoch/instanceId/leaseSequence）、分配到的 `CommandSequence`（关键命令）、`RuntimeInstanceId`、`deadlineUtc`、`createdAtUtc` |
| 分发/回执 | 尝试次数（发送尝试恒为 1）、分发时间、`TriggerSequence`、回执原文/摘要、`ExecutionStatus`、`ExecutionResult`、`ExecutionTimestamp`、观察到的 `LastConsumedSequence`、平台收到回执时间 |
| 终态/Resolution | `WriteOutcome`（Confirmed/Failed/Rejected/Unknown）、错误码/说明；后续 Resolution 的 actor、方式（PLC 回执/读回/人工）、证据引用、时间、备注 |
| 安全 | 授权方式/角色、二次确认/双人复核记录、强占/租约审计关联、操作设备来源（Client/IPC/系统主体） |

- `CommandId` 全局唯一；不复用已发出/已登记的命令 ID。敏感参数（密码、令牌）只存 secret reference/哈希，不写明文台账/回执。
- 回执/结果记录必须保留引用关联：`CommandId`、`CommandSequence`、`PayloadHash` 三者用于确认 PLC 回执对应本地意图；只有序号匹配不足以确认。
- 台账追加是顺序化、单写者；重放时可按顺序重建命令状态投影；投影数据库不是权威。

### 2.3 读回与写回执的边界

- 普通点写的 `Confirmed` 必须有真实设备返回成功或可验证的一致读回；读回值一致不能证明脉冲/复位等瞬时动作的执行。
- 关键命令的 `Confirmed` 必须来自 PLC 执行回执协议（3 节）或经授权的人工 Resolution；**不得以普通读回代替执行回执**。
- 写点在超时/断线时即便底层调用最终返回，Host 已按自身绝对 deadline 失效，结论仍是 `WriteOutcome.Unknown`（见 DeviceRpc 截止规则）。
- 驱动/DriverHost 不重试写；任何重试必须由 Runtime 在得到用户明确的新命令/新 `CommandId` 后发起。不得复用旧 `CommandId`/旧 `CommandSequence`。

---

## 3. PLC 命令握手协议（关键命令）

### 3.1 前提

- 只有支持握手能力的设备/驱动才可执行关键命令；驱动 manifest 必须声明 `ExecutionHandshake` 能力、所需 mailbox 配置、支持的 CommandType/PayloadVersion、槽位长度、地址/符号映射和限制。
- 握手不是平台单方面“发一个序号”就成立：**PLC 程序必须实现对应的参数区/触发区/回执区/掉电保持区逻辑并通过测试**。没有 PLC 端实现的命令只能是 `NeedsManualConfirmation`，不得声称幂等或自动确认成功。
- 一条链路/一个设备的 mailbox 物理布局由设备配置/驱动约定；逻辑字段与规则见下。布局变更视为配置/协议版本变更，必须重新验收。

### 3.2 Mailbox 逻辑字段

以下字段由平台与 PLC 程序共享（具体数据类型/偏移/字节序由驱动文档固化）：

| 字段 | 用途 | 持久性/位置 |
|---|---|---|
| `HandshakeVersion` | 握手协议版本 | PLC 配置区；平台校验兼容 |
| `PlcProgramIdentity` / `ProgramVersion` | 识别 PLC 程序及版本；程序下载/重置导致不匹配时阻断写 | PLC 配置区；与设备配置绑定 |
| `CommandId` | 128 位平台命令标识，用于关联本地意图与回执 | 参数区；回执区也存（或存其哈希，由驱动约定但必须可验证匹配） |
| `Sequence` | 本命令分配的单设备单调序号 | 参数区 |
| `CommandType` | 命令类型码 | 参数区 |
| `PayloadVersion` | 参数结构版本 | 参数区 |
| `PayloadLength` | 参数字节长度（上限由 manifest 声明） | 参数区 |
| `PayloadHash` | 参数完整性校验（SHA-256；覆盖范围/规范化规则由驱动约定并提供测试向量） | 参数区 |
| `Payload` | 命令参数数据 | 参数区 |
| `TriggerSequence` | **最终触发写入的序号**；等于本命令 Sequence 才可触发 | 独立触发区；平台最后写，不能与参数批量合并 |
| `LastConsumedSequence` | PLC 已处理的最高序号（包含最后一条回执对应的处理；单调更新） | PLC 掉电保持区 |
| `InProgressSequence` | PLC 正在执行/中断的序号（0/无效表示空闲） | PLC 掉电保持区 |
| `ExecutedSequence` | 当前回执对应的已处理序号（成功/失败/拒绝均写；仅凭它不等于动作成功） | 回执区；PLC 最后写，作为回执有效标记 |
| `ExecutionStatus` | 处理状态：`Idle`、`InProgress`、`Completed`、`Failed`、`RejectedValidation`、`RejectedUnavailable`、`DuplicateIgnored`、`InterruptedUnknown`（允许按驱动增加业务子码，但不得改变这些语义） | 回执区 |
| `ExecutionResult` | 业务结果码/数据（类型由 CommandType 规定） | 回执区 |
| `ExecutionTimestamp` | PLC 记录的执行时间（时区/时钟质量按设备能力；不可信时由平台接收时间补充） | 回执区 |
| `HandshakeFault` | 序号区/程序/协议校验失败、需要人工重新建立的标志 | PLC 配置/状态区 |

- `ExecutedSequence`、回执字段、`CommandId`/`PayloadHash` 与 `ExecutionStatus` 必须由 PLC 按顺序写入，**最后写 `ExecutedSequence` 作为回执提交标记**；平台只有在这些字段匹配且状态为终态时才确认。
- 回执区容量有限时只保留最近一条；**早于当前回执的历史结果可能已不可读**，所以平台必须按第 4 节处理缺口，不能假定“没看到回执=没执行”。
- `Payload` 的具体限制/编码、`PayloadHash` 的规范化输入（字节序、包含字段、填充/长度前缀、是否包含 CommandId 等）必须在驱动契约中有唯一定义与测试向量；不同驱动可有不同 mailbox 布局，但不得改变本节语义。

### 3.3 写入顺序（参数先写，序号最后触发）

```text
1. 读取握手头：HandshakeVersion / ProgramVersion / HandshakeFault /
   LastConsumedSequence / InProgressSequence / 当前 TriggerSequence / 回执。
2. 校验握手可用（版本/程序身份/fault）；选定新 CommandSequence
   S = max(本地已分配最高序号, PLC.LastConsumedSequence) + 1；不得复用旧号。
3. 若设备已有未闭环关键命令/未确认回执 → 停止，不覆盖 mailbox。
4. 写入参数区：CommandId、Sequence=S、CommandType、PayloadVersion、
   PayloadLength、PayloadHash、Payload。TriggerSequence 仍保持不被写为 S。
5. 读回参数区并重算/校验长度与 PayloadHash；不匹配 → 不写触发，记 RejectedBeforeSend。
6. 最后单独写 TriggerSequence=S（唯一触发动作）；不能与参数写在同一批量请求。
7. 等待回执（受 Host 绝对 deadline）：PLC 校验参数后按其协议处理；
   平台读回执并核对 ExecutedSequence=S、CommandId/PayloadHash、ExecutionStatus/Result。
8. 追加 Outcome/回执到台账；无论成功/失败/未知，不再自动发送同 CommandId/Sequence。
```

- 参数区必须在触发前完全写好并验证。**任何参数修改都必须在 TriggerSequence 写入之前完成；之后直到终态/恢复前不得再改同一 mailbox。**
- PLC 程序侧在新一轮扫描中只有看到 `TriggerSequence == Sequence` 且 `TriggerSequence > LastConsumedSequence`、无 `InProgressSequence`、无 `HandshakeFault`、程序身份/协议版本正确、hash/长度/版本/类型校验通过时，才把序号推进/放入执行流程；执行前先写入 `InProgressSequence=S`（掉电保持），完成后写回执字段并以 `ExecutedSequence=S` 作为最后提交，更新 `LastConsumedSequence`、清除 `InProgressSequence`（顺序须由 PLC 程序实现并验证；中断的处理见下）。
- **重复/旧/乱序触发**：
  - `TriggerSequence == LastConsumedSequence`（重放同序号）：PLC **绝不再次执行**；只返回已有回执/重复应答（若回执仍可读）。
  - `TriggerSequence < LastConsumedSequence`：忽略并返回明确旧序号/无动作回执（不改变结果）。
  - `TriggerSequence > LastConsumedSequence` 但无效（hash/长度/版本/CommandType 不支持等）：不执行动作，写 `ExecutionStatus=RejectedValidation`、`ExecutedSequence=TriggerSequence`，并推进 `LastConsumedSequence`（表示该序号已被处理；平台必须用新序号重试）。
  - 允许序号跳号（例如本地分配后未触发/取消）**只作为已处理的缺口记录**，但平台新号必须大于 PLC `LastConsumedSequence`；绝不允许旧序号重新变为有效。
- 平台在写入触发序号后，即使最终超时/断线/崩溃，**不重写 TriggerSequence、不重发同序号**。

### 3.4 PLC 重启、掉电与程序重置

- PLC 程序启动时读取掉电保持区：
  - 若 `InProgressSequence != 0`：说明上次掉电/重启发生在执行中；PLC 写回 `ExecutionStatus=InterruptedUnknown`、`ExecutedSequence=InProgressSequence`（或由驱动定义的等价中断回执），**不重新执行该序号**；平台将其映射/保留为 Unknown/待确认。物理动作是否部分发生无法仅凭 PLC 状态确定时，必须人工确认。
  - 若 `HandshakeFault`/序号区损坏/掉电保持丢失/程序身份不匹配：PLC 不接收任何新触发；平台阻断所有关键命令并把该设备标为需要维护/人工重新建立可信握手。
  - 正常重启后 `LastConsumedSequence` 和三区（参数/触发/回执）必须保持可解释；平台恢复时以 PLC 的 `LastConsumedSequence`/回执为准（4 节）。
- PLC 程序下载/运行模式切换/复位：握手程序身份/版本变化或 `HandshakeFault` 置位 → 平台必须先比对 `PlcProgramIdentity/ProgramVersion` 与设备配置；不匹配则阻断关键写，必须走带审计的重新调试/清零/建立流程，不能自动把序号归零继续写。
- PLC 程序实现必须保证“先持久化已处理状态/在途标记，再执行有副作用的物理动作，最后写回执”，并针对掉电插入点测试；无法保证的执行顺序不得声明为关键命令握手。
- `HandshakeFault` 的人工复位必须记录：谁、何时、设备、原因、原 `LastConsumedSequence`/回执、复位后基线；清零后首个序号从明确的已知状态开始，并保留之前的未知命令 Resolution 记录。

### 3.5 驱动、RPC 与权限边界

- `DriverHost` 只按来自 Runtime 的已授权 `CommandId`/`Sequence`/payload 执行 mailbox 写入/读回；它不分配 `CommandSequence`、不决定幂等/重试、不写台账、不判断租约/权限（由 Runtime 完成）。
- `Driver.Sdk` 的握手适配接口至少提供：`ReadHandshakeHeader`、`WriteCommandPayload`（不触发）、`ReadbackPayloadHash`、`WriteTriggerSequence`、`ReadReceipt`、`ReportHandshakeFault` 等逻辑操作（具体命名由实现冻结）；全部异步、可取消、受 deadline 和进程终止兜底。
- `Contracts.Devices`/`DeviceRpc` 携带 `CommandId`、`CommandSequence`、`PayloadVersion/Hash`、触发/回执选项；`ExecutionStatus`/`ExecutionResult`/`ExecutionTimestamp` 是 PLC 回执字段，平台结果统一映射为 `WriteOutcome`（命名遵守 Device Runtime SDK 设计 5.6）。
- 租约/权限在 `IntentRecorded` 前校验，并在真实发送前的 dispatch gate 再校验（《租约、fencing 与审计完整性》）；触发写入一旦被 dispatch gate 放行，租约在之后失效不把已进入设备的协议动作“撤回”，但新的写入会按租约/写门禁规则阻断。
- **停止类命令**：免控制租约（但仍需独立权限、身份校验、预写台账/审计）；若其为关键命令，同样受握手/序号/回执/单邮箱约束。设备能力可提供独立高优先级停止通道时，其具体 mailbox/地址按驱动约定，不得与在途关键命令共用同一参数区而不说明并发保护。

---

## 4. 恢复、对账与序号基线

### 4.1 恢复原则

恢复时“本地台账无法证明全部已发生动作”，因此：

1. **设备写默认阻断**（尤其关键命令）；先进行只读握手头/回执对账，再允许新的写路径。
2. **PLC 的掉电保持序号/回执是已处理序号的设备端权威**；本地台账/备份不是设备端权威。本地台账是平台意图、授权、发送与结果的审计权威。
3. **先读后分配**：任何新命令序号必须先从 PLC 读回 `LastConsumedSequence`/回执/握手健康状态；新序号 `S = max(本地已分配最高序号, PLC.LastConsumedSequence) + 1`。本地备份旧/丢失时不得回退；PLC 序号缺失/损坏时不得自动归零。
4. 不能把“本地没有回执”当成“PLC 没执行”；不能用普通读回替代关键命令执行回执；不能用重试修复 Unknown。

### 4.2 恢复时读取的字段

- PLC：`HandshakeVersion`、`PlcProgramIdentity/ProgramVersion`、`HandshakeFault`、`LastConsumedSequence`、`InProgressSequence`、当前 `TriggerSequence`、当前回执（`ExecutedSequence`、`CommandId`、`PayloadHash`、`ExecutionStatus`、`ExecutionResult`、`ExecutionTimestamp`）。
- 本地：命令台账/审计中的意图、已分配序号、是否存在终态/Resolution、上次成功对账的已知最高序号、备份/恢复点、以及受损/缺口检测结果。

### 4.3 对账算法（逻辑）

```text
A. 读取并验证 PLC 握手头/程序身份/协议版本/掉电保持状态。
   若 HandshakeFault/身份不匹配/状态不可信：
     → 阻断该设备所有关键写（普通写也按设备策略阻断），告警，转人工维护。
B. 处理本地未闭环命令（Intent 存在但无终态）：
   1) 回执匹配该 CommandId/Sequence/PayloadHash：
      Completed → Confirmed；Failed → Failed；Rejected... → Rejected；
      InterruptedUnknown/InProgress → Unknown/待确认（必要时等待可读终态）。
   2) 回执不可匹配，但 PLC 状态完整且 S > LastConsumedSequence、TriggerSequence != S、
      无 InProgressSequence：可判定该序号未被处理；按“未发送/未执行”记录 `Rejected`（原因码 `NotSentAfterRecovery`；保留证据与操作记录）。
      （仅当握手头可信、程序身份/版本正确且无故障时允许；否则 Unknown。）
   3) 其余情况（TriggerSequence==S 未处理、InProgress、LastConsumed>=S 但无回执、
      回执被后续覆盖、序号缺口、PLC 状态不可读）：全部保持 Unknown/待确认，禁止自动重发。
C. 检测本地台账与 PLC 的序号差：
   - PLC.LastConsumedSequence > 本地最高已确认/已知意图覆盖范围：说明存在本地记录缺失/备份旧——
     把缺口区间标为“已处理但本地无意图/结果证据”，阻断关键写并要求人工核对现场/回执/审计；
   - 本地最高已分配序号 > PLC.LastConsumedSequence：可能已有未触发/未执行的旧意图；
     仍使用更高的新号，不回退/不重放旧号。
D. 只有对账完成（所有相关 Unknown 已 Resolution 或按策略明确接受风险并留下审计）才解除写阻断；
   新关键命令序号 = max(本地已分配高水位, PLC.LastConsumedSequence) + 1，先落盘再发送。
```

- 具体现场人工 Resolution 必须记录操作者、角色、所选结论（确认执行/确认未执行/接受风险）、证据、时间和审批（如需要）；`Unknown` 原记录不可覆盖。
- 任何缺口/异常不能通过“重建索引/清空邮箱/重装驱动”静默清除；必须走带审计的维护程序。

### 4.4 失败/恢复对照表

| 失败点/场景 | PLC 设备侧状态 | 平台结论与恢复 |
|---|---|---|
| Intent 落盘前崩溃 | 未收到任何字节 | 未发送；无设备副作用；命令按请求策略返回/丢弃，可重新发起新 CommandId（仍需授权） |
| Intent 已落盘、参数写入前崩溃 | TriggerSequence 未变，LastConsumed<S | 台账恢复 Unknown；按 4.3 读握手头确认未处理后追加 `Rejected`（原因码 `NotSentAfterRecovery`）；不能仅凭内存 |
| 参数写完、触发前崩溃/读回失败 | Trigger 未写或未为 S | 不写触发；平台在启动恢复中验证 PLC 参数 hash/Trigger 状态；确认未触发后 `Rejected`（原因码 `NotSentAfterRecovery`）；若为参数校验失败则 `Rejected`（校验错误），否则 Unknown；修复重试必须新 CommandId/Sequence |
| 写入触发后、PLC 未处理 | Trigger==S、LastConsumed<S、无回执 | Unknown；如 Trigger 仍在队列内，等/查恢复；无可靠证据前不判定失败；不得重写触发 |
| PLC 已执行但回执/平台记录前掉电 | InProgress 或回执已写/已中断 | 读取回执：Completed→Confirmed；InProgress→等待/超时 Unknown；InterruptedUnknown→Unknown 并人工确认；绝不重发同序号 |
| 平台拿回执前崩溃/备份恢复 | 回执/LastConsumed 已达 S | 从 PLC 回执举证，追加 Resolution 确认；本地旧备份不覆盖 PLC 序号 |
| 重复/旧 TriggerSequence | 等于或小于 LastConsumed | PLC 不重复执行；平台读回执确认既有结果；旧触发不能复活 |
| PLC 程序重置/掉电保持丢失/序号区损坏 | HandshakeFault/身份不匹配/序号不可读 | 阻断关键写及按策略阻断普通写；人工按 3.4 重建握手；不得用本地备份序号继续 |
| 本地磁盘丢失且最后备份较旧 | PLC 保留最后序号/回执 | 缺口（备份后到故障前已处理序号）标为无本地证据 Unknown；阻断新写/人工核对；用 PLC 序号为下界，新号高于两者 |
| 审计写入失败/磁盘满 | 未发送触发 | 预写台账失败 → 拒绝发送；保留原有数据不留半条记录，告警；不允许弱化审计 |

### 4.5 RPO / RTO 基线（与架构目标一致）

| 场景 | 目标 |
|---|---|
| 进程崩溃或掉电但磁盘完好 | 所有已 `IntentRecorded`/已记结果并成功 fsync 的台账记录 **RPO=0**；未终态命令恢复 Unknown |
| 本地磁盘损坏/丢失 | 按本地日志镜像/增量备份恢复点，默认目标 **RPO ≤15 分钟**（同步镜像可降低，必须按部署实测）；PLC 序号/回执与备份缺口对账后才能继续写 |
| 服务进程恢复 | Windows 服务/运行时自动重启并恢复只读 API p95≤15 秒；受影响设备的关键写必须等对账完成后恢复，目标 p95≤15 分钟（不含人工确认） |
| 整机/磁盘重建 | 默认目标 **RTO ≤4 小时**，必须通过恢复演练；恢复步骤先恢复基础环境/密钥/台账，再读 PLC 序号对账，最后才接受写 |

这些是验收目标，不是对任意硬件的统一保证；测试必须覆盖恢复流程和时长。

---

## 5. 可测试性、驱动与互操作约束

### 5.1 驱动/PLC 握手契约测试

`ForgeLine.Tests.Contracts` / 集成测试必须包含可复用的握手测试套件，使用 Simulator PLC（或真实 PLC 的测试程序）覆盖：

- 正常顺序：参数写→hash 读回→最后写 TriggerSequence→回执 Completed→Confirmed；验证触发写入是最后一次变更且未与参数同批。
- 参数 hash/长度/版本/CommandType 错误：不执行，回执 RejectedValidation；平台映射 Rejected/Failed，不重试同序号。
- 重复 TriggerSequence、旧序号、乱序序号、跳号：不重复执行，旧触发被忽略，新号可继续（按规则）。
- 每个失败注入点：发送前/参数写完/触发写后/PLC 执行中/回执写前/回执写后/平台结果记录前崩溃或超时；恢复对账结果符合 4.4。
- PLC 重启、掉电插入点、程序下载/序号区损坏/HandshakeFault：不重置、不自动继续；正确阻断/人工流程；中断回执不重做。
- 平台重启、本地台账截断/损坏/旧备份：读 PLC 序号/回执后正确处理缺口，不回退序号、不自动重发。
- 服务/Worker 被终止、IPC deadline 迟到响应、读写超时：结果保持 Unknown/待确认；不重写 TriggerSequence。
- 审计/磁盘写失败：Intent 未落盘→未发送；结果记录失败→写阻断并恢复。
- 授权/租约失效（由租约设计提供测试夹具）：Intent 前拒绝、queued 未发前拒绝；已进入发送的按 dispatch gate 语义处理，新写被阻断。

### 5.2 与租约/审计/DriverHost 的交界

- 命令层的 `IntentRecorded`/Dispatch gate 与租约校验、审计台账是一个事务边界上的协作；具体 fencing/审计实现见《租约、fencing 与审计完整性》。
- `DriverHost` 只实现 mailbox 读写/触发/回执读取；不解释台账状态机、不重试、不生成序号。驱动 manifest 必须声明握手能力与命令类型/参数版本；不支持的设备走 `NeedsManualConfirmation`，不得走“读回即成功”。
- **不兼容旧命令**：若某命令类型/参数版本未在 PLC 程序/驱动中实现，直接拒绝；不得用旧版本的 payload 语义重放。
- **批量命令**：按项拆为明确命令（各自 CommandId/结果）或由设备驱动的批量能力明确声明多项结果/握手边界；部分成功逐项记录，不允许一个“成功”覆盖部分失败。

### 5.3 明确不在本协议内

- 具体 S7/Modbus/OPC UA 帧格式、PLC DB/寄存器地址和厂商编程细节（由驱动/设备配置固化并做现场验收）。
- 具体命令类型语义（启动/停止/复位/脉冲宽度等）由设备类型/配置定义；平台只强制通用安全、握手和审计规则。
- 非关键普通点写的自动读回确认属于驱动/设备能力；它不能替代关键命令握手。
- 底层传输库的内部重传（如 TCP）与业务命令重试是不同层；驱动必须声明并在测试中证明重传不会导致同一业务命令被执行多次；若无法保证，必须通过握手或不允许自动重传。

---

## 6. 实现前必须确认的事项

1. 每种需要握手的设备/命令类型、PLC mailbox 布局、`PayloadHash` 规范化输入与测试向量由具体驱动/PLC 程序设计并现场验收；本协议不绑定具体地址。
2. `HandshakeFault` 的维护清零/重新建立握手流程必须由设备维护规程定义并测试；平台不能提供“一键忽略”绕过。
3. 对没有条件实现 PLC 握手的旧设备，是否允许关键命令仅人工确认、哪些命令禁止自动执行，必须在部署配置/开发评审中显式声明；不得默认降级为“读回成功”。
4. 失败注入与掉电插入点的覆盖、恢复 RPO/RTO 实测结果必须纳入实现验收；未通过这些测试前，不能声明关键写路径可用。
