# 基础配置 v1（M0-06b 已实现）

> 状态：M0-06b 已落盘并测试**只读基础配置**；M0-06c 已加入 Serilog 日志/异常边界并在 Host 中读取本配置；M0-06d 已完成用户偏好存储与首屏主题/窗口应用（见 [PREFERENCES.md](PREFERENCES.md)）。

## 1. 文件与只读契约

- 约定位置：`<AppContext.BaseDirectory>/config/forgeline.json`；**应用只读、永不改写**。M0-06b 尚未接 Desktop，因此默认路径解析/复制模板/首屏加载还没接线。
- API 接收明确路径（测试使用临时目录）：`BaseConfigurationLoader.Load(string filePath)`；不提供写入 API，也不创建文件/目录。
- 代码：[BaseConfigurationLoader.cs](../../platform/infra/ForgeLine.Infrastructure/Configuration/BaseConfigurationLoader.cs)、[BaseConfiguration.cs](../../platform/infra/ForgeLine.Infrastructure/Configuration/BaseConfiguration.cs)、[ConfigurationError.cs](../../platform/infra/ForgeLine.Infrastructure/Configuration/ConfigurationError.cs)、[BaseConfigurationLoadResult.cs](../../platform/infra/ForgeLine.Infrastructure/Configuration/BaseConfigurationLoadResult.cs)。
- `ForgeLine.Infrastructure` 是 `net10.0` 类库，无项目引用；基础配置加载器本身只用 BCL `System.Text.Json`。M0-06c 起项目引入了 Serilog/Serilog.Sinks.File 供日志使用（见 [LOGGING.md](LOGGING.md)），但不引用 WPF/Prism/UI。测试项目为 `ForgeLine.Infrastructure.Tests`。

## 2. v1 schema

```json
{
  "schemaVersion": 1,
  "logging": {
    "minimumLevel": "Information"
  }
}
```

- 文件必须是 UTF-8 无 BOM、严格 JSON：无注释、无尾随逗号、属性名大小写必须精确匹配。
- `schemaVersion` 必需，必须是整数 `1`；当前只有这一版。
- `logging` 可省略；`logging.minimumLevel` 可省略，默认 `Information`。
- 允许的级别（精确大小写）：`Verbose`、`Debug`、`Information`、`Warning`、`Error`、`Fatal`，映射到 `AppLogLevel`，不引入 Serilog 类型。
- 根级只允许 `schemaVersion`、`logging`；`logging` 对象只允许 `minimumLevel`。**未知字段、重复字段、错误类型/越界/大小写错误都使整份文件无效**，不会部分采用。

## 3. 返回值与默认回退

| `Status` | 条件 | `Value` | `Errors` |
|---|---|---|---|
| `Loaded` | 文件存在并通过 v1 校验 | 解析后的值 | 空 |
| `Missing` | 文件不存在（或父目录不存在） | `BaseConfiguration.Default`（v1，`Information`） | 空；不创建文件 |
| `Invalid` | 语法、BOM、根类型、schema、未知/重复字段、类型/值错误 | `BaseConfiguration.Default` | 一条或多条 `ConfigurationError` |
| `Unreadable` | 权限/IO/路径不可读等 | `BaseConfiguration.Default` | `ReadFailed` |

```csharp
var result = BaseConfigurationLoader.Load(path);
// result.Value 永远可安全使用；只要 HasErrors 为 true 就整份用默认值。
foreach (var error in result.Errors)
{
    // error.FilePath / error.Code / error.JsonPath / error.Message / error.LineNumber / error.BytePositionInLine
}
```

`ConfigurationError` 至少包含 `FilePath`、`Code`、`Message`、`JsonPath`；JSON 语法错误时附加来自 `JsonException` 的 `LineNumber`/`BytePositionInLine`（.NET 原始值，0 起始）。语义错误的 `JsonPath` 示例：`$.schemaVersion`、`$.logging.minimumLevel`；含特殊字符的未知字段用 `$['bad-name']`。

错误码（`ConfigurationErrorCodes`）：`InvalidJson`、`InvalidRootType`、`RequiredPropertyMissing`、`UnknownProperty`、`DuplicateProperty`、`InvalidValue`、`UnsupportedSchemaVersion`、`Utf8BomNotAllowed`、`ReadFailed`。空白/空文件路径属于调用方 bug，抛 `ArgumentException`；其余读取/输入问题通过结果返回，不抛。

## 4. 已验证行为（M0-06b）

- 合法 v1、六种日志级别、`schemaVersion` 单独存在、空 `logging: {}`、默认缺失日志级别都能加载。
- 缺失文件返回默认值且不创建文件；不可读路径（以目录路径模拟）返回 `Unreadable`，不抛出。
- 未知顶层/日志字段、错误大小写/未知级别、错误根类型、非整数/不支持版本、缺失 `schemaVersion`、`logging` 非对象、重复字段都返回 `Invalid`，整份用默认值，并定位到 JSON 路径。
- UTF-8 BOM、尾随逗号和损坏 JSON 被拒绝；损坏 JSON 给出解析行/字节位置。
- 基础配置部分 33 项测试；M0-06c 后 Infrastructure 测试合计 51 项、UI.Tests 15 项，Debug/Release 全部通过；`CI=true dotnet restore --locked-mode` 通过；Debug/Release 构建 0 警告 0 错误。

## 5. 尚未包含

- 本文件只描述基础配置；用户偏好与原子保存在 [PREFERENCES.md](PREFERENCES.md)。
- 基础配置本身不写日志；日志/异常边界由 M0-06c 的独立组件实现并已在 Host 启动时读取本配置（默认路径 helper 已提供、模板已复制到输出目录）；尚无配置页面，也没有热重载/文件监视。
- 没有 `schemaVersion > 1` 的迁移、没有超大文件/空字节流/非 Windows 换行等专项测试；M0-06b 的严格策略不表示以后可以随意增加字段——变更 schema 需先更新 ADR 和测试。
