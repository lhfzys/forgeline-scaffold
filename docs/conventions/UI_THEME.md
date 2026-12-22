# UI 主题与语义颜色约定

> 状态：M0-04a 已定义色板与自动检查（2026-12-22）。本步只建立 `ForgeLine.UI` 中的资源字典与测试；WPF-UI 基础字典整合、运行时切换和 Shell 使用属于后续步骤。

## 1. 资源文件与命名

- 深色：[Palette.Dark.xaml](../../platform/ui/ForgeLine.UI/Themes/Palette.Dark.xaml)
- 浅色：[Palette.Light.xaml](../../platform/ui/ForgeLine.UI/Themes/Palette.Light.xaml)
- 两套字典必须拥有**完全相同的 30 个语义键**；键以 `ForgeLine.Brush.` 开头，避免与 WPF-UI 内置资源冲突。
- 语义资源按**用途**命名（Surface/Text/Border/Accent/Status/DataSeries），不是按颜色名命名。主题切换时页面不改变绑定键。
- 页面/控件中主题敏感的颜色使用 `{DynamicResource ForgeLine.Brush.…}`；只有色板文件可写十六进制颜色。不要在 View/ViewModel/业务项目里硬编码主题颜色。

## 2. 语义色板

下表是当前深/浅字典的实际值。深色参考了目标仪表盘截图的深海军蓝与高可读状态色；浅色保持同一语义角色，并非简单反转。

| 语义键（均以 `ForgeLine.Brush.` 开头） | 深色 | 浅色 | 用途 |
|---|---|---|---|
| `Surface.Canvas` | `#031023` | `#F4F7FB` | 主内容画布/窗口底色 |
| `Surface.Sidebar` | `#061426` | `#E8EEF6` | 侧栏、导航容器 |
| `Surface.Card` | `#0B1A2D` | `#FFFFFF` | 卡片、内容面板 |
| `Surface.Inset` | `#0A192C` | `#F7F9FC` | 内嵌区、输入区、次级容器 |
| `Surface.Hover` | `#13263F` | `#EEF3F9` | 悬停/轻交互表面 |
| `Surface.Selected` | `#173354` | `#DFECFC` | 选中行/选中项 |
| `Border.Subtle` | `#14273D` | `#E5EBF3` | 弱分隔、卡片内分隔 |
| `Border.Default` | `#1E324A` | `#CBD6E4` | 默认输入/卡片边框 |
| `Border.Strong` | `#2B4767` | `#9CB1C9` | 强调边框、分组边界 |
| `Border.Focus` | `#60A5FA` | `#0B5FCC` | 键盘焦点环（非文本对比 ≥3:1） |
| `Text.Primary` | `#E6EDF7` | `#102238` | 标题、正文主信息 |
| `Text.Secondary` | `#9FB1C8` | `#415772` | 辅助说明、次要标签 |
| `Text.Muted` | `#7F93AD` | `#52657B` | 元数据、时间戳等低强调文字（不用于选中态上） |
| `Text.Disabled` | `#63768F` | `#8A9AAE` | 禁用文字；不对它做正文对比门槛 |
| `Text.OnAccent` | `#031023` | `#FFFFFF` | 强调底色上的文字/图标（深色用深字，浅色用白字） |
| `Accent.Primary` | `#2385F4` | `#0B5FCC` | 主操作、链接、主强调 |
| `Accent.Hover` | `#4A9BFA` | `#094FAA` | 主操作悬停 |
| `Accent.Pressed` | `#1F7FE4` | `#073F87` | 主操作按下 |
| `Accent.Subtle` | `#10365B` | `#E4EFFD` | 轻强调背景（不可用作正文色） |
| `Status.Success` | `#78BC45` | `#1F7A3A` | Running、成功、达标 |
| `Status.Warning` | `#F8AA02` | `#9A5B00` | 警告、需关注 |
| `Status.Danger` | `#F05A5A` | `#B4232A` | 故障、停机、错误 |
| `Status.Info` | `#60A5FA` | `#0B5FCC` | 信息提示 |
| `Status.Neutral` | `#9FB1C8` | `#56687D` | 中性/未知/禁用状态 |
| `DataSeries.1` | `#2385F4` | `#0B5FCC` | 图表/指标系列：蓝（OEE 等主指标） |
| `DataSeries.2` | `#78BC45` | `#1F7A3A` | 数据系列：绿（可用率/运行） |
| `DataSeries.3` | `#F8AA02` | `#9A5B00` | 数据系列：琥珀（性能/产量） |
| `DataSeries.4` | `#8B75E8` | `#6447B8` | 数据系列：紫（质量） |
| `DataSeries.5` | `#35C4D0` | `#0E7C89` | 数据系列：青（运行时间等） |
| `DataSeries.6` | `#F05A5A` | `#B4232A` | 数据系列：红（停机/报警） |

说明：`Status.*` 与 `DataSeries.*` 是独立语义，即使当前色值相同也不要互相硬编码替换；图表和状态徽标可以在设计需要时独立演化。颜色不是唯一信息载体，Running/Stopped/警告等必须同时有文字/图标。

## 3. 自动检查（`ForgeLine.UI.Tests`）

`dotnet test ForgeLine.slnx` 自动验证 15 项（浅/深分别检查）：

- 两套字典键集合完全一致，且等于上面 30 个预期键；每项都是不透明 `SolidColorBrush`。
- `Text.Primary`、`Text.Secondary` 在全部 6 种 `Surface.*` 上对比度至少 **4.5:1**。
- `Text.Muted` 在 Canvas/Sidebar/Card/Inset 至少 4.5:1（不要把它放在 Hover/Selected 等强调背景上）。
- `Text.OnAccent` 在 Accent 的 Primary/Hover/Pressed 各状态至少 4.5:1。
- `Status.*` 与 `DataSeries.*` 在 Canvas/Card 上至少 4.5:1（用于文字/小图形都安全；图表纯色条仍应保证可辨）。
- `Border.Focus` 在 Canvas/Card 上至少 **3.0:1**（非文本 UI 阈值）。

对比度用 WCAG 相对亮度公式计算（sRGB 先线性化，再算 `(L1+0.05)/(L2+0.05)`）。测试读取复制到输出目录的 XAML 源文件并做 XML 语义校验；WPF 编译由 `dotnet build` 处理，实际运行时的资源字典加载与主题切换在 M0-04b 接入宿主时再验证。

增加/修改 token 的流程：同时更新两份字典 → 更新测试中的 `ExpectedKeys` → 说明新用途/是否仍满足对比度 → 跑 `dotnet test` → 更新本文件。不要只改深色或浅色其中一份。

## 4. 当前未包含

- M0-04a 只定义原始语义刷子，没有自定义控件样式、控件模板、字号/间距体系或按钮状态。
- 尚未把 WPF-UI `ThemesDictionary`/`ControlsDictionary` 与本色板组合，也没有在 Desktop 中加载或运行时切换；这属于 M0-04b。
- 没有最终 Shell、图表或响应式布局；M0-05/M2 再使用这些 token。
