# 架构与工程决策记录（ADR）

只记录会影响后续实现、需要可追溯的决策。新决策用递增编号；状态用 `Proposed`、`Accepted`、`Superseded` 或 `Rejected`。改变已接受的决策时新建记录并链接旧记录，不静默覆盖历史。

| 编号 | 主题 | 状态 |
|---|---|---|
| [0001](0001-repository-and-modularity.md) | 仓库位置、分层与编译期模块 | Accepted |
| [0002](0002-ui-and-navigation.md) | WPF-UI 与 Prism 的 UI 分工、主题 | Accepted |
| [0003](0003-prism-8-baseline.md) | Prism 8.1.97（MIT）路线 | Accepted，M0-02 验证门已关闭 |
| [0004](0004-siemens-1512-scope.md) | 首个 PLC 目标与现场前提 | Accepted |
| [0005](0005-verified-stack-baseline.md) | M0-02 验证后的正式技术栈与组合规则 | Accepted |
| [0006](0006-settings-preferences-and-logging.md) | 基础配置、用户偏好与日志边界（JSON、原子保存、Serilog、全局异常） | Accepted；M0-06b/06c/06d 均已实现并验证（仅保存失败 UI、多显示器等边界未验证） |
| [0007](0007-startup-budget.md) | 启动预算与当前开发机热启动基线 | Accepted（暂定：当前开发机 Release 热启动；目标工控机/冷启动待 M0-07c） |
