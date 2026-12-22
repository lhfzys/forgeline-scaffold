# 用户偏好 v1 与首屏应用（M0-06d）

> 状态：M0-06d 已实现并实测主题/普通窗口 bounds/最大化状态的保存与重启恢复；损坏 v1 文件备份恢复已实测。未实现“跟随系统”、多显示器混合 DPI 完整支持或保存失败的界面提示。

## 1. 位置与 schema

- 文件：`%LOCALAPPDATA%\ForgeLine\preferences.json`（每用户；不写安装目录、仓库或 `artifacts/`）。
- 代码：[UserPreferencesStore.cs](../../platform/infra/ForgeLine.Infrastructure/Preferences/UserPreferencesStore.cs)、[UserPreferences.cs](../../platform/infra/ForgeLine.Infrastructure/Preferences/UserPreferences.cs)、[WindowPlacementResolver.cs](../../platform/infra/ForgeLine.Infrastructure/Preferences/WindowPlacementResolver.cs)、Host 侧 [UserPreferencesCoordinator.cs](../../platform/hosts/ForgeLine.Desktop/Services/UserPreferencesCoordinator.cs)。
- 格式：UTF-8 无 BOM、camelCase、2 空格缩进、严格 JSON（无注释/尾随逗号）；未知/重复字段错误；枚举精确大小写。

```json
{
  "schemaVersion": 1,
  "theme": "Dark",
  "window": {
    "left": 320,
    "top": 116,
    "width": 1280,
    "height": 800,
    "state": "Normal"
  }
}
```

- `schemaVersion`：必需，当前整数 `1`。
- `theme`：可省略，`Dark` / `Light`，默认 `Dark`；没有 `System`。
- `window`：可省略；`left`/`top` 是有限 DIP 数值，必须成对出现或都省略；`width` 默认 1280、范围 1040–16384；`height` 默认 800、范围 680–16384；`state` 为 `Normal` / `Maximized`，默认 `Normal`。
- 写出的 bounds 始终是**恢复态 bounds**：最大化时保存最大化前的普通 bounds，另有 `state: Maximized`。`left/top` 为 null 时不写这两个属性。
- 缺失文件/字段→默认值；任一 v1 字段无效→整份回退默认值并列出 `ConfigurationError`（同基础配置：FilePath/Code/JsonPath/Message，JSON 语法错误带行/字节）。

## 2. 加载状态、备份与保存失败

| `PreferencesLoadStatus` | 意义 | 本会话是否允许保存 |
|---|---|---|
| `Loaded` | 合法 v1 | 是（原子替换） |
| `Missing` | 文件不存在/父目录不存在，用默认值 | 是（新建文件） |
| `Invalid` | 语法/BOM/根类型/字段/schemaVersion 缺失或类型错误等 v1 无效 | 首次成功保存前先保留原文件为 `preferences.invalid-<UTC yyyyMMddTHHmmssfffZ>.json` |
| `UnsupportedVersion` | `schemaVersion` 是整数但不是 1 | **否**：保护未知/较新版本，原文件不覆盖、不备份 |
| `Unreadable` | 读取路径/权限失败 | **否**：不覆盖原路径 |

- `Invalid` 的首次保存：`File.Copy` 原文到同目录的 invalid 备份（不删除/不移动原文件），复制失败则返回 `BackupFailed`、原文件不动、临时文件清理；成功后才写入新 v1 文件并返回 `BackupPath`。后续保存不再重复备份。
- 保存失败（含目标文件被锁、目录不可写、替换失败）返回 `WriteFailed` 等结果，保留旧目标、清理同目录临时文件；不会把半截 JSON 写入目标。
- **原子替换**：目标同目录 `preferences.<guid>.tmp` → `FileStream`（`WriteThrough`）+ `Flush(flushToDisk:true)` 写完整快照 → 存在则 `File.Replace(temp, target, null, ignoreMetadataErrors:true)`，不存在则 `File.Move(temp, target)`。完整快照串行写，同一时刻一个写者；拖动/缩放不逐帧写盘，主题切换和关闭时保存。
- 外部并发进程不在 M0 的冲突合并范围；原子替换只能保证不出现半份 JSON。
- 偏好存储不加密（只含主题/窗口信息），不放密码/令牌/连接串。

## 3. Host 应用与保存

- App 构造期加载偏好；`ThemePreference` 由 Host 映射到 `ForgeLine.UI.Theming.ThemeMode`（Infrastructure 不引用 UI）。`CreateShell()` 在解析 `MainWindow` 之前若保存主题与默认不同，调用 `ThemeService.Apply`（成对更新 WPF-UI 基础主题 + ForgeLine 色板）；`CurrentThemeText` 等随后读取到已应用主题。
- 窗口放置由 [WindowPlacementResolver.cs](../../platform/infra/ForgeLine.Infrastructure/Preferences/WindowPlacementResolver.cs) 计算，`MainWindow` 构造函数在显示前应用：
  - 当前使用 `SystemParameters.WorkArea`（主显示器工作区，DIP）；没有保存位置时使用保存的尺寸（默认 1280×800）居中；若保存位置落在工作区外/可见区域小于 160×96 DIP，回退居中默认 bounds；尺寸大于工作区则裁剪到工作区；部分越界时把左上角夹到工作区；`Maximized` 用普通 bounds 启动并最大化。
  - M0 的多显示器行为：保存位置在非主显示器会被当作越界并回退到主工作区；混合 DPI/多显示器完整保留策略未实现/未验证。
  - 关闭时用 `RestoreBounds`（最大化/最小化时）或当前 `Left/Top/Width/Height` 记录普通 bounds，`state` 只有 `WindowState.Maximized` 才为 `Maximized`（最小化关闭按 `Normal` 保存，未单独保留此前最大化状态）。
- `MainWindowViewModel.ToggleTheme` 在 `ThemeService.Apply` 成功后调用 `UserPreferencesCoordinator.UpdateTheme` 保存；窗口关闭时 `MainWindow.OnClosing` 调 `UpdateWindow` 保存当前主题+普通 bounds。
- 协调器日志事件：`PreferencesSaved {Theme} {WindowState}`、`PreferencesRecoveredFromInvalid {BackupPath}`、`PreferencesSaveFailed {ErrorCode} {Detail}`；App 启动日志：`PreferencesLoaded` / `PreferencesMissingUsingDefaults` / `PreferencesLoadError`（字段级）。**不记录窗口坐标/偏好全文。**
- 保存失败目前只写日志，不会在 UI 弹窗/提示；主题仍会在当前会话生效。LocalAppData 不可用时保存被标记为 `PreferencesSaveUnavailable`，会话内仍可用。

## 4. 实测证据

- 自动测试：Infrastructure 72 项（基础配置 33 + 日志/异常 18 + 偏好与窗口放置 21）全部通过；UI 15 项；Debug/Release 共 **87 项**通过；构建 0 警告 0 错误；`CI=true --locked-mode` 通过。覆盖合法/缺失/默认、字段错误路径、重复/未知字段、BOM/损坏 JSON、不支持版本不覆盖、不可读不覆盖、原子替换/重复替换/无 BOM/无临时文件、无效 v1 首次保存备份、目标文件被锁时保留旧文件、无效 bounds 拒写、窗口居中/裁剪/越界/最大化状态。
- 真实 CUA 三次启动：
  1. 无 preferences 时启动 Dark、1280×800；点主题切 Light（`PreferencesSaved Light Normal`）；点最大化后关闭；数据目录出现 `preferences.json` = `Light` + 普通 bounds `(320,116,1280,800)` + `state: Maximized`。
  2. 重启后窗口 bounds 为 `(0,0,1920,1040)`（最大化）且 `Current theme: Light`，Overview 正常；点回 Dark、还原最大化（bounds 回 `(320,116,1280,800)`）并关闭，文件保存 `Dark` + `Normal` + 普通 bounds。
  3. 再次重启为 Dark、`(320,116,1280,800)`；关闭。
- 真实损坏偏好恢复：临时把该用户 `preferences.json` 改成 `theme: Blue`、`window.width: 500` 后启动；应用仍打开 Dark 默认窗口，日志记录两条 `PreferencesLoadError`（`$.theme`、`$.window.width`）；切换 Light 后日志出现 `PreferencesSaved`、`PreferencesRecoveredFromInvalid`，数据目录生成 `preferences.invalid-20261222T093301192Z.json`（原损坏内容）且新 `preferences.json` 有效。测试后已恢复测试前的有效偏好并移除该测试备份。
- 说明：上述真实测试只改 `%LOCALAPPDATA%` 下的用户数据，不把偏好/日志提交仓库；测试中生成的 invalid 备份已清理。

## 5. 尚未包含

- 跟随系统主题、主题切换动画、多显示器/混合 DPI 完整保留、窗口位置在最小化关闭时保留此前最大化状态。
- 保存失败/日志不可用时的界面提示、撤销/重试、偏好文件热重载或单实例跨进程写合并。
- 普通窗口拖动/缩放时逐帧捕获（只在关闭时保存）；崩溃时未保存的窗口移动丢失属于预期。
