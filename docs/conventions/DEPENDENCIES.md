# 项目依赖边界

> 状态：M0-07b 后的实际边界（2026-12-22）。目标规则以根 [AGENTS.md](../../AGENTS.md) 和 [ADR-0001](../adr/0001-repository-and-modularity.md) 为准；本文件记录已建立的依赖图与检查方式。

ADR-0006 的 M0-06 实现已全部完成并接线：用户偏好 JSON 存储/原子写入在 Infrastructure，首屏偏好应用与保存由 Desktop Host 负责（见 [PREFERENCES.md](PREFERENCES.md)）。

## 1. 当前项目图

```text
ForgeLine.Desktop  (WPF WinExe，唯一组合根)
  ├─ ProjectReference ── ForgeLine.UI   (WPF 类库)
  ├─ ProjectReference ── ForgeLine.Infrastructure (基础配置/日志/异常边界；M0-06c 接线)
  ├─ PackageReference ── Prism.DryIoc 8.1.97
  ├─ PackageReference ── MediatR 12.4.1
  ├─ PackageReference ── Polly.Core 8.9.1
  └─ PackageReference ── WPF-UI 4.3.0    (Shell/窗口直接使用其控件；M0-04b 起显式声明)

ForgeLine.UI  (可独立复用的 WPF 类库)
  └─ PackageReference ── WPF-UI 4.3.0
     (没有 ProjectReference，不引用 Prism/MediatR/Polly/任何领域或实现项目)

ForgeLine.UI.Tests  (xUnit 测试，net10.0-windows，无 UseWPF)
  ├─ ProjectReference ── ForgeLine.UI
  └─ PackageReference ── Microsoft.NET.Test.Sdk 17.14.1、xunit 2.9.3、xunit.runner.visualstudio 3.1.4

ForgeLine.Infrastructure  (net10.0，非 WPF；M0-06b 建项目，M0-06c 加日志，M0-06d 加偏好)
  ├─ 无 ProjectReference
  ├─ PackageReference ── Serilog 4.4.2
  └─ PackageReference ── Serilog.Sinks.File 8.0.0

ForgeLine.Infrastructure.Tests  (xUnit 测试，net10.0，非 WPF)
  ├─ ProjectReference ── ForgeLine.Infrastructure
  └─ PackageReference ── Microsoft.NET.Test.Sdk 17.14.1、xunit 2.9.3、xunit.runner.visualstudio 3.1.4
```

- `ForgeLine.UI` 不直接引用 Prism、MediatR、Polly、Core、Contracts、驱动或模块，也不含业务/领域类型。
- `ForgeLine.Desktop` 的项目引用是 `ForgeLine.UI` 与 `ForgeLine.Infrastructure`（M0-06c 起，用于基础配置加载、日志与异常边界）；Prism.Wpf/Core、DryIoc 等随 Prism.DryIoc 传递。`WPF-UI` 已由 Desktop 直接使用（FluentWindow/Button/TextBox），所以 M0-04b 起在 Desktop 也显式声明同一个中央版本，不再仅靠 UI 项目的传递引用。
- `ForgeLine.UI.Tests` 只引用 `ForgeLine.UI`；测试包只存在测试输出，不进入 UI 库/宿主的依赖图。当前测试只读取复制到输出目录的色板 XAML，尚未使用 WPF 运行时加载资源字典。
- `ForgeLine.Infrastructure` 不引用任何项目；直接 NuGet 包只有 Serilog 4.4.2、Serilog.Sinks.File 8.0.0（用于日志，版本由中央文件决定）。它包含只读基础配置 v1、用户偏好 v1 存储/窗口放置算法、日志初始化/降级与全局异常边界、启动计时 `StartupTimer`（无额外包）；不引用 UI/WPF/Prism，UI 也不引用它；Desktop 引用它做启动日志/异常边界/偏好存储/计时。`ForgeLine.Infrastructure.Tests` 只引用 Infrastructure 和测试包。
- Prism/MediatR/Polly 的正式接入由宿主负责；M0-03c 只建立了 Prism 组合根，MediatR 处理器与 Polly pipeline 尚无真实使用场景，因此还没有注册任何假处理器/假策略。第一次真实使用必须沿用 [ADR-0005](../adr/0005-verified-stack-baseline.md) 的单容器与显式注册规则。

## 2. 目标依赖方向

| 项目（现在或未来） | 允许依赖 | 禁止依赖 |
|---|---|---|
| `ForgeLine.UI` | WPF、WPF-UI、必要通用 .NET 库 | Prism、MediatR、Polly、Contracts、Core、Infrastructure、驱动、模块、宿主 |
| `ForgeLine.Contracts.*` | 其它契约项目 | WPF、Prism、MediatR、协议库、任何实现项目 |
| `ForgeLine.Core` | Contracts.* | WPF、WPF-UI、驱动实现、协议库、Infrastructure |
| `ForgeLine.Plc.Siemens` | Contracts.Devices、Core 公开连接原语、S7 库 | UI、模块、宿主、其它驱动 |
| `ForgeLine.Infrastructure` | Contracts.Core、通用 .NET 库 | UI、驱动、模块 |
| `ForgeLine.Modules.*` | Contracts.*、UI、Prism | 驱动实现、Infrastructure 实现、其它模块、宿主 |
| `ForgeLine.Desktop` | UI、Infrastructure、Plc.Siemens、模块、Core/Contracts 的组装需要 | 不放业务规则；不把协议库泄漏到模块/UI |
| `ForgeLine.UI.Tests` 等测试项目 | 对应被测项目、测试包（仅测试项目） | 不把测试包引入生产项目；不因为测试而新增生产依赖；不测试业务中不存在的假设 |

边界原则：UI 负责外观与可复用控件；模块负责页面/功能组合；驱动负责协议；宿主负责唯一组合根。尚未创建的项目不要提前建空壳；新增引用必须能说明为什么属于该边界。

## 3. 当前检查方式（M0-03b/03c、M0-04a、M0-06b 实测）

在仓库根执行：

```powershell
dotnet list platform\ui\ForgeLine.UI\ForgeLine.UI.csproj reference
dotnet list platform\ui\ForgeLine.UI\ForgeLine.UI.csproj package --include-transitive
dotnet list platform\hosts\ForgeLine.Desktop\ForgeLine.Desktop.csproj reference
dotnet list platform\hosts\ForgeLine.Desktop\ForgeLine.Desktop.csproj package --include-transitive
dotnet list platform\tests\ForgeLine.UI.Tests\ForgeLine.UI.Tests.csproj reference
dotnet list platform\tests\ForgeLine.UI.Tests\ForgeLine.UI.Tests.csproj package --include-transitive
dotnet list platform\infra\ForgeLine.Infrastructure\ForgeLine.Infrastructure.csproj reference
dotnet list platform\infra\ForgeLine.Infrastructure\ForgeLine.Infrastructure.csproj package --include-transitive
dotnet list platform\tests\ForgeLine.Infrastructure.Tests\ForgeLine.Infrastructure.Tests.csproj reference
dotnet list platform\tests\ForgeLine.Infrastructure.Tests\ForgeLine.Infrastructure.Tests.csproj package --include-transitive
```

M0-03b/03c/04a/04b/06b/06c 的结果：UI 无项目引用，仅 WPF-UI/WPF-UI.Abstractions；Desktop 引用 UI + Infrastructure，顶层包为 Prism.DryIoc/MediatR/Polly.Core/WPF-UI；`ForgeLine.UI.Tests` 仅引用 UI，并只有三个顶层测试包；Infrastructure 无项目引用、顶层包为 Serilog/Serilog.Sinks.File（net10.0），它的 Tests 只引用 Infrastructure 和三个测试包。后续 CI 接入时，将把这组规则变成自动边界检查（M0-08），本文件与 `AGENTS.md` 同步更新。
