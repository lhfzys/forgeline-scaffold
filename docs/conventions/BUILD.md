# 构建与包管理约定

> 状态：M0-03a 已落盘（2026-12-22）。适用于仓库内所有正式项目。背景与验证证据见 [ADR-0005](../adr/0005-verified-stack-baseline.md)。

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
- `RestorePackagesWithLockFile=true`：每个正式项目首次还原会生成并提交 `packages.lock.json`；CI（`CI=true`）使用 `RestoreLockedMode=true`，依赖漂移直接失败，M0-03b 起实际验证。
- `.editorconfig` 的格式/C# 风格多数设为 `suggestion`，不全部作为构建阻断项；编译器警告仍由 `TreatWarningsAsErrors` 处理。以后要升级某条分析器规则，应先用真实项目测量再改。

## 3. 中央包管理

- 正式项目的 `<PackageReference Include="..." />` **不写 `Version`**；版本只在仓库根 `Directory.Packages.props` 的 `<PackageVersion>` 中出现。
- 只登记当前项目真正使用的顶层包；传递依赖由其父包和 `packages.lock.json` 固定，不在项目里重复写。M0-02 已验证的顶层基线：

| 包 | 版本 | 许可 | 用途 |
|---|---|---|---|
| `WPF-UI` | 4.3.0 | MIT | 外观、控件、基础主题 |
| `Prism.DryIoc` | 8.1.97 | MIT | 宿主、模块、Region、导航、容器 |
| `MediatR` | 12.4.1 | Apache-2.0 | 进程内请求/命令/通知 |
| `Polly.Core` | 8.9.1 | BSD-3-Clause | 显式 resilience pipeline |

MediatR 不升到改为 RPL/商业许可的新版本；Prism 保持 8.1.97，Prism 9 需新 ADR 与明确许可。其他包（测试、工具）真正引入时再加中央版本并注明用途/许可。

## 4. 新增、升级与临时验证

1. 先在 ADR/任务中说明需求与许可；只加实际需要的包。
2. 修改 `Directory.Packages.props` 中唯一的 `PackageVersion`；项目只改无版本的 `PackageReference`。
3. 执行 `dotnet restore`，审查更新的 `packages.lock.json`、传递依赖和警告；构建/测试通过后再提交。
4. 一包或一组兼容升级一次提交，不把大版本升级与无关功能混在一起；同步许可清单。
5. spike 可以放仓库外，但临时目录/临时 `Directory.Packages.props` 不进入正式仓库；结论写 ADR 后清理临时物。

## 5. 常用命令（M0-03b 起有项目后生效）

目前正式解决方案仍为空，构建会给出“找不到可还原的项目”的预期警告。M0-03b 创建首个项目后，本文件与 README 将补入实测过的还原、构建、测试命令；不提前写未经验证的脚本。
