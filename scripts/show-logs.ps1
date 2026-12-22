# Requires PowerShell 7.5+ (ConvertFrom-Json -DateKind String).
<#
.SYNOPSIS
把 ForgeLine 的 JSONL 日志以中文单行摘要显示；文件本身保持不变。

.DESCRIPTION
只读查看 %LOCALAPPDATA%\ForgeLine\Logs\forgeline-*.log。
默认显示最后 30 条匹配事件。未知事件或未知代码保留英文原文，不丢日志。

.EXAMPLE
pwsh -NoProfile -File .\scripts\show-logs.ps1
pwsh -NoProfile -File .\scripts\show-logs.ps1 -Level Warning -Tail 50
pwsh -NoProfile -File .\scripts\show-logs.ps1 -Event StartupSummary,PreferencesSaveFailed -Details
pwsh -NoProfile -File .\scripts\show-logs.ps1 -Follow -Tail 0
#>
[CmdletBinding()]
param(
    [string]$LogDirectory = '',

    [ValidateRange(0, 100000)]
    [int]$Tail = 30,

    [ValidateSet('Verbose', 'Debug', 'Information', 'Warning', 'Error', 'Fatal')]
    [string]$Level = 'Information',

    [string[]]$Event = @(),

    [switch]$Follow,

    [switch]$Details,

    [switch]$NoColor
)

if ($PSVersionTable.PSVersion -lt [version]'7.5') {
    throw 'show-logs.ps1 requires PowerShell 7.5+ (ConvertFrom-Json -DateKind String).'
}

$ErrorActionPreference = 'Stop'
try {
    [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
    $OutputEncoding = [Console]::OutputEncoding
}
catch {
    # Some redirected/non-console hosts do not expose a settable encoding.
}
if ([string]::IsNullOrWhiteSpace($LogDirectory)) {
    if ([string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
        throw 'LOCALAPPDATA is unavailable; pass -LogDirectory explicitly.'
    }
    $LogDirectory = Join-Path $env:LOCALAPPDATA 'ForgeLine\Logs'
}
$invariant = [System.Globalization.CultureInfo]::InvariantCulture
$roundtrip = [System.Globalization.DateTimeStyles]::RoundtripKind

$script:LevelRank = @{
    Verbose = 0
    Debug = 1
    Information = 2
    Warning = 3
    Error = 4
    Fatal = 5
}
$script:LevelZh = @{
    Verbose = '详细'
    Debug = '调试'
    Information = '信息'
    Warning = '警告'
    Error = '错误'
    Fatal = '致命'
}
$script:LevelColors = @{
    Verbose = 'DarkGray'
    Debug = 'DarkGray'
    Information = 'Gray'
    Warning = 'Yellow'
    Error = 'Red'
    Fatal = 'Red'
}
$script:ThemeZh = @{ Dark = '深色'; Light = '浅色' }
$script:WindowStateZh = @{ Normal = '普通'; Maximized = '最大化' }
$script:ErrorCodeZh = @{
    InvalidJson = 'JSON 格式错误'
    InvalidRootType = '根节点类型错误'
    RequiredPropertyMissing = '缺少必填字段'
    UnknownProperty = '未知字段'
    DuplicateProperty = '重复字段'
    InvalidValue = '值无效'
    UnsupportedSchemaVersion = '不支持的 schemaVersion'
    Utf8BomNotAllowed = '不允许 UTF-8 BOM'
    ReadFailed = '读取失败'
    BackupFailed = '备份失败'
    WriteFailed = '写入失败'
    InvalidPreferences = '偏好内容无效'
    UnexpectedSaveFailure = '意外保存失败'
}

# Exact MessageTemplate -> stable event name. Templates not listed fall back to
# the first word of MessageTemplate (for example: Filtered {Value} -> Filtered).
$script:TemplateEventNames = @{
    'ApplicationStarting {ApplicationName} {ApplicationVersion}' = 'ApplicationStarting'
    'FileLoggingInitialized {LogDirectory}' = 'FileLoggingInitialized'
    'FileLoggingUnavailable {Reason}' = 'FileLoggingUnavailable'
    'ConfigurationLoaded {ConfigurationPath} {MinimumLevel}' = 'ConfigurationLoaded'
    'ConfigurationMissingUsingDefaults {ConfigurationPath} {MinimumLevel}' = 'ConfigurationMissingUsingDefaults'
    'ConfigurationValidationError {ConfigurationStatus} {ErrorCode} {JsonPath} {ConfigurationPath} {Detail}' = 'ConfigurationValidationError'
    'PreferencesLoaded {Theme} {WindowState}' = 'PreferencesLoaded'
    'PreferencesMissingUsingDefaults {Theme} {WindowState}' = 'PreferencesMissingUsingDefaults'
    'PreferencesLoadError {LoadStatus} {ErrorCode} {JsonPath} {PreferencesPath} {Detail}' = 'PreferencesLoadError'
    'PreferencesSaved {Theme} {WindowState}' = 'PreferencesSaved'
    'PreferencesRecoveredFromInvalid {BackupPath}' = 'PreferencesRecoveredFromInvalid'
    'PreferencesSaveFailed {ErrorCode} {Detail}' = 'PreferencesSaveFailed'
    'PreferencesUnavailableUsingDefaults {Reason}' = 'PreferencesUnavailableUsingDefaults'
    'PreferencesSaveUnavailable {Reason}' = 'PreferencesSaveUnavailable'
    'ThemePreferenceApplied {Theme}' = 'ThemePreferenceApplied'
    'ThemePreferenceApplyFailed {Theme}' = 'ThemePreferenceApplyFailed'
    'ApplicationExiting {ExitCode}' = 'ApplicationExiting'
    'StartupSummary {@StartupSummary} BackgroundWorkCount={BackgroundWorkCount}' = 'StartupSummary'
    'Unhandled UI exception; application will shut down' = 'UnhandledUiException'
    'Unhandled exception. IsTerminating={IsTerminating}' = 'UnhandledException'
    'Unhandled non-Exception object of type {ExceptionType}. IsTerminating={IsTerminating}' = 'UnhandledNonExceptionObject'
    'Unobserved task exception with {ExceptionCount} inner exception(s)' = 'UnobservedTaskException'
}

$script:EventFilter = @(
    $Event |
        ForEach-Object { $_ -split ',' } |
        ForEach-Object { $_.Trim() } |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
)
$script:MinimumLevelRank = $script:LevelRank[$Level]
$script:LogDirectory = $LogDirectory

function Translate-WithOriginal([hashtable]$Map, [string]$Value) {
    if ([string]::IsNullOrEmpty($Value)) {
        return ''
    }
    if ($Map.ContainsKey($Value)) {
        return '{0} [{1}]' -f $Map[$Value], $Value
    }
    return $Value
}

function Translate-ColorName([hashtable]$Map, [string]$Value) {
    if ([string]::IsNullOrEmpty($Value)) {
        return ''
    }
    if ($Map.ContainsKey($Value)) {
        return $Map[$Value]
    }
    return $Value
}

function Limit-Text([string]$Text, [int]$MaxLength = 220) {
    if ($null -eq $Text) {
        return ''
    }
    $oneLine = ($Text -replace '\s+', ' ').Trim()
    if ($oneLine.Length -le $MaxLength) {
        return $oneLine
    }
    return $oneLine.Substring(0, $MaxLength) + '…'
}

function Format-Ms($Value) {
    if ($null -eq $Value) {
        return '?'
    }
    return [string]::Format($invariant, '{0:F1} ms', [double]$Value)
}

function Get-PropText($Properties, [string]$Name) {
    if ($null -eq $Properties) {
        return ''
    }
    $property = $Properties.PSObject.Properties[$Name]
    if ($null -eq $property -or $null -eq $property.Value) {
        return ''
    }
    return [Convert]::ToString($property.Value, $invariant)
}

function Get-EventName([string]$Template) {
    if ($script:TemplateEventNames.ContainsKey($Template)) {
        return $script:TemplateEventNames[$Template]
    }
    $first = ($Template -split '\s+', 2)[0]
    if ($first -match '^[A-Za-z][A-Za-z0-9_]*$') {
        return $first
    }
    return $Template
}

function Format-LogTime([string]$Value) {
    if ([string]::IsNullOrWhiteSpace($Value)) {
        return ''
    }
    try {
        $parsed = [DateTimeOffset]::Parse($Value, $invariant, $roundtrip)
        return $parsed.ToLocalTime().ToString('yyyy-MM-dd HH:mm:ss', $invariant)
    }
    catch {
        return $Value
    }
}

function Convert-LogLine([string]$Line) {
    $trimmed = $Line.Trim()
    if ([string]::IsNullOrWhiteSpace($trimmed)) {
        return $null
    }
    try {
        $entry = $trimmed | ConvertFrom-Json -DateKind String -ErrorAction Stop
    }
    catch {
        Write-Warning ('跳过无法解析的日志行：{0}' -f (Limit-Text $trimmed 140))
        return $null
    }
    if ($null -eq $entry -or $null -eq $entry.MessageTemplate -or $null -eq $entry.Level) {
        Write-Warning ('跳过缺少关键字段的日志行：{0}' -f (Limit-Text $trimmed 140))
        return $null
    }
    $template = [string]$entry.MessageTemplate
    $levelName = [string]$entry.Level
    $rank = if ($script:LevelRank.ContainsKey($levelName)) { $script:LevelRank[$levelName] } else { -1 }
    return [pscustomobject]@{
        Raw = $trimmed
        Entry = $entry
        Template = $template
        EventName = Get-EventName $template
        Level = $levelName
        LevelRank = $rank
        Timestamp = Format-LogTime ([string]$entry.Timestamp)
    }
}

function Test-LogRecord($Record) {
    if ($Record.LevelRank -lt $script:MinimumLevelRank) {
        return $false
    }
    if ($script:EventFilter.Count -eq 0) {
        return $true
    }
    foreach ($wanted in $script:EventFilter) {
        if ([string]::Equals($wanted, $Record.EventName, [StringComparison]::OrdinalIgnoreCase)) {
            return $true
        }
    }
    return $false
}

function Get-LogSummary($Record) {
    $props = $Record.Entry.Properties
    switch ($Record.EventName) {
        'ApplicationStarting' {
            return '应用启动：{0} {1}' -f (Get-PropText $props 'ApplicationName'), (Get-PropText $props 'ApplicationVersion')
        }
        'FileLoggingInitialized' {
            return '文件日志已启用：{0}' -f (Get-PropText $props 'LogDirectory')
        }
        'FileLoggingUnavailable' {
            return '文件日志不可用，已降级为 Trace：{0}' -f (Limit-Text (Get-PropText $props 'Reason'))
        }
        'ConfigurationLoaded' {
            return '基础配置已加载：最低日志级别={0}' -f (Translate-ColorName $script:LevelZh (Get-PropText $props 'MinimumLevel'))
        }
        'ConfigurationMissingUsingDefaults' {
            return '未找到基础配置文件，使用默认值：最低日志级别={0}' -f (Translate-ColorName $script:LevelZh (Get-PropText $props 'MinimumLevel'))
        }
        'ConfigurationValidationError' {
            return '基础配置校验失败，已回退默认值（{0} @ {1}）：{2}' -f `
                (Translate-WithOriginal $script:ErrorCodeZh (Get-PropText $props 'ErrorCode')),
                (Get-PropText $props 'JsonPath'),
                (Limit-Text (Get-PropText $props 'Detail'))
        }
        'PreferencesLoaded' {
            return '已加载用户偏好：主题={0}，窗口={1}' -f `
                (Translate-WithOriginal $script:ThemeZh (Get-PropText $props 'Theme')),
                (Translate-WithOriginal $script:WindowStateZh (Get-PropText $props 'WindowState'))
        }
        'PreferencesMissingUsingDefaults' {
            return '未找到用户偏好，使用默认值：主题={0}，窗口={1}' -f `
                (Translate-WithOriginal $script:ThemeZh (Get-PropText $props 'Theme')),
                (Translate-WithOriginal $script:WindowStateZh (Get-PropText $props 'WindowState'))
        }
        'PreferencesLoadError' {
            return '用户偏好加载警告，本会话使用默认值（{0} @ {1}）：{2}' -f `
                (Translate-WithOriginal $script:ErrorCodeZh (Get-PropText $props 'ErrorCode')),
                (Get-PropText $props 'JsonPath'),
                (Limit-Text (Get-PropText $props 'Detail'))
        }
        'PreferencesSaved' {
            return '已保存用户偏好：主题={0}，窗口={1}' -f `
                (Translate-WithOriginal $script:ThemeZh (Get-PropText $props 'Theme')),
                (Translate-WithOriginal $script:WindowStateZh (Get-PropText $props 'WindowState'))
        }
        'PreferencesRecoveredFromInvalid' {
            return '损坏的偏好文件已备份，并写入新的有效偏好：{0}' -f (Get-PropText $props 'BackupPath')
        }
        'PreferencesSaveFailed' {
            return '用户偏好保存失败（{0}）：{1}' -f `
                (Translate-WithOriginal $script:ErrorCodeZh (Get-PropText $props 'ErrorCode')),
                (Limit-Text (Get-PropText $props 'Detail'))
        }
        'PreferencesSaveUnavailable' {
            return '用户偏好保存不可用：{0}' -f (Limit-Text (Get-PropText $props 'Reason'))
        }
        'PreferencesUnavailableUsingDefaults' {
            return '用户数据目录不可用，使用默认偏好且无法保存：{0}' -f (Limit-Text (Get-PropText $props 'Reason'))
        }
        'ThemePreferenceApplied' {
            return '已应用保存的主题：{0}' -f (Translate-WithOriginal $script:ThemeZh (Get-PropText $props 'Theme'))
        }
        'ThemePreferenceApplyFailed' {
            return '应用保存的主题失败：{0}' -f (Translate-WithOriginal $script:ThemeZh (Get-PropText $props 'Theme'))
        }
        'ApplicationExiting' {
            return '应用退出：退出码={0}' -f (Get-PropText $props 'ExitCode')
        }
        'StartupSummary' {
            $summary = $props.StartupSummary
            if ($null -eq $summary) {
                return '启动完成（缺少 StartupSummary 字段）'
            }
            $workCount = Get-PropText $props 'BackgroundWorkCount'
            return '启动完成：T0→T1 首帧 {0}，T0→T2 界面就绪 {1}；配置 {2}，容器 {3}，Shell {4}，后台工作数={5}' -f `
                (Format-Ms (Get-PropText $summary 'T0ToT1Ms')),
                (Format-Ms (Get-PropText $summary 'T0ToT2Ms')),
                (Format-Ms (Get-PropText $summary 'ConfigurationCompletedMs')),
                (Format-Ms (Get-PropText $summary 'ContainerRegisteredMs')),
                (Format-Ms (Get-PropText $summary 'ShellConstructedMs')),
                $workCount
        }
        'UnhandledUiException' {
            return '界面出现未处理异常，应用即将关闭（详情用 -Details 查看）'
        }
        'UnhandledException' {
            return '未处理的异常（是否终止：{0}）' -f (Get-PropText $props 'IsTerminating')
        }
        'UnhandledNonExceptionObject' {
            return '未处理的非 Exception 对象：{0}（是否终止：{1}）' -f `
                (Get-PropText $props 'ExceptionType'), (Get-PropText $props 'IsTerminating')
        }
        'UnobservedTaskException' {
            return '未观察的任务异常：{0} 个内部异常' -f (Get-PropText $props 'ExceptionCount')
        }
        default {
            return '未识别事件 {0}：{1}' -f $Record.EventName, (Limit-Text ([string]$Record.Entry.RenderedMessage))
        }
    }
}

function Write-LogText([string]$Text, [string]$LevelName) {
    if ($NoColor) {
        Write-Output $Text
        return
    }
    $color = if ($script:LevelColors.ContainsKey($LevelName)) { $script:LevelColors[$LevelName] } else { 'Gray' }
    Write-Host $Text -ForegroundColor $color
}

function Write-DetailText([string]$Text) {
    if ($NoColor) {
        Write-Output $Text
        return
    }
    Write-Host $Text -ForegroundColor DarkGray
}

function Write-Status([string]$Text) {
    Write-Host $Text -ForegroundColor DarkGray
}

function Convert-FieldValue($Value) {
    if ($null -eq $Value) {
        return 'null'
    }
    if ($Value -is [string]) {
        return $Value
    }
    if ($Value -is [ValueType]) {
        return [Convert]::ToString($Value, $invariant)
    }
    return ($Value | ConvertTo-Json -Compress -Depth 6)
}

function Write-LogRecord($Record) {
    $levelTitle = Translate-ColorName $script:LevelZh $Record.Level
    if ([string]::IsNullOrEmpty($levelTitle)) {
        $levelTitle = $Record.Level
    }
    $line = '{0} [{1}] {2}' -f $Record.Timestamp, $levelTitle, (Get-LogSummary $Record)
    Write-LogText $line $Record.Level

    if (-not $Details) {
        return
    }

    $entry = $Record.Entry
    Write-DetailText ('    事件：{0}  |  原始级别：{1}  |  UTC：{2}' -f `
        $Record.EventName, $Record.Level, (Get-PropText $entry.Properties 'UtcTimestamp'))
    foreach ($exceptionName in @('Exception', 'Exceptions')) {
        $exceptionProperty = $entry.PSObject.Properties[$exceptionName]
        if ($null -ne $exceptionProperty -and $null -ne $exceptionProperty.Value) {
            $exceptionText = [string]$exceptionProperty.Value
            if (-not [string]::IsNullOrWhiteSpace($exceptionText)) {
                Write-DetailText '    异常：'
                foreach ($exceptionLine in ($exceptionText -split '\r?\n')) {
                    Write-DetailText ('      ' + $exceptionLine)
                }
            }
        }
    }
    $props = $entry.Properties
    if ($null -ne $props) {
        foreach ($property in $props.PSObject.Properties) {
            if ($property.Name -in @('UtcTimestamp', '_typeTag')) {
                continue
            }
            if ($property.Name -eq 'StartupSummary' -and $null -ne $property.Value -and $property.Value -is [pscustomobject]) {
                foreach ($summaryProperty in $property.Value.PSObject.Properties) {
                    if ($summaryProperty.Name -eq '_typeTag') {
                        continue
                    }
                    Write-DetailText ('    字段 StartupSummary.{0} = {1}' -f `
                        $summaryProperty.Name, (Convert-FieldValue $summaryProperty.Value))
                }
                continue
            }
            Write-DetailText ('    字段 {0} = {1}' -f $property.Name, (Convert-FieldValue $property.Value))
        }
    }
    Write-DetailText ('    原始 JSON：' + $Record.Raw)
}

function Get-LogFiles {
    if (-not (Test-Path -LiteralPath $script:LogDirectory -PathType Container)) {
        return @()
    }
    return @(Get-ChildItem -LiteralPath $script:LogDirectory -File -Filter 'forgeline-*.log' -ErrorAction SilentlyContinue | Sort-Object Name)
}

function Read-SharedBytesFrom([string]$Path, [long]$Offset) {
    $stream = [System.IO.File]::Open(
        $Path,
        [System.IO.FileMode]::Open,
        [System.IO.FileAccess]::Read,
        [System.IO.FileShare]::ReadWrite)
    try {
        if ($Offset -gt 0) {
            [void]$stream.Seek($Offset, [System.IO.SeekOrigin]::Begin)
        }
        $memory = [System.IO.MemoryStream]::new()
        try {
            $stream.CopyTo($memory)
            return ,$memory.ToArray()
        }
        finally {
            $memory.Dispose()
        }
    }
    finally {
        $stream.Dispose()
    }
}

function Get-LastNewlineIndex([byte[]]$Bytes) {
    for ($i = $Bytes.Length - 1; $i -ge 0; $i--) {
        if ($Bytes[$i] -eq 10) {
            return $i
        }
    }
    return -1
}

if (-not (Test-Path -LiteralPath $script:LogDirectory -PathType Container)) {
    if (-not $Follow) {
        Write-Warning ('日志目录不存在：{0}' -f $script:LogDirectory)
        return
    }
    Write-Status ('等待日志目录出现：{0}' -f $script:LogDirectory)
}

$offsets = @{}
$initialRecords = [System.Collections.Generic.List[object]]::new()
foreach ($file in @(Get-LogFiles)) {
    $bytes = Read-SharedBytesFrom $file.FullName 0
    $lastNewline = Get-LastNewlineIndex $bytes
    if ($lastNewline -ge 0) {
        $text = [System.Text.Encoding]::UTF8.GetString($bytes, 0, $lastNewline + 1)
        foreach ($line in ($text -split "`n")) {
            $record = Convert-LogLine ($line.TrimEnd([char]13))
            if ($null -ne $record) {
                $initialRecords.Add($record)
            }
        }
        $offsets[$file.FullName] = [long]($lastNewline + 1)
    }
    else {
        $offsets[$file.FullName] = [long]0
    }
}

$matching = @($initialRecords | Where-Object { Test-LogRecord $_ })
if ($Tail -gt 0 -and $matching.Count -gt $Tail) {
    $matching = @($matching | Select-Object -Last $Tail)
}
if ($Tail -eq 0) {
    $matching = @()
}

foreach ($record in $matching) {
    Write-LogRecord $record
}
if ($matching.Count -eq 0 -and -not $Follow) {
    Write-Status '没有匹配的日志记录。'
}

if (-not $Follow) {
    return
}

Write-Status ('正在跟踪新日志：{0}（按 Ctrl+C 停止）' -f $script:LogDirectory)
while ($true) {
    Start-Sleep -Milliseconds 250
    $currentPaths = @{}
    foreach ($file in @(Get-LogFiles)) {
        $path = $file.FullName
        $currentPaths[$path] = $true
        if (-not $offsets.ContainsKey($path)) {
            $offsets[$path] = [long]0
        }
        $offset = [long]$offsets[$path]
        $length = [long]$file.Length
        if ($length -lt $offset) {
            $offset = [long]0
            $offsets[$path] = [long]0
        }
        if ($length -le $offset) {
            continue
        }
        $chunk = Read-SharedBytesFrom $path $offset
        if ($chunk.Length -eq 0) {
            continue
        }
        $lastNewline = Get-LastNewlineIndex $chunk
        if ($lastNewline -lt 0) {
            continue
        }
        $text = [System.Text.Encoding]::UTF8.GetString($chunk, 0, $lastNewline + 1)
        $offsets[$path] = [long]($offset + $lastNewline + 1)
        foreach ($line in ($text -split "`n")) {
            $record = Convert-LogLine ($line.TrimEnd([char]13))
            if ($null -ne $record -and (Test-LogRecord $record)) {
                Write-LogRecord $record
            }
        }
    }
    foreach ($oldPath in @($offsets.Keys)) {
        if (-not $currentPaths.ContainsKey($oldPath)) {
            $offsets.Remove($oldPath)
        }
    }
}
