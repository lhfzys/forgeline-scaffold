# 工程规范

规范在对应任务中落盘并验证，不先写无法执行的空规则。当前稳定约束以根 [AGENTS.md](../../AGENTS.md) 和 [ADR](../adr/README.md) 为准。

已有规范：

> 目标全景与分层说明见 [ARCHITECTURE.md](../ARCHITECTURE.md)（v0.1 最终形态 · 评审稿）。

- [BUILD.md](BUILD.md)：构建属性、中央包管理、锁文件、警告与包升级约定（M0-03a）。
- [DEPENDENCIES.md](DEPENDENCIES.md)：当前项目依赖图、允许/禁止的引用与检查命令（M0-03c）。
- [UI_THEME.md](UI_THEME.md)：语义颜色 token、深浅色板、对比度门槛与资源键测试规则（M0-04a）。
- [SHELL.md](SHELL.md)：Shell 布局、窗口标题栏/控制按钮、单一 Prism 导航、菜单选中态回写与 Region 边界（M0-05）。
- [CONFIG.md](CONFIG.md)：已实现的基础配置 v1（只读 JSON、严格校验、字段级错误与测试）。
- [LOGGING.md](LOGGING.md)：已实现的 Serilog 文件日志、JSON 行格式、配置级别与失败降级（M0-06c）；中文只读查看脚本/事件词典（M0-06e）；UI 日志查看器未包含。
- [ERROR_HANDLING.md](ERROR_HANDLING.md)：WPF Dispatcher / AppDomain / 未观察任务异常边界（M0-06c）。
- [PREFERENCES.md](PREFERENCES.md)：用户偏好 v1、原子保存/损坏备份、窗口位置校验与首屏主题/窗口应用（M0-06d）。
- [STARTUP.md](STARTUP.md)：T0/T1/T2、分段计时标记、单条 `StartupSummary` 日志、采样器与当前开发机热启动基线（M0-07a/07b；目标工控机/冷启动待 M0-07c）。

计划在相关任务中增加的规范：

- `STARTUP.md` 的目标参考工控机与系统重启冷启动补测（M0-07c）。
- `UI_THEME.md` 的控件验收矩阵在 M2 继续补充。
- 配置/偏好/日志的边界见 [ADR-0006](../adr/0006-settings-preferences-and-logging.md) 与已实现的 [CONFIG.md](CONFIG.md) / [LOGGING.md](LOGGING.md) / [ERROR_HANDLING.md](ERROR_HANDLING.md) / [PREFERENCES.md](PREFERENCES.md)。
- `PLC.md`：连接状态、质量、读重试/写不重试及现场验收（M1）。
