# ForgeLine 核心技术契约设计 01

## Device Runtime 与 Device Capability SDK

| 文档信息 | 内容 |
|---|---|
| 文档性质 | 技术设计草案，供详细设计与实现评审 |
| 日期 | 2026-12-23 |
| 范围 | 逻辑层到 .NET 程序集/进程的映射；Runtime、Driver Host 与驱动 SDK 的边界契约；驱动工作进程与 IPC |
| 不在本文范围 | PLC 命令握手与台账对账协议、租约/fencing 持久化协议、事件可靠性与快照订阅完整语义、Module SDK 完整规范 |

## 0. 结论先行

这份技术设计回答一个具体问题：**逻辑分层怎样落成实际程序集、进程和可验证契约，而不只是概念图？**

核心决策：

1. **生产环境始终分离三个进程类型**：`Client.Host`（WPF 客户端）、`Runtime.Host`（设备运行时 Windows 服务）、`Runtime.DriverHost`（设备驱动工作进程）。
2. **设备驱动只进入 `Runtime.DriverHost`**。`Runtime.Host` 不引用任何具体驱动工程，不直接 `new`、不反射扫描、不通过接口直接调用本进程内的驱动对象。Runtime 与驱动之间统一通过 `ForgeLine.Contracts.DeviceRpc` 的序列化 RPC 契约通信。
3. **一个 DriverHost 实例只承载一条物理链路**（及其上的设备会话）。一个设备可以绑定多条链路，因此在多个 DriverHost 实例中各有一个 `SessionKey`；它由 Runtime 的 `DeviceSupervisor` 聚合为一个逻辑设备。
4. **每个进程只有一个组合根**：`Client.Host`、`Runtime.Host`、每个 `Runtime.DriverHost` 分别装配自己的依赖。不存在 Client → Driver、Domain → Driver 的项目引用。
5. **契约按消费边界拆分，不设万能 Shared**：`Contracts.Core` 放通用值对象；`Contracts.Devices` 放能力描述符和 DTO；`Driver.Sdk` 放驱动实现接口；`Contracts.DeviceRpc` 放驱动 IPC；`Contracts.Client` 放客户端查询/命令 API；`Contracts.Modules` 放模块贡献契约。契约工程不包含实现、数据库、UI 或运行时领域实体。
6. **设备工作进程不是跨进程直接调用驱动接口**：SDK 在 DriverHost 内把 RPC 消息适配到驱动能力接口；跨进程只传可序列化的 envelope、DTO、稳定错误码、超时与版本号，不传对象引用、异常、委托或 `CancellationToken`。
7. 本文用 `Runtime.Host`/`DriverHost` 的进程边界统一承载“可取消的受信驱动”和“不可取消/原生 SDK 驱动”两类驱动；前者仍可作为同一 RPC 路径下受信任的托管实现，不再保留从 Runtime.Host 进程内直接调用驱动的默认路径。后续若要以性能为目标引入进程内驱动优化，必须另立技术决策并通过测量证明。

> 说明：本文的 C# 签名为契约示意，重点确定边界和语义，不表示已经实现的编译接口。具体序列化生成器、传输库和命名可在实现时按版本治理规则微调，但不得改变文中的依赖方向与失败语义。

---

## 1. 三个视图：逻辑层、程序集、进程

### 1.1 逻辑职责

- **Client**：窗口/页面/交互、只读快照显示、用户命令入口、客户端只读缓存、UI 设计系统。
- **Runtime Application**：设备监督、采集调度、设备连接状态、快照、命令发送编排、查询响应；只依赖抽象端口和契约。
- **Domain**：设备、链路、会话、质量、状态机等的领域语义与策略。
- **Runtime Infrastructure**：IPC 传输、配置、持久化、日志、时钟等端口实现。
- **DriverHost**：承载某条物理链路的驱动会话，执行实际协议调用；设备工作进程是它的隔离边界。
- **Driver SDK / Contracts**：`Driver.Sdk` 定义驱动实现所需的接口与辅助；`Contracts.*` 定义元数据/DTO、序列化消息、错误模型、版本协商和契约测试的公共边界。
- **Driver implementations**：Siemens、Modbus、扫码器、视觉等协议/厂商适配。

### 1.2 逻辑层到程序集、进程的映射

| 逻辑职责 | 程序集 | 运行进程 | 组合根 |
|---|---|---|---|
| 客户端表现、Shell、客户端 IPC 适配 | `ForgeLine.Client.Host`、`ForgeLine.Client.UI`、`ForgeLine.Modules.*`、`ForgeLine.Contracts.Client/Modules` | Client 进程 | `ForgeLine.Client.Host` |
| 运行时领域模型与策略 | `ForgeLine.Runtime.Domain`、`ForgeLine.Contracts.Core` | Runtime Host 服务进程 | — |
| 运行时用例、监督、调度、快照 | `ForgeLine.Runtime.Application`、`ForgeLine.Contracts.Core/Devices/Client` | Runtime Host 服务进程 | `ForgeLine.Runtime.Host` |
| 运行时基础设施/端口实现 | `ForgeLine.Runtime.Infrastructure` | Runtime Host 服务进程 | `ForgeLine.Runtime.Host` |
| 驱动工作进程宿主 | `ForgeLine.Runtime.DriverHost`、`ForgeLine.Driver.Sdk`、`ForgeLine.Contracts.DeviceRpc` | 每物理链路一个 DriverHost 进程 | `ForgeLine.Runtime.DriverHost` |
| 具体协议驱动 | `ForgeLine.Driver.Siemens`、`ForgeLine.Driver.Modbus`、未来设备驱动 | 由 DriverHost 承载 | DriverHost 内置/扩展包显式绑定 |
| 跨进程接口 | `ForgeLine.Contracts.DeviceRpc`（Runtime↔DriverHost）、`ForgeLine.Contracts.Client`（Client↔Runtime） | 被两端引用；本身不执行 | — |

```text
┌──────────────────────────── Client 进程 ───────────────────────────┐
│ ForgeLine.Client.Host（WPF exe / Shell / IPC 客户端 / 组合根）       │
│ ForgeLine.Client.UI（设计系统/控件）  ForgeLine.Modules.*（页面）     │
│ Contracts.Client / Contracts.Modules / Contracts.Core               │
└──────────────────────────────┬──────────────────────────────────────┘
                               │ Contracts.Client（受保护本地 IPC / 远程 API）
                               ▼
┌──────────────────── Runtime.Host 服务进程（Windows Service）─────────┐
│ Runtime.Host：组合根、服务生命周期、IPC 服务端、Worker 启动/监督      │
│ Runtime.Application：DeviceSupervisor、调度器、快照、命令编排         │
│ Runtime.Domain：设备/链路/会话/质量/状态机                            │
│ Runtime.Infrastructure：DriverHost RPC 网关、存储、日志、配置、时钟   │
│ Contracts.Core / Contracts.Devices / Contracts.DeviceRpc / Client    │
└──────────────┬──────────────────────────────────────┬───────────────┘
               │ Contracts.DeviceRpc（每链路命名管道） │ Contracts.DeviceRpc
               ▼                                      ▼
┌──── DriverHost 进程（Link A）────┐        ┌──── DriverHost 进程（Link B）────┐
│ DriverHost + Driver.Sdk          │        │ DriverHost + Driver.Sdk          │
│ 具体驱动包（如 Siemens / Modbus  │        │ 具体驱动包（如扫码/视觉驱动）    │
│ / Scanner 等，只进入本进程）     │        │                                  │
│ LinkArbiter / SessionHost        │        │ LinkArbiter / SessionHost        │
└──────────────────────────────────┘        └──────────────────────────────────┘
```

**关键规则：**

- `Runtime.Host` 不引用 `ForgeLine.Driver.*`，也不需要 `ForgeLine.Driver.Sdk`。它只知道 `Contracts.DeviceRpc` 和 `Contracts.Devices` 中的能力描述/DTO，并用 Infrastructure 中的 RPC 客户端打开工作进程通道。
- 每个 `DriverHost` 只引用 `Contracts.DeviceRpc`、`Contracts.Devices`、`Driver.Sdk` 和需要的内置/扩展驱动；**不引用 Runtime.Application / Runtime.Domain / Runtime.Infrastructure / Client / UI / 数据库**。它有自己的组合根和工作进程生命周期。
- `Runtime.Domain` 不引用具体驱动或 `Contracts.DeviceRpc`；它只操作领域概念和端口接口。
- `Client.Host` 不引用 Runtime 或 Driver 程序集；它只通过 `Contracts.Client` 的 RPC 代理获得只读查询结果和提交用户意图。
- 具体驱动的协议库依赖完全落在驱动程序集内；其它项目不能感知。

### 1.3 组合根与装配规则

| 组合根 | 负责注册/装配 | 绝不能装配 |
|---|---|---|
| `ForgeLine.Client.Host` | Shell、页面模块、Client.UI、`Contracts.Client` 的 RPC 客户端代理、客户端只读缓存 | Runtime 实现、Driver、DriverHost、数据库实现 |
| `ForgeLine.Runtime.Host` | Runtime.Application/Domain、Infrastructure 端口实现、WorkerLauncher、Runtime IPC 服务端、调度器 | 任何具体 Driver、Driver.Sdk、DriverHost 项目引用 |
| `ForgeLine.Runtime.DriverHost` | Driver.Sdk 适配层、`LinkArbiter`、`SessionHost`、指定物理链路的驱动实例/扩展包加载器 | Runtime.Domain/Application、Client、UI、数据库 |

- `Runtime.Host` 通过 **可执行文件路径 + 受保护 IPC** 启动 `Runtime.DriverHost`，不是通过项目引用实例化它的类型。
- 驱动注册是显式的：安装/配置决定启用的驱动清单和版本；DriverHost 在启动握手时校验清单；不扫描未授权 DLL，不隐式注册全局驱动。
- 目录和名称是目标形态；首次实现只创建当前契约与测试真正需要的程序集，不提前创建空壳模块/集成/共享项目。

---

## 2. 目标 .NET 项目结构与程序集依赖矩阵

### 2.1 目标目录树

```text
ForgeLine.slnx
├── src/
│   ├── Client/
│   │   ├── ForgeLine.Client.Host          WPF 可执行文件：Shell、UI 组合、客户端 IPC 适配
│   │   └── ForgeLine.Client.UI            WPF 类库：设计系统、控件、转换器、主题资源
│   ├── Runtime/
│   │   ├── ForgeLine.Runtime.Host          Windows Service 可执行文件：运行时组合根与 IPC 服务端
│   │   ├── ForgeLine.Runtime.Domain         领域模型、设备/链路/会话/质量/状态机策略
│   │   ├── ForgeLine.Runtime.Application    用例、监督编排、调度、快照、命令编排
│   │   ├── ForgeLine.Runtime.Infrastructure 端口实现：IPC 网关、配置、存储、日志、时钟
│   │   └── ForgeLine.Runtime.DriverHost      设备工作进程可执行文件（每个物理链路一个实例）
│   ├── Contracts/
│   │   ├── ForgeLine.Contracts.Core          结果/错误、质量、时间戳、ID、通用值对象
│   │   ├── ForgeLine.Contracts.Devices       设备/链路/能力描述符、读取/写入/事件/配置 DTO（无驱动接口实现）
│   │   ├── ForgeLine.Contracts.DeviceRpc     Runtime↔DriverHost 的可序列化 RPC 消息与错误码
│   │   ├── ForgeLine.Contracts.Client        Client↔Runtime 的查询/命令/事件 DTO 与 API 契约
│   │   └── ForgeLine.Contracts.Modules       模块清单、导航/页面/设置等贡献契约
│   ├── Drivers/
│   │   ├── ForgeLine.Driver.Sdk              驱动开发者 SDK：驱动能力接口、辅助、验证与 RPC 适配
│   │   ├── ForgeLine.Driver.Siemens          S7-1500/1200 系列驱动（协议库只在这里）
│   │   ├── ForgeLine.Driver.Modbus            Modbus TCP/RTU 驱动（含串口链路能力）
│   │   └── ForgeLine.Driver.Simulator         测试/演示驱动；不得进入生产组合
│   ├── Modules/
│   │   ├── ForgeLine.Modules.Overview        概览/工作台
│   │   └── ForgeLine.Modules.DeviceCenter    设备配置与诊断
│   └── (后续按需) ForgeLine.Driver.*、ForgeLine.Modules.*、集成/中心服务契约与宿主
└── tests/
    ├── ForgeLine.Tests.Unit
    ├── ForgeLine.Tests.Contracts             驱动能力契约测试套件
    ├── ForgeLine.Tests.Integration           真实 IPC、Host + DriverHost + Simulator 测试
    ├── ForgeLine.Tests.Architecture           程序集依赖/命名空间边界自动断言
    ├── ForgeLine.Tests.UI                     主题、控件与可访问性测试
    └── ForgeLine.Tests.Hardware              真机/硬件在环验收工具（按需）
```

说明：

- **不创建泛化的 `ForgeLine.Shared`**。通用值对象放在 `Contracts.Core`；层内私有类型留在本层，不能用“共享”程序集绕过依赖规则。
- `Contracts.Integration`、用户会话采集代理、中心服务相关项目属于后续能力，不在本期项目表里预留空项目。出现真实边界时再新增，且必须先给出消费者、版本和依赖矩阵。
- `Driver.Simulator` 只用于测试/演示；生产部署配置不得启用，宿主须以“显式清单 + 非生产标记”拒绝它进入正式组合。

### 2.2 程序集依赖矩阵

“允许引用”只列**直接**项目引用或外部包类别；运行时传递引用仍受相同方向约束。禁止项包含对该列项目的任何直接引用。

| 程序集（产出） | 允许引用 | 明确禁止 |
|---|---|---|
| `Contracts.Core` | 仅 BCL | 其它 `ForgeLine.*` 项目、UI、DI、数据库、协议库 |
| `Contracts.Devices` | `Contracts.Core` | Runtime.*、Client.*、Drivers.*、Driver.Sdk、UI、WPF、Prism、MediatR、数据库、协议库 |
| `Contracts.DeviceRpc` | `Contracts.Core`、`Contracts.Devices` | Runtime.*、Client.*、Drivers.*、DriverHost、UI、数据库 |
| `Contracts.Client` | `Contracts.Core` | Contracts.Devices、Runtime.*、Drivers.*、Client.Host、Modules.*、UI、Prism、MediatR |
| `Contracts.Modules` | `Contracts.Core`、`Contracts.Client` | Runtime.*、Drivers.*、Client.Host、Client.UI、Prism/WPF 控件实现 |
| `Driver.Sdk` | `Contracts.Core`、`Contracts.Devices`、`Contracts.DeviceRpc`、BCL | Runtime.*、Client.*、具体 Drivers.*、DriverHost、UI、数据库、日志宿主 |
| `Runtime.Domain` | `Contracts.Core`、BCL | Runtime.Application/Infrastructure/Host、Contracts.Devices/DeviceRpc/Client、Driver.Sdk、Drivers.*、Client.*、UI、Prism、WPF、数据库、协议库 |
| `Runtime.Application` | `Runtime.Domain`、`Contracts.Core`、`Contracts.Devices`、`Contracts.Client`、BCL；可用的消息/策略库（如 MediatR/Polly） | Runtime.Infrastructure/Host、DriverHost、Driver.Sdk、具体 Drivers.*、Client.*、UI、WPF、数据库驱动、协议库 |
| `Runtime.Infrastructure` | `Runtime.Application`、`Runtime.Domain`、`Contracts.Core/Devices/DeviceRpc/Client`、BCL、日志/存储/IPC 实现库 | Client.*、Modules.*、Driver.Sdk、具体 Drivers.*、DriverHost、UI、WPF、Prism |
| `Runtime.Host` | `Runtime.Application`、`Runtime.Infrastructure`、`Runtime.Domain`、`Contracts.Core/Devices/Client`、BCL、DI/日志宿主 | 具体 Drivers.*、Driver.Sdk、`Runtime.DriverHost` 项目引用、Client.*、Modules.*、UI、WPF |
| `Runtime.DriverHost` | `Contracts.Core/Devices/DeviceRpc`、`Driver.Sdk`、具体 Drivers.*（只在此组合）、BCL、DI/日志宿主 | Runtime.Application/Domain/Infrastructure/Host、Client.*、Modules.*、UI、WPF、数据库 |
| `Driver.Siemens` | `Contracts.Devices`、`Driver.Sdk`、S7 协议库（私有实现依赖） | Runtime.*、Client.*、Modules.*、DriverHost、其他 `Driver.*`、UI、数据库、日志/配置宿主 |
| `Driver.Modbus` / 其它驱动 | `Contracts.Devices`、`Driver.Sdk`、对应协议库（私有实现依赖） | 同上 |
| `Driver.Simulator` | 同驱动允许项 | 同上；不得被生产组合引用 |
| `Client.UI` | WPF、WPF-UI、BCL | Prism、MediatR、Contracts.*、Runtime.*、Drivers.*、Client.Host、Modules.* |
| `Client.Host` | `Client.UI`、`Contracts.Core/Client/Modules`、模块程序集（显式注册）、BCL、WPF、客户端 UI/DI 库 | Runtime.*、Drivers.*、Driver.Sdk、Runtime.Infrastructure、数据库/协议库 |
| `Modules.*` | `Client.UI`、`Contracts.Core/Client/Modules`、BCL、WPF/WPF-UI、Prism | Client.Host、Client.UI 之外的客户端内部程序集、Runtime.*、Drivers.*、Driver.Sdk、其它模块 |
| 测试项目 | 被测程序集 + 测试框架；`Tests.Architecture` 可反射检查引用 | 测试类型进入生产程序集；测试项目被生产项目引用 |

### 2.3 契约程序集的边界与防膨胀规则

1. **一个契约工程代表一个明确边界/消费者组**，不是一个类一个工程。`Contracts.Client` 只定义 Client↔Runtime 的 RPC API；`Contracts.DeviceRpc` 只定义 Runtime↔DriverHost 的 RPC；`Contracts.Devices` 只定义能力描述符和 DTO；`Driver.Sdk` 才定义驱动实现的能力接口与辅助类型。Runtime.Application 不引用 `Driver.Sdk`，驱动对象不会进入 Runtime 进程。
2. **契约中不出现领域实体或实现类型**：没有 `DeviceEntity`、`RuntimeService`、`DbContext`、`Window`、驱动实现类、`CancellationToken`、异常类型、委托或反射句柄跨进程出现；DTO 是只读记录和稳定错误码。
3. **DTO 跨进程版本化**：使用明确的 `schemaVersion`/协议主次版本和稳定字段名；同一主版本内只做增量兼容扩展；移除/语义变更走新主版本或新消息。未知可选字段必须可忽略，未知必需版本必须拒绝。
4. **Contracts.Client 与 Contracts.Devices 不共享领域 DTO**：客户端只看见 `Contracts.Client` 的只读查询模型和命令意图，不依赖驱动能力描述/DTO；Runtime.Application 负责把领域/能力结果映射为客户端查询模型。
5. **驱动能力描述与驱动实现分离**：`Contracts.Devices` 定义能力描述符与 DTO；`Driver.Sdk` 定义驱动实现接口、校验辅助、RPC 适配和契约测试支持；具体实现只在驱动程序集，不把 Runtime 规则搬进 SDK。
6. 新增/修改契约必须同时提供：消费者列表、兼容性判断、迁移计划、契约/序列化测试。没有消费者的“预留契约”不进入程序集。

### 2.4 自动化边界守卫

`ForgeLine.Tests.Architecture` 在 CI 中断言：

- 项目引用（直接和传递闭合）满足上表，特别禁止：`Runtime.Host`/`Runtime.Application` → `Drivers.*`、`Client.*` → `Runtime.*`/`Drivers.*`、`Drivers.*` → `Runtime.*`/`Client.*`、`Contracts.*` → 实现工程。
- 命名空间/类型扫描：`Runtime.Domain` 不出现 WPF/Prism/数据库/协议库类型；`Contracts.*` 不含实现类型；驱动不引用 Runtime 或 Client 程序集。
- `Runtime.Host` 的发布输出不得包含具体驱动 DLL；`Runtime.DriverHost` 的发布输出不得包含 Runtime.Application/Domain 实现（除共享 DTO 契约）。
- 新增项目/包需显式更新依赖矩阵并通过架构测试，不允许绕过。

---

## 3. Runtime 内部组件与调用链

### 3.1 Runtime 组件职责

| 组件（概念名） | 所在程序集/进程 | 职责 |
|---|---|---|
| `DeviceSupervisor` | Runtime.Application / Runtime.Host | 每设备生命周期监督：期望状态、创建/关闭会话、汇总多链路设备状态、重连退避、告警/诊断事件 |
| `LinkSupervisor` | Runtime.Application / Runtime.Host | 每物理链路的 Worker 生命周期：启动、握手、健康、重启、隔离；不执行协议读写 |
| `AcquisitionScheduler` | Runtime.Application / Runtime.Host | 按周期、优先级、总预算与每链路预算调度逻辑点读；产出读取请求/批次 |
| `SnapshotService` | Runtime.Application / Runtime.Host | 保存权威实时快照（值、质量、源/接收时间戳、来源）；按客户端订阅节流投影 |
| `CommandDispatch` | Runtime.Application / Runtime.Host | 校验授权/租约/台账前置条件后将命令交给 DriverHost；维护命令与结果/未知的关联（完整协议另立设计） |
| `DriverGateway` | Runtime.Infrastructure / Runtime.Host | `Contracts.DeviceRpc` 客户端：发请求、匹配响应、timeout/health、worker 事件流到 Application 端口 |
| `DriverHost` | DriverHost 进程 | 每链路只承载一个 Worker：接收受保护的 Runtime RPC；运行 `LinkArbiter`、`SessionHost`、驱动包适配层；无 Runtime 领域策略 |
| `LinkArbiter` | Driver.Sdk / DriverHost | 单物理链路事务串行、队列、帧间隔、超时、请求合并与背压；同链路的设备会话共享它 |
| `SessionHost` | Driver.Sdk / DriverHost | 一个 `(Device, Link)` 会话的驱动能力对象适配与生命周期；不保存全局设备权威状态 |
| `Driver` 实现 | ForgeLine.Driver.* / DriverHost | 协议/厂商适配：地址解析、批量/类型限制、异常→契约错误、取消/超时边界 |

**职责边界：**

- `DeviceSupervisor`/`AcquisitionScheduler` 决定“何时、对哪个逻辑点请求什么”；`LinkArbiter` 决定“同一物理链路上请求如何串行/合并/限流并实际发出”。调度器和仲裁器都执行预算，且只有一个权威：**总线/链路帧级时序以 DriverHost 的 LinkArbiter 为最终执行者**；Runtime 的超限配置在提交前被拒或降级，不把可靠性建立在“节点总预算”上。
- `SnapshotService` 只接受来自 Device Runtime/DriverHost 的有效结果；DriverHost 不直接写快照、告警、命令台账或审计。
- 读/写命令的状态权威：设备连接/会话状态见设备监督器，命令结果见 CommandDispatch（其台账协议见后续详细设计）；DriverHost 只报告每次事务的结果和错误。
- **本轮核心不变式**：Runtime.Application 只依赖 `Contracts.Devices` 的抽象描述/请求结果以及自身端口；不依赖 DriverHost 进程内的驱动对象；Runtime.Host 不引用具体驱动。

### 3.2 读路径的调用链（示意）

```text
AcquisitionScheduler（Runtime.Host）
  → DeviceGateway / DriverGateway（RPC Client，Contracts.DeviceRpc）
     → named pipe + 版本协商后的请求 {operation, linkId, sessionId, requestId, deadlineMs, payload}
        → DriverHost: SessionHost → LinkArbiter → 驱动 IPointAccess
           → 物理链路 → 设备
        ← ReadReply {status, samples[quality, sourceTime, receivedTime, errorCode], ...}
  ← SnapshotService：以原子方式更新权威快照，必要时触发变化订阅/告警评估
  ← Client 只读查询/订阅投影
```

- 每个请求有 `requestId` 与绝对截止时间（由 Runtime 按本机单调时钟计算成 `timeoutMs` 传过 IPC；DriverHost 用自己的单调时钟从接收开始倒计时，避免跨机器墙钟差异）。
- **同一链路上的所有设备**的请求在 DriverHost 的 LinkArbiter 排队；同一设备的会话内请求按设备会话串行；单个从站超时在可取消驱动中只影响该设备；不可取消驱动被终止时同链路设备共享故障域并显式陈旧（见第 4 节）。
- 超过截止时间或 Worker 无响应：该次读标记失败/超时；链路健康降级；Worker 按重启策略重建。写请求在相同情形下返回“未知/待确认”，不得重发。

### 3.3 写/命令路径的边界（完整协议另立详细设计）

`CommandDispatch` 在调用 `DriverGateway` 前完成授权、控制权租约、命令台账等前置条件；DriverHost 只接收带有已校验标识的写/命令请求，返回协议执行结果（成功/失败/超时+未知）。**DriverHost 不做权限判定、不写审计台账、不决定幂等/重试；它必须遵守 Runtime 下发的单次发送/截止时间契约。**

- 普通点写由 `IPointAccess.Write` 完成并由 Runtime 根据结果生成命令终态。
- 关键命令需由后续《命令安全与 PLC 握手协议》详细设计定义命令序号、参数区/触发区、执行回执和恢复对账；本篇只定义承载这些字段的通用 `CommandExecution` 能力和 RPC 消息边界（见第 5、6 节）。
- 驱动实现不得为了“保证成功”自行重试写；任何重试/恢复都必须由 Runtime 命令层在明确语义下授权。协议栈/传输层内部的重传与业务命令幂等是不同层，驱动必须声明其行为，不得隐藏。

---

## 4. Driver Host、物理链路与设备模型

### 4.1 Device ↔ Link 是多对多，DriverHost 按物理链路隔离

```text
Runtime.DeviceSupervisor
 ├─ Device A（PLC）
 │    └─ SessionKey(A, Link RS485-1) ──► DriverHost[Link RS485-1]（同链路还可有 Device B）
 ├─ Device B（Modbus 从站）
 │    └─ SessionKey(B, Link RS485-1) ──► 同一 DriverHost[Link RS485-1]
 └─ Device C（视觉）
      ├─ SessionKey(C, Link TCP-Control) ──► DriverHost[Link TCP-Control]
      └─ SessionKey(C, Link TCP-Image)   ──► DriverHost[Link TCP-Image]
```

- `LinkId` 标识一条**物理/传输链路**（RS-485 串口总线、TCP 连接资源、串口点对点等）；`DeviceId` 标识逻辑设备；`SessionKey = (LinkId, DeviceId)` 标识该设备在该链路上的协议会话/端点。
- 一条链路可关联多个设备（如 RS-485 Modbus RTU 多从站）；一个设备可以绑定多个链路（例如视觉：TCP 控制通道、独立图像通道、串口辅助控制）。设备与链路为多对多，使用显式的 `DeviceLinkBinding` 声明。
- **一个 DriverHost 进程只承载一条 `LinkId` 的全部设备会话**；不同链路不共享工作进程。多链路设备的每个会话由各自链路的 DriverHost 承载，由 Runtime 的 `DeviceSupervisor` 聚合并判断各能力的可用性。
- 某链路 Worker 失败/被终止只使该链路关联会话失效：该链路上的所有设备对应能力置为不可用/陈旧；拥有其它链路的设备可继续以剩余能力运行，并标记对应能力降级；不具备任何所需能力时该设备整体变为 Offline/Degraded（依据能力元数据 `required` 标记）。此项必须出现在设备诊断与告警中。

### 4.2 Worker 生命周期与重启

`DriverHost` 是独立 exe（Windows 服务可以由 Runtime.Host 以受保护方式启动子进程；在阶段实现中要确保子进程随服务停止而回收并可由服务监督器重建）。生命周期：

```text
Disabled
  │ enable
  ▼
Launching ──► Handshaking ──► Ready ──► Active（有会话/请求）
  ▲                │              │            │
  │                │ 失败         │ stop/health│ crash/timeout
  │                ▼              ▼            ▼
  └────────── RestartBackoff ◄── Draining ◄── Unhealthy
                     │
                     ├── 超过重启预算 ──► Quarantined（需人工/诊断恢复）
                     └── 关闭 ─────────► Stopped
```

- **启动握手**（经受保护命名管道，由 Runtime.Host 发起）：交换 RPC 协议主/次版本范围、Worker 实例 ID、`LinkId`、Runtime 实例 ID、驱动清单（ID、版本、能力、限制、manifest hash）、所需配置 schema 版本、进程资源限制。版本不兼容/清单不匹配 → 拒绝启动并告警，不退回到隐式旧协议。
- **就绪**：Worker 完成 `hello`、`link.open` 后为 Ready；Runtime 才能发送 `session.open`/读取。Worker 返回自己的 link session/fencing（不同的 Worker 实例 ID 用于拒绝旧 Worker 的迟到响应）。
- **健康**：Runtime 每默认 1 s 向 Worker 发心跳/health 检查，Worker 也应报告事件循环/最后事务时间；连续 3 次无有效响应或超过 IPC 期限 → 判定 Link/Worker 不健康，标记关联设备会话为陈旧，触发重启与告警。心跳参数是**默认参数**，可按设备和链路配置，不影响 5 秒 PLC 看门狗（那是独立层级）。
- **崩溃/卡死**：Runtime 立即把该链路关联会话的在途读标为失败/超时；在途写/命令按合同转为“未知/待确认”，绝不自动重放。随后按退避重启 Worker（默认起始 1 s、指数上限 30 s、带抖动；默认 5 次/10 分钟后进入 Quarantined，参数可按驱动配置并记录在诊断中）。Quarantined 不自动无限重启，需有权限的维护操作/配置变更解除。
- **优雅停止**：Worker 进入 Draining，不再接收新请求，等待不超过配置的停止期限（默认 5 s）；到期强制终止进程树。Runtime 关闭时同样先停新工作、取消/等待、结束 Worker。服务关闭期间所有未闭环写恢复为未知/待确认。
- **资源治理**：每个 Worker 作为独立 Windows Job Object 的子进程树运行，Job Object 负责进程数限制（默认 1 个主进程 + 不额外派生，需原生辅助进程的驱动配置例外）、内存硬限（默认 1 GiB，可按驱动 profile 配）、CPU 优先级/配额与 Job 关闭即杀；超限被终止并按 Worker 故障处理与告警。默认值属于可配置参数，按驱动 profile 与容量测试校准，不把默认值当架构不变量。

### 4.3 设备、链路与会话状态机（概念）

不要用单个 `Connected` 布尔值同时表示三种不同状态：

| 维度 | 状态 | 说明 |
|---|---|---|
| **Admin / 期望状态** | Enabled / Disabled | 配置或操作员希望的设备/链路是否启用；禁用不发新请求并可优雅关闭 |
| **Worker 状态** | Launching、Handshaking、Ready、Active、Draining、RestartBackoff、Quarantined、Stopped | 仅由 Runtime.LinkSupervisor 管理；表示工作进程生命周期 |
| **链路状态** | Disabled、Opening、Ready、Busy、Backoff、Faulted、Closing | 由链路仲裁器/链路监督器管理；链路级故障影响该链路所有会话 |
| **设备会话状态** | Connecting、Online、Degraded、Offline、Backoff、Faulted | 每个 `(Device, Link)` 会话；Online/Degraded 由事务结果与健康判定 |
| **设备总体状态** | Online、Degraded、Offline、Faulted | 由 DeviceSupervisor 按能力 required/optional 聚合所有 Session；不把某一链路状态直接等同设备状态 |
| **数据质量** | Good、Bad、Stale、Uncertain/Unknown、NotAvailable | 每个点的数据质量；连接失效时相关点立即变为 Bad/Stale，恢复读取并成功后恢复 Good |

- 状态迁移必须产生结构化事件/日志并可查询当前快照；不得只改变一个布尔量或只在 UI 层维护状态。
- 每个状态转换都定义：触发条件、超时、可取消性、是否影响在途读/写、是否使数据陈旧、是否触发告警/重连。详细迁移表在第 3 阶段实现前补全为测试用例；本文固定这些维度与归属。

### 4.4 链路仲裁、批量与预算

- **链路仲裁是每个物理链路的唯一事务入口**：LinkArbiter 依据请求的 `priority`（例如命令/控制写 > 告警相关读 > 常规周期读 > 背景诊断）、截止时间、设备配额和超时/重试预算排队；队列有界，满时明确背压/拒绝，不无界增长。
- **协议事务 ≠ 逻辑点读**：调度器提交逻辑点/批次请求（可能被驱动合并为一次 Modbus 读寄存器或 S7 批量读）。LinkArbiter/驱动必须报告实际事务数、事务时长和是否被拆包；Runtime 的节点预算用于逻辑点请求配额，DriverHost 的链路预算用于物理事务/链路时长，两者独立核算。
- **分配规则**：请求的截止时间必须真实；过期请求在发送前丢弃并标记超时；不能靠放宽超时维持看起来的吞吐。连续失败的设备必须进入设备级退避，不得占满链路；链路级故障才重置链路状态并在恢复后统一重连。
- **高频点/普通点**：默认调度优先级按「控制写/安全相关请求 > 高优先级采集 > 普通周期采集 > 诊断」划分，但必须在链路预算内设防饿死配额；周期点不能声明抢占控制写的无限优先级。具体权重/默认参数在实现前用配置和容量测试确定，并写入配置说明。

### 4.5 设备读取/写入能力与状态的一致性

- 读返回 `PointReadResult`：每个点的值、质量、源时间戳、接收时间戳、错误（若有）与诊断上下文；不支持的数据类型、地址越界等返回稳定错误码，不能返回未初始化值。
- 写返回明确的 `WriteOutcome`（Accepted/Confirmed/Failed/Unknown/Rejected 等）及逐项结果；批量写部分成功必须逐项表达。驱动不得自动重试写。
- 设备事件/扫码结果带会话来源、序列/时间戳、质量及必要元数据；事件持久化/至少一次语义不在本篇完全定义，但 DriverHost 必须提供可识别的序号/游标并明确是否可能丢失/重复，供后续事件契约承接。
- 实时快照、连接状态、设备配置定义等**权威所有者**的边界：连接/会话与实时快照归 Runtime；设备/链路/点定义归配置/资产模块（Runtime 缓存只读副本）；命令执行状态归 Runtime 命令层；审计/台账归 Runtime 安全/命令模块；历史归档归历史模块。DriverHost 仅拥有链路/会话的运行时局部状态和驱动资源，不回写全局数据。

---

## 5. Device Capability SDK 契约（驱动侧）

### 5.1 驱动清单（Manifest）

每个驱动包提供不可变的 manifest（与实现程序集分离、可签名校验），至少包含：

| 字段 | 作用 |
|---|---|
| `DriverId` / `DisplayName` | 稳定 ID 与显示名 |
| `DriverVersion` / `MinimumRuntimeVersion` / `MaximumRuntimeVersion` | 版本与兼容边界 |
| `RpcProtocolVersionRange` | 支持的 DeviceRpc 主/次版本 |
| `SupportedLinkKinds` / `SupportedDeviceKinds` | 可绑定物理链路类型与设备类别（如串口/TCP、PLC/扫码/视觉） |
| `Capabilities` | 每类设备可提供的 PointAccess / EventSource / CommandExecution / ConfigurationSchema / Diagnostics 等能力及限制 |
| `ConfigurationSchemaRef` / `SchemaVersion` | 驱动专属配置 schema 引用与版本 |
| `ResourceProfile` | 建议的工作进程资源上限、是否允许进程内（首期不允许默认直连）等 |
| `ManifestHash` / 签名 | 完整性/来源校验（不是隔离） |

Manifest 在 Runtime 配置/扩展管理中被审核；DriverHost 启动时传给 Runtime 进行版本/能力协商。**不在 manifest 中声明未实现的能力；能力描述与运行行为不一致是契约测试失败。**

### 5.2 驱动能力接口（位于 `Driver.Sdk`，示意）

以下接口属于 `ForgeLine.Driver.Sdk` 并引用 `Contracts.Devices` 的 DTO，在 DriverHost 进程内由具体驱动实现；`Runtime.Application` 不引用 `Driver.Sdk`，Runtime 只通过 `Contracts.DeviceRpc` 网关调用，不直接持有这些对象。

```csharp
public interface IDeviceDriverFactory
{
    DriverManifest Manifest { get; }
    ValueTask<IDeviceSession> CreateSessionAsync(
        DeviceSessionContext context, CancellationToken cancellationToken);
}

public interface IDeviceSession : IAsyncDisposable
{
    SessionKey Key { get; }
    LinkId LinkId { get; }
    DeviceId DeviceId { get; }
    CapabilitySet Capabilities { get; }
    ValueTask ConnectAsync(CancellationToken cancellationToken);
    ValueTask DisconnectAsync(CancellationToken cancellationToken);

    // Optional capability interfaces (obtained from the session):
    IPointAccess? PointAccess { get; }
    IEventSource? EventSource { get; }
    ICommandExecution? CommandExecution { get; }
    IDeviceConfiguration? Configuration { get; }
    IDiagnostics? Diagnostics { get; }
}

public interface IPointAccess
{
    ValueTask<PointReadResult> ReadAsync(PointReadRequest request, CancellationToken cancellationToken);
    ValueTask<PointWriteResult> WriteAsync(PointWriteRequest request, CancellationToken cancellationToken);
}

public interface IEventSource
{
    IAsyncEnumerable<DeviceEvent> ReadEventsAsync(
        EventSubscription subscription, CancellationToken cancellationToken);
}

public interface ICommandExecution
{
    ValueTask<CommandExecutionResult> ExecuteAsync(
        DeviceCommandRequest request, CancellationToken cancellationToken);
}

public interface IDeviceConfiguration
{
    DeviceConfigurationSchema GetSchema(ConfigurationScope scope);
    ValidationResult Validate(ConfigurationDocument document);
}

public interface IDiagnostics
{
    ValueTask<DeviceDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken);
}
```

约束：

- `Capabilities` 与实际非空接口必须匹配；Runtime 不调用能力未声明的接口。`ConfigurationSchema` 描述由驱动提供，DeviceCenter 通过通用控件渲染或驱动提供的受信 UI 贡献呈现；不在 UI 里硬编码某协议字段。
- 能力方法不接受 `UI`/回调/跨层对象；`PointReadRequest`、`CommandRequest`、`EventSubscription` 等均为 `Contracts.Devices` DTO；所有方法是异步且接受取消令牌。
- 驱动会话只拥有该 `(Device, Link)` 的资源；驱动不得在静态字段/全局单例中保存设备状态。多个会话（同设备多链路）由 Runtime 聚合，驱动负责每个会话的协议能力。
- 驱动实现必须在 `DisposeAsync`/`DisconnectAsync` 释放链路/端口资源；DriverHost 负责进程终止时回收。

### 5.3 DTO 与错误模型（最低要求）

- `DeviceId`、`LinkId`、`SessionKey`：强类型值对象；不把 `DeviceName`/IP 当 ID。
- `Quality`：稳定枚举/位标志，至少区分 Good、Bad、Stale、Uncertain/Unknown、NotAvailable；具体细分类由领域定义，驱动必须映射而非自造字符串。
- `Timestamp`：优先源时间（`DateTimeOffset` + 是否可用/来源质量）；接收时间由 Runtime/DriverHost 各自测量并保留。
- **结果模型**：所有能力返回显式结果对象，不通过异常传递正常协议失败。错误至少分为：`InvalidConfiguration`、`UnsupportedCapability`、`InvalidAddressOrType`、`NotConnected`、`Timeout`、`Cancelled`、`ProtocolRejected`、`AccessDenied`、`DeviceFault`、`DriverFault`、`UnknownOutcome`（仅写/命令相关）；每项标明是否可重试（读）及是否进入人工确认（写）。
- 驱动抛出的未处理异常必须被 SDK 隔离并映射为 `DriverFault`/协议错误；不能在 Worker 主循环中崩溃整个进程而不产生诊断（注册定时器/心跳/日志）。

### 5.4 配置 Schema 与诊断

- 每个配置范围（Link/Device）有 `schemaVersion`、JSON schema（或等价的强类型 schema 描述）、默认值、字段校验/可空/敏感项标记、迁移策略。Runtime 在保存/启用前校验；无效配置返回字段路径错误，不进入运行时配置。
- 配置中密码/令牌/证书等敏感项只存引用/秘密提供者句柄，不出现在日志、诊断或普通数据库列。
- `IDiagnostics.GetDiagnosticsAsync` 返回可序列化健康摘要、最后错误、连接/事务统计、固件/设备信息、限制与版本；不得要求 UI 线程，不得阻塞超过 RPC deadline。

### 5.5 驱动契约测试（必须可复用）

`ForgeLine.Tests.Contracts` 提供与具体协议无关的测试套件，每个驱动必须通过（或对不适用能力给出声明）：

- 清单与能力一致性、配置 schema 生成与校验；
- 生命周期：Initialize/Connect/Ready/Disconnect/Dispose、重复调用与取消；
- 正常读/写/批量/类型边界、错误分类与不支持能力；
- 超时/取消：返回期限内的取消、旧调用不得与下一次调用重叠（无法满足 → 必须隔离 Worker，测试模拟 kill 后恢复）；
- 写不自动重试：超时/断线不产生第二次发送；批量部分成功逐项结果；
- 事件订阅取消、回压与游标/序号语义；
- 诊断/健康报告与配置校验；并发限制和链路预算超限的拒绝/背压；
- `DriverFault` 隔离、Worker 心跳丢失、进程终止后的重新握手与陈旧质量。

---

## 6. DeviceRpc：Runtime 与 DriverHost 的 IPC 契约

### 6.1 传输与消息

- **首期传输**：Windows 命名管道（ACL 仅允许 Runtime 服务账户/需要的受信账户、管理员；管道名每次 Worker 启动唯一），双向全双工；消息为带长度前缀的 UTF-8 JSON envelope（camelCase、字符串枚举、稳定 `$type`/`kind` discriminator），使用源生成序列化器。JSON 负责控制/消息面；若测量证明高频批量数据需要二进制，可在 `negotiated encoding` 中增加 MessagePack/Protobuf 等，但不得改变第 6.2 的语义和版本规则。
- **不直接 RPC 驱动接口**：`IDeviceDriverFactory`/`IDeviceSession`/`IPointAccess` 等类型不跨进程出现；`ForgeLine.Driver.Sdk` 在 DriverHost 内把它们适配到下面的 wire operations，Runtime.Infrastructure 提供对应客户端。
- **消息 envelope 至少包含**：
  - `protocolMajor` / `protocolMinor`（握手后固定；不兼容直接终止）
  - `method`（或 kind）与 `messageType`（request/reply/event）
  - `requestId`（关联请求/响应，worker 重启后不复用旧请求 ID）
  - `deadlineRemainingMs`（发送方根据本机单调时钟计算，接收方从收到起计）
  - `payload`（方法特定 DTO，显式 `schemaVersion`）
  - 结果：`status` + `error`（稳定错误码、可读说明、可重试标志、是否 UnknownOutcome）；成功 payload。
- 不序列化 .NET 异常/堆栈作为正常协议；不传 `CancellationToken`、委托、`Stream`、对象引用、数据库连接。需要流式时使用显式 server-streaming 帧/事件游标。

### 6.2 必须定义的操作（逻辑操作集）

| 操作 | 方向 | 最小输入/输出 | 约束 |
|---|---|---|---|
| `hello` / `hello.ack` | Host→Worker / 返回 | protocol 版本范围、runtimeVersion、workerInstanceId、linkId、driver manifest hash | 不兼容/清单不匹配 → 拒绝；协商结果不可静默回退 |
| `link.open` / `link.close` | Host→Worker | 链路配置 DTO（敏感值用引用）、schemaVersion；返回 LinkSessionId/限额/驱动版本 | 一个 Worker 只打开一个 Link；配置无效返回字段错误，不进入 Active |
| `session.open` / `session.close` | Host→Worker | deviceId、LinkSessionId、协议地址/设备配置 ref；返回 SessionId + capability descriptors | 同链路多设备独立 Session；会话能力必须与 manifest 匹配 |
| `point.read` | Host→Worker | SessionId、点引用/批量请求、priority、deadline；返回逐点结果/错误/时间戳/质量 | 只调用已声明能力；批量拆分与实际事务数可诊断 |
| `point.write` | Host→Worker | SessionId、写项/值/类型、commandContextID、deadline；返回逐项 WriteOutcome（含 Unknown） | Runtime 已校验授权/台账/租约；Worker 不重试；超时不得变成成功 |
| `command.execute` | Host→Worker | SessionId、CommandType、payloadVersion、payload、commandId、deadline；返回执行结果/回执引用（完整握手协议另立） | 不假设所有设备都支持；不可声明能力却实现了一半 |
| `events.subscribe` / `events.unsubscribe` | Host→Worker（流） | SessionId、订阅过滤、游标；返回有序号的 EventBatch；Host→Worker 可发送 ack | 事件序号/重复/丢失语义必须显式声明；队列有界 |
| `diagnostics.get` | Host→Worker | SessionId/LinkId；返回健康、版本、限制、最后错误、统计 | 不得阻塞/耗时超过 deadline，必要时快速返回加后台计算 |
| `health.heartbeat` | 双向/单向 | Worker 实例 ID、最后处理消息序号、队列/内存摘要（或 Host 主动 ping） | 连续 3 次超时/无响应 → Worker/链路 unhealthy；按第 4 节处理 |
| `shutdown` / `shutdown.ack` | Host→Worker | deadline、原因；Worker 进入 Draining 并在期限内回复/退出 | 超期由 Host 终止进程树；Host 不等待无限 |

所有请求/响应都必须带 `requestId` 并严格匹配；收到未知 `requestId`/旧实例 ID 的迟到响应要丢弃并计数。请求处理不得超过 deadline 后才发送“成功”响应。

### 6.3 版本协商与兼容

- RPC 协议使用大版本/次版本：Worker 只能在主机支持的 `[minimum, maximum]` 范围内启动；主版本不一致直接拒绝，不做“尽力解释”。
- 次版本内只增可选字段和可选能力；接收方忽略未知可选字段；发送方不得假定对方支持未协商能力。
- 驱动 `DriverVersion`/manifest 与 Runtime 配置的 `MinimumRuntimeVersion`/`MaximumRuntimeVersion` 在 `hello` 校验；任何不匹配须在 Worker 激活前被拒绝并生成诊断日志。
- Worker 重启生成新的 `workerInstanceId`；旧 Worker 的所有挂起请求以 `WorkerGone` 结束，旧迟到响应不得被接受为新请求结果。

### 6.4 超时、取消与故障语义

- Host 的 `DriverGateway` 在发送前设置 `deadlineRemainingMs`（含上限/默认值由操作类型/配置决定）；Worker 必须尊重 deadline，在读取/写前检查取消/超时。
- Host 发送 `cancel(requestId)` 是协作式尝试；不能把“已经发了 cancel”当作旧调用已结束。Host 必须按 deadline 独立失效该请求；对会改变设备状态的写/命令，失效结果是 `UnknownOutcome`，不得重发。
- 如果 Worker 在 deadline 后仍未回复/未确认取消/未处理心跳：Broker 记录 Worker/Link 不健康，终止其进程树；该链路所有会话数据陈旧，在途读失败，在途写/命令未知。重启后重新握手并重建所有链路会话，旧 Worker 的事件/响应全部作废。
- Worker 内部驱动调用必须能响应 `CancellationToken` 或保证在 deadline 内返回；否则按契约测试不通过，必须隔离（本架构默认所有驱动都在 DriverHost，隔离终止可执行）。**DriverHost 的进程终止是硬超时兜底，而非可选“建议”。**

### 6.5 IPC 安全与权限

- 命名管道 ACL 只允许 Runtime 服务账户（和部署定义的受信管理组）访问；DriverHost 以专用低权限服务账户/令牌运行，不启用交互桌面，不继承 Runtime 的全部文件/网络权限；DriverHost 只获得其链路所需的设备访问（串口/TCP 目的地址/目录）与自己的配置/日志目录。
- Runtime 对 Worker 做进程身份验证（Worker 安装路径/哈希、命名管道访问控制、启动令牌/一次性 nonce）；不接受其它本机进程冒充 Worker。Worker 不显示 UI；需要用户会话输入的设备走独立受信用户会话采集代理的受保护 IPC 契约（不在本 IPC 中直接授予桌面权限）。
- IPC 中的配置/命令受权限与审计保护；敏感配置通过秘密引用传递，不进入明文日志或异常信息。

---

## 7. 数据所有权与状态权威（与 Runtime 边界相关）

| 数据/状态 | 权威所有者 | 物理位置/说明 |
|---|---|---|
| 物理链路、会话、连接状态 | Runtime.Domain（由 DriverHost 报告） | Runtime.Host 内存/状态存储；DriverHost 只有会话局部状态，不持久化全局快照 |
| 实时快照（值、质量、时间戳） | Runtime（SnapshotService） | 内存权威；DriverHost 只回传事务结果，不拥有业务快照 |
| 设备/链路/点定义与配置 | 配置/资产模块 | 版本化配置；Runtime 读取只读投影/缓存，编辑走配置用例与契约；不在 DriverHost 内维护 |
| 驱动会话局部队列/事务状态 | DriverHost | 仅该 Worker 生命周期内；重启后重建；不跨进程共享 |
| 命令执行状态/结果关联 | Runtime.CommandDispatch | 命令台账/命令协议的权威（详细设计另立）；DriverHost 只报告事务结果 |
| 审计/命令台账 | Runtime 安全/审计模块（本地可靠台账） | 发送前落盘；中心集中审计是副本，不是唯一权威；细节见后续安全设计 |
| 报警规则/报警实例/确认 | 报警模块 | 不在 DriverHost；Runtime 订阅快照/事件后评估 |
| 历史归档/质量结果归档 | 历史/质量模块（可选） | DriverHost 不直接写数据库 |
| 驱动 manifest/配置 schema/诊断 | Driver 包 + Runtime 配置/扩展管理 | 清单签名校验；能力/限制以 manifest 与握手协商为准 |

- Client 只持有**只读投影/缓存**，不是任何设备/连接/命令状态的权威；重连后必须重新获取权威查询结果。客户端不能直接修改 Runtime 存储。
- 报警规则、报警实例、历史等可能在 Runtime 内部模块或外部分布式模块中实现；无论进程位置如何，数据所有者只通过契约提供给其它模块，禁止其它模块访问其存储表。**同一状态的权威副本只有一个。**

---

## 8. 验证方式与实施前检查

### 8.1 本篇契约对应的验收测试（在实现前/实现中必须建立）

| 测试类别 | 必须证明 |
|---|---|
| 程序集边界测试（Architecture） | 第 2.2 矩阵所有禁止引用为 0；Runtime.Host 发布目录没有具体驱动 DLL；Runtime.DriverHost 输出没有 Runtime.Application/Domain 实现；Contracts.* 没有 UI/实现依赖 |
| 驱动契约测试（Contracts） | 清单/能力一致、配置 schema 校验、点读/写/批量/错误类型、取消/超时、写不重试、事件订阅/取消/背压、诊断结果；所有驱动运行同一套套件 |
| IPC 契约测试（Contracts/Integration） | envelope 校验、版本协商（相同/兼容/不兼容）、超时/取消/错误码不泄异常、陈旧 requestId 丢弃、Worker 重启后新实例 ID、死 Worker 检测 |
| 进程生命周期测试（Integration） | 启动/握手/Active/优雅停止；超时/卡死→终止进程树→重启；重启预算耗尽→Quarantined；心跳丢失→链路陈旧→恢复；在途写→Unknown（不重发） |
| 资源治理测试 | Job Object 内存/进程数限额生效；超限被终止并报告；资源失败不拖垮其它链路/进程 |
| 依赖方向与配置校验 | 配置 schema 拒绝非法字段和敏感明文；错误字段路径可定位；Runtime 不加载驱动程序集也能启动并报告 DriverHost 不可用 |
| 手工/真机测试（后续） | 真实 PLC/扫码/串口硬件的行为、时序、错误和限制；无硬件时 Simulator 只证明契约，不冒充真机 |

### 8.2 进入实现前需要补充的详细设计

| 优先 | 详细设计 | 必须补齐的内容 |
|---|---|---|
| P0 | 《命令安全与 PLC 握手协议》 | CommandId/Sequence、PayloadHash、TriggerSequence、ExecutedSequence、ExecutionStatus/Result/Timestamp；参数区/触发区并发保护；重复/PLC 重启/区损坏处理；台账状态机、恢复对账、RPO/RTO |
| P0 | 《租约、fencing 与审计完整性》 | RuntimeEpoch + LeaseSequence 的持久化与恢复、命令发送前校验、旧 Worker/旧令牌迟到处理、审计威胁模型与防篡改/中心锚定、ACL/TPM/外部副本的边界 |
| P1 | 《Client–Runtime API、事件可靠性与快照订阅》 | RPC/流式订阅、快照版本号/增量/重放、实时状态/业务事件/命令结果三类交付语义、去重/幂等/顺序/背压、数据所有权 |
| P1 | 《Module SDK 与扩展生命周期》 | 模块 manifest、UI/导航贡献、依赖/版本/重启生效、受信 UI 与隔离扩展的边界、配置 schema 编辑器契约 |
| P2 | 《资源配置、现场与部署》 | Worker/Driver profile、串口/设备参数、Windows 服务账号/ACL、备份恢复演练脚本、容量/耐久测试 |

---

## 9. 待评审确认的契约冲突点

1. **是否接受“所有生产设备驱动只在 DriverHost 进程中执行，Runtime.Host 不引用具体驱动程序集”作为最终基线？** 这消除了“受信可取消驱动在 Runtime 进程内直连”的第二条路径，代价是统一 IPC 成本。
2. **是否接受“一个 DriverHost 实例只承载一条物理链路”？** 多链路设备由 Runtime 的 DeviceSupervisor 以多个 Session 聚合；需要在驱动能力描述里声明 `DeviceLinkBinding` 与 required/optional 能力。
3. **契约程序集是否按本文五个边界拆分？** 尤其是 `Contracts.Client` 不引用 `Contracts.Devices`，通过 Runtime.Application 映射；如果希望减少 DTO 复制，需要明确接受跨边界 DTO 共享的版本/所有权代价。
4. **是否同意“目标项目结构只创建实际边界所需项目、不创建通用 Shared、不提前创建未来驱动/模块壳项目”的原则？**
5. **Worker 默认参数/资源配额是否由驱动 profile 管理，并在阶段实现中测量校准？** 文中给出的 1 s 心跳、3 次超时、5 次/10 分钟重启预算、1 GiB 内存硬限是默认基线，不是不可变架构常量。
6. **是否把《命令安全与 PLC 握手协议》和《租约、fencing 与审计完整性》作为接下来优先的两份技术设计？** 本设计只定了边界：DriverHost 只接受已校验的命令意图并返回执行结果；不拥有权限、租约、台账、幂等策略。
