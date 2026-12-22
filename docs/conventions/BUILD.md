# 构建与包管理约定

> 状态：M0-03a/03b/03c 与 M0-04a 的测试包已落盘并经实际构建/测试验证（2026-12-22）。适用于仓库内所有正式项目。背景与验证证据见 [ADR-0005](../adr/0005-verified-stack-baseline.md)。

## 1. 三个文件的职责

| 文件 | 负责 | 不负责 |
|---|---|---|
| `.editorconfig` | 编码、换行、缩进、少量 C# 格式偏好 | 包版本、目标框架、业务/架构规则 |
| `Directory.Build.props` | 全仓 MSBuild 通用属性：语言、nullable、警告策略、确定性、NuGet 锁文件开关 | 指定 WPF/Windows 目标框架或某个项目专用属性 |
| `Directory.Packages.props` | NuGet **中央包管理**：所有正式 `PackageVersion` 的唯一版本来源 | 项目引用关系、编译选项 |

`TargetFramework`、`UseWPF`、`OutputType`、`ProjectReference` 由各自项目声明。`Directory.Build.props` 不写 `net10.0-windows`，避免把纯 .NET 项目或未来跨平台项目强行绑到 WPF。

## 2. 构建基线

- `LangVersion=latest`；`Nullable=enable`；`ImplicitUsings=enable`。
- `TreatWarningsAsErrors=true`：正式项目默认 0 警告。确实无法从源头消除的第三方生成警告必须记录原因并做**最小范围**的禁止，不允许全仓静默新增 `NoWarn`。
- `Deterministic=true`；`CI=true` 时启用 `ContinuousIntegrationBuild=true`。CI 中实际构建配置在 M0-08 接入。
- `RestorePackagesWithLockFile=true`：每个正式项目首次还原会生成并提交 `packages.lock.json`；CI（`CI=true`）使用 `RestoreLockedMode=true`，依赖漂移直接失败。`ForgeLine.UI` 已生成首个锁文件，并通过 `CI=true dotnet restore --locked-mode` 实测。
- `.editorconfig` 的格式/C# 风格多数设为 `suggestion`，不全部作为构建阻断项；编译器警告仍由 `TreatWarningsAsErrors` 处理。以后要升级某条分析器规则，应先用真实项目测量再改。

## 3. 统一构建产物目录

- 全仓用 SDK 的 `UseArtifactsOutput=true`，并把 `ArtifactsPath` 指到仓库根 `artifacts/`。项目自己的源文件、`.csproj`、`packages.lock.json` 留在项目目录，`bin/`、`obj/` **不落在各子项目里**。
- 实际布局（`ForgeLine.UI` 已验证）：
  - 程序集：`artifacts/bin/ForgeLine.UI/debug/`、`artifacts/bin/ForgeLine.UI/release/`
  - 中间文件：`artifacts/obj/ForgeLine.UI/debug/`、`.../release/`
  - 打包/发布产物以后分别进 `artifacts/pack`、`artifacts/publish`，由 M3 发布脚本决定，不手工另起目录。
- **不要让所有项目共用一个扁平的 `bin/Release`**。那样多个项目的依赖、测试宿主和旧文件会混在一起，容易互相覆盖或因残留文件产生“本地能跑、干净机器不能跑”。统一放在仓库根，但按项目名和配置分子目录。
- `artifacts/` 已被 `.gitignore` 忽略，不提交；需要清理时用 `dotnet clean ForgeLine.slnx` 或删除 `artifacts/`。项目级一般不得覆盖 `OutputPath`/`BaseOutputPath`/`IntermediateOutputPath`/`ArtifactsPath`；确需特殊输出要先写 ADR。
- 发布/运行入口要使用明确的产物目录（如以后 `artifacts/publish/ForgeLine.Desktop/...`），不依赖旧的子项目 `bin` 或参考项目的 `bin/Release` 路径。

## 4. 中央包管理

- 正式项目的 `<PackageReference Include="..." />` **不写 `Version`**；版本只在仓库根 `Directory.Packages.props` 的 `<PackageVersion>` 中出现。
- 只登记当前项目真正使用的顶层包；传递依赖由其父包和 `packages.lock.json` 固定，不在项目里重复写。M0-02 已验证的顶层基线：

| 包 | 版本 | 许可 | 用途 |
|---|---|---|---|
| `WPF-UI` | 4.3.0 | MIT | 外观、控件、基础主题 |
| `Prism.DryIoc` | 8.1.97 | MIT | 宿主、模块、Region、导航、容器 |
| `MediatR` | 12.4.1 | Apache-2.0 | 进程内请求/命令/通知 |
| `Polly.Core` | 8.9.1 | BSD-3-Clause | 显式 resilience pipeline |
| `Serilog` | 4.4.2 | Apache-2.0 | 结构化日志（仅 Infrastructure，M0-06c 实际加入并验证） |
| `Serilog.Sinks.File` | 8.0.0 | Apache-2.0 | JSON 行文件日志、滚动和保留（仅 Infrastructure） |

测试项目使用（仅测试，不进产品输出）：

| 包 | 版本 | 许可 | 用途 |
|---|---|---|---|
| `Microsoft.NET.Test.Sdk` | 17.14.1 | MIT | 测试宿主 |
| `xunit` | 2.9.3 | Apache-2.0 | 测试框架 |
| `xunit.runner.visualstudio` | 3.1.4 | Apache-2.0 | VSTest 适配器 |

MediatR 不升到改为 RPL/商业许可的新版本；Prism 保持 8.1.97，Prism 9 需新 ADR 与明确许可。其他包（测试、工具）真正引入时再加中央版本并注明用途/许可。

## 5. 新增、升级与临时验证

1. 先在 ADR/任务中说明需求与许可；只加实际需要的包。
2. 修改 `Directory.Packages.props` 中唯一的 `PackageVersion`；项目只改无版本的 `PackageReference`。
3. 执行 `dotnet restore`，审查更新的 `packages.lock.json`、传递依赖和警告；构建/测试通过后再提交。
4. 一包或一组兼容升级一次提交，不把大版本升级与无关功能混在一起；同步许可清单。
5. spike 可以放仓库外，但临时目录/临时 `Directory.Packages.props` 不进入正式仓库；结论写 ADR 后清理临时物。

## 6. 实测过的常用命令

在仓库根执行：

```powershell
dotnet restore ForgeLine.slnx
dotnet build ForgeLine.slnx -c Debug
dotnet build ForgeLine.slnx -c Release
```

M0-03b/03c 对 `ForgeLine.UI` 与 `ForgeLine.Desktop` 的 Debug/Release 构建均为 0 警告 0 错误；输出见第 3 节。运行当前 Debug 空壳宿主：

```powershell
.\artifacts\bin\ForgeLine.Desktop\debug\ForgeLine.Desktop.exe
```

M0-03c 已验证它能打开标题为 `ForgeLine` 的窗口，当前 M0-06c 的 Shell 仍可正常打开并写启动日志。CI 锁定还原可显式验证：

```powershell
$env:CI = 'true'
dotnet restore ForgeLine.slnx --locked-mode
Remove-Item Env:CI
```

测试命令：

```powershell
dotnet test ForgeLine.slnx -c Debug
dotnet test ForgeLine.slnx -c Release
```

M0-07a 后 Debug/Release 测试合计 90 项通过：`ForgeLine.UI.Tests` 15 项（色板键/对比度）、`ForgeLine.Infrastructure.Tests` 75 项（基础配置校验 + 日志/异常边界 + 用户偏好/窗口放置 + 启动计时）。CI 在 M0-08 接入。

M0-07b 实测的启动采样命令（PowerShell 7.5+；默认先 Release 构建、1 次预热 + 12 个有效热启动样本；需要能启动并优雅关闭的桌面会话；脚本结束时恢复用户偏好）：

```powershell
pwsh -NoProfile -File .\scripts\measure-startup.ps1 -Runs 12 -WarmupRuns 1
```

它是**热启动**采样，不是系统重启冷启动，也不是目标工控机验收；口径与原始结果见 [STARTUP.md](STARTUP.md) 和 [ADR-0007](../adr/0007-startup-budget.md)。

M0-06e 实测的只读中文日志查看命令（PowerShell 7.5+；读取 `%LOCALAPPDATA%\ForgeLine\Logs\forgeline-*.log`，不改日志文件）：

```powershell
pwsh -NoProfile -File .\scripts\show-logs.ps1
pwsh -NoProfile -File .\scripts\show-logs.ps1 -Level Warning -Tail 50
pwsh -NoProfile -File .\scripts\show-logs.ps1 -Event StartupSummary -Details
pwsh -NoProfile -File .\scripts\show-logs.ps1 -Follow -Tail 0
```

默认显示最后 30 条匹配事件；口径、事件词典和未包含的 UI 查看器见 [LOGGING.md](LOGGING.md)。
