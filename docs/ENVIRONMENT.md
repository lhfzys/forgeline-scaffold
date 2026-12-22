# 新电脑开发环境与跨电脑接续

> 目标：公司电脑和家里电脑互相切换时，只依赖 GitHub 仓库、文档和可复现的工具链，不依赖聊天记录、某台电脑的用户目录或 NuGet 缓存。仓库可克隆到任意路径，以下路径只是示例。

## 1. 每台电脑安装一次

系统目标为 Windows 10/11 x64（未来如要支持 Win10 LTSC，再按其实际补丁级别验证）。

| 工具 | 要求 | 验证 |
|---|---|---|
| Git for Windows（含 OpenSSH） | 能通过 SSH 访问 GitHub | `git --version` |
| .NET SDK | **10.0.4xx**；`global.json` 固定 10.0.401，`rollForward: latestFeature` 允许更高的 10.0.4xx 功能带 | `dotnet --version` |
| PowerShell | Windows 自带 PowerShell 5.1 或 PowerShell 7 均可运行检查脚本 | `pwsh --version` 或 `powershell -NoProfile -Command "$PSVersionTable.PSVersion"` |
| 编辑器 | Visual Studio（含 .NET 桌面开发）或 Rider 任选；不是命令行构建的硬前提 | 可选 |

项目只用 WPF/.NET 工具链；目前不需要 Node、Python、数据库服务或管理员权限。`global.json` 让 SDK 不满足要求的电脑**明确失败**，而不是悄悄用旧 SDK 产生不可复现的结果。M0-03a 已落盘 [Directory.Packages.props](../Directory.Packages.props)（中央包管理）和 [Directory.Build.props](../Directory.Build.props)（含锁文件与统一产物目录开关）；已有 [ForgeLine.UI](../platform/ui/ForgeLine.UI/packages.lock.json) 与 [ForgeLine.Desktop](../platform/hosts/ForgeLine.Desktop/packages.lock.json) 的锁文件入库，以后每个正式项目的锁文件也都必须提交。构建产物集中在仓库根 `artifacts/`，不随 Git 同步，克隆后还原/构建即可重建。

## 2. 首次在另一台电脑接续

1. 安装 Git 和 .NET SDK 10.0.4xx，重新打开终端让 PATH 生效。
2. **每台电脑单独配置 SSH 密钥**（私钥不离开本机、不进仓库、不通过聊天发送）：
   ```powershell
   ssh-keygen -t ed25519 -C "你的 GitHub 邮箱"
   Get-Content "$env:USERPROFILE\.ssh\id_ed25519.pub"
   ```
   将输出的**公钥**添加到 GitHub 账号的 SSH keys；随后用 `ssh -T git@github.com` 验证。用 GitHub Desktop 或 HTTPS 也可，但不要提交凭据到仓库。
3. 设置本机 Git 提交身份（若尚未设置）：
   ```powershell
   git config --global user.name "你的名字"
   git config --global user.email "你的 GitHub 邮箱"
   ```
4. 在任意工作目录克隆：
   ```powershell
   git clone git@github.com:lhfzys/forgeline-scaffold.git ForgeLine
   Set-Location ForgeLine
   ```
5. 运行只读检查脚本。它不安装软件、不提交、不改写代码：
   ```powershell
   pwsh -NoProfile -File .\scripts\check-environment.ps1
   ```
   如果只有 Windows PowerShell：
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\check-environment.ps1
   ```
   未配置 SSH 时会给出远程连接的警告；按第 2 步配置后重试。检查通过后再按 [DEVELOPMENT_PLAN.md](DEVELOPMENT_PLAN.md) 的当前焦点继续。

## 3. 每次开工与收工

**开工（任一台电脑）**

```powershell
git status --short --branch
git fetch origin --prune
git merge --ff-only origin/main
```

确认工作区干净、在 `main` 且与 `origin/main` 同步，再读 `docs/DEVELOPMENT_PLAN.md` 的当前焦点和对应 ADR。让 AI 助手按项目内的 `forgeline-step` 技能推进（DSH 以 **ForgeLine 仓库根为会话工作目录**时会自动发现 `.agents/skills/forgeline-step/SKILL.md`；未自动加载时可直接让它先读该文件，`AGENTS.md` 也要求单步开始时读取当前手册和技能）。人工开发按同一流程。不要在两台电脑同时改同一个未合并步骤。

**收工**

1. 构建/测试/人工检查通过，失败项明确记录。
2. 更新开发计划的状态和证据；写下当前焦点或阻塞。
3. 只提交本步骤相关文件，用 Conventional Commit；推送到 `origin main`。
4. 确认 `git status` 干净并与远程同步。无网络时可以保留本地提交，但要在另一台电脑继续前先同步。

## 4. 状态放在哪里

| 信息 | 单一事实源 | 是否随 Git 同步 |
|---|---|---|
| 始终生效的架构/依赖/可靠性规则 | `AGENTS.md` | 是 |
| 下一步做什么、验收和进度 | `docs/DEVELOPMENT_PLAN.md`、`docs/iterations/` | 是 |
| 已接受的架构取舍 | `docs/adr/` | 是 |
| 设计与学习背景 | `docs/SCAFFOLD_PLAN.md`、`docs/WORKFLOW.md` | 是 |
| AI 单步工作流程 | `.agents/skills/forgeline-step/SKILL.md` | 是 |
| SDK / 包 / 工具版本 | `global.json`、后续的 `Directory.Packages.props`、锁文件、脚本 | 是 |
| 每个开发者的 SSH 私钥、Git 身份 | 各自电脑 | **否** |
| 现场配置、密钥、日志、数据库、偏好 | 用户配置目录 / 显式环境变量；本地 `.local.json` 被忽略 | **否** |
| `bin/`、`obj/`、`.vs/`、NuGet 缓存 | 每台电脑还原生成 | **否** |
| 聊天记录、压缩摘要、某个 AI 的会话目录 | 不作为项目事实源 | 不依赖 |

私钥、令牌、设备密码不要写入仓库、Markdown 或提交信息。现场配置保留可提交的示例/模式文件，真实值走本机用户配置目录；日志和数据库也要在仓库外。

## 5. 如何判断迁移成功

在第二台电脑上不给额外上下文，只提供仓库，确认：

- 环境检查通过（`.NET 10.0.4xx`、Git 仓库、`origin` 可达）；
- `git log -1` 与第一台电脑一致；
- 按 README/开发计划知道“当前焦点”和“下一步”；
- 后续项目建立后，执行一次全新克隆后能还原、构建、测试、启动；
- 没有从第一台电脑复制任何 `bin`、`obj`、私钥或本地用户数据。

在应用项目尚未建立的阶段，只检查文档、仓库和工具链；不要声称已经验证了尚不存在的应用启动。应用出现后，“干净克隆 → 构建 → 测试 → 启动”将加入 M0/M3 验收。
