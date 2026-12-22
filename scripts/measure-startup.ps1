# Requires PowerShell 7.5+ (uses ConvertFrom-Json -DateKind String).
[CmdletBinding()]
param(
    [ValidateRange(10, 100)]
    [int]$Runs = 12,

    [ValidateRange(0, 10)]
    [int]$WarmupRuns = 1,

    [string]$Executable = '',

    [string]$OutputPath = '',

    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($Executable)) {
    $Executable = Join-Path $repoRoot 'artifacts\bin\ForgeLine.Desktop\release\ForgeLine.Desktop.exe'
}
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $repoRoot 'artifacts\startup-baseline\warm-startup.json'
}

if (-not $SkipBuild) {
    Push-Location $repoRoot
    try {
        & dotnet build ForgeLine.slnx -c Release --nologo
        if ($LASTEXITCODE -ne 0) {
            throw "Release build failed with exit code $LASTEXITCODE."
        }
    }
    finally {
        Pop-Location
    }
}

if (-not (Test-Path -LiteralPath $Executable -PathType Leaf)) {
    throw "Release executable not found: $Executable. Build ForgeLine.Desktop Release first."
}
$executablePath = (Resolve-Path -LiteralPath $Executable).Path
$executableDirectory = Split-Path -Parent $executablePath
$logDirectory = Join-Path $env:LOCALAPPDATA 'ForgeLine\Logs'
$preferencesPath = Join-Path $env:LOCALAPPDATA 'ForgeLine\preferences.json'
$preferencesExisted = Test-Path -LiteralPath $preferencesPath -PathType Leaf
$preferencesBefore = if ($preferencesExisted) { [System.IO.File]::ReadAllBytes($preferencesPath) } else { $null }
$invariant = [System.Globalization.CultureInfo]::InvariantCulture
$roundtrip = [System.Globalization.DateTimeStyles]::RoundtripKind

function Read-SharedText([string]$Path) {
    $stream = [System.IO.File]::Open(
        $Path,
        [System.IO.FileMode]::Open,
        [System.IO.FileAccess]::Read,
        [System.IO.FileShare]::ReadWrite)
    try {
        $memory = [System.IO.MemoryStream]::new()
        try {
            $stream.CopyTo($memory)
            return [System.Text.Encoding]::UTF8.GetString($memory.ToArray())
        }
        finally {
            $memory.Dispose()
        }
    }
    finally {
        $stream.Dispose()
    }
}

function Get-SummaryRecords {
    if (-not (Test-Path -LiteralPath $logDirectory -PathType Container)) {
        return @()
    }

    $records = [System.Collections.Generic.List[object]]::new()
    $logFiles = @(Get-ChildItem -LiteralPath $logDirectory -File -Filter 'forgeline-*.log' -ErrorAction SilentlyContinue)
    foreach ($file in $logFiles) {
        $text = Read-SharedText $file.FullName
        foreach ($line in ($text -split "`n")) {
            if ([string]::IsNullOrWhiteSpace($line)) {
                continue
            }
            if ($line -notmatch '"MessageTemplate":"StartupSummary ') {
                continue
            }

            # Keep ISO timestamps as strings: ConvertFrom-Json otherwise turns them
            # into DateTime values and can lose/skew their original UTC offset.
            $entry = $line | ConvertFrom-Json -DateKind String
            $summary = $entry.Properties.StartupSummary
            if ($null -eq $summary) {
                continue
            }

            $records.Add([pscustomobject]@{
                T0Key = [string]$summary.T0StartedAtUtc
                EventUtc = [DateTimeOffset]::Parse(
                    [string]$entry.Properties.UtcTimestamp,
                    $invariant,
                    $roundtrip)
                Summary = $summary
                BackgroundWorkCount = [int]$entry.Properties.BackgroundWorkCount
            })
        }
    }

    return $records.ToArray()
}

function Get-Percentile([double[]]$Values, [double]$Percentile) {
    $sorted = @($Values | Sort-Object)
    if ($sorted.Count -eq 0) {
        return $null
    }

    $position = ($sorted.Count - 1) * $Percentile
    $lower = [int][Math]::Floor($position)
    $upper = [int][Math]::Ceiling($position)
    if ($lower -eq $upper) {
        return [double]$sorted[$lower]
    }

    $lowerValue = [double]$sorted[$lower]
    $upperValue = [double]$sorted[$upper]
    return $lowerValue + (($upperValue - $lowerValue) * ($position - $lower))
}

function Invoke-MeasuredLaunch {
    param(
        [int]$Index,
        [System.Collections.Generic.HashSet[string]]$KnownT0
    )

    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $executablePath
    $startInfo.WorkingDirectory = $executableDirectory
    $startInfo.UseShellExecute = $false

    $preStartUtc = [DateTimeOffset]::UtcNow
    $process = [System.Diagnostics.Process]::Start($startInfo)
    if ($null -eq $process) {
        throw "Could not start $executablePath."
    }

    try {
        $found = $null
        $deadline = [DateTime]::UtcNow.AddSeconds(30)
        while ([DateTime]::UtcNow -lt $deadline) {
            Start-Sleep -Milliseconds 25
            if ($process.HasExited) {
                throw "ForgeLine exited before StartupSummary (exit code $($process.ExitCode), run $Index)."
            }

            $newRecords = @(Get-SummaryRecords | Where-Object { -not $KnownT0.Contains($_.T0Key) })
            if ($newRecords.Count -gt 0) {
                $found = $newRecords[0]
                break
            }
        }

        if ($null -eq $found) {
            throw "Timed out waiting for StartupSummary (run $Index)."
        }

        [void]$KnownT0.Add($found.T0Key)
        $summary = $found.Summary
        $t0StartedAtUtc = [DateTimeOffset]::Parse([string]$summary.T0StartedAtUtc, $invariant, $roundtrip)
        $externalStartToT0Ms = ($t0StartedAtUtc - $preStartUtc).TotalMilliseconds
        $externalStartToT2Ms = ($found.EventUtc - $preStartUtc).TotalMilliseconds
        if ($externalStartToT0Ms -lt 0 -or $externalStartToT2Ms -lt $externalStartToT0Ms) {
            throw "Derived external timings are invalid (external->T0 $externalStartToT0Ms ms, external->T2 $externalStartToT2Ms ms)."
        }
        if ([double]$summary.T0ToT1Ms -le 0 -or [double]$summary.T0ToT2Ms -lt [double]$summary.T0ToT1Ms) {
            throw "In-process startup timings are invalid (run $Index)."
        }

        $sample = [pscustomobject][ordered]@{
            index = $Index
            t0StartedAtUtc = [string]$summary.T0StartedAtUtc
            externalStartToT0Ms = [Math]::Round($externalStartToT0Ms, 3)
            externalStartToT2Ms = [Math]::Round($externalStartToT2Ms, 3)
            t0ToT1Ms = [double]$summary.T0ToT1Ms
            t0ToT2Ms = [double]$summary.T0ToT2Ms
            configurationCompletedMs = [double]$summary.ConfigurationCompletedMs
            loggingStartedMs = [double]$summary.LoggingStartedMs
            preferencesCompletedMs = [double]$summary.PreferencesCompletedMs
            appInitializedMs = [double]$summary.AppInitializedMs
            containerRegisteredMs = [double]$summary.ContainerRegisteredMs
            themeAppliedMs = [double]$summary.ThemeAppliedMs
            shellConstructedMs = [double]$summary.ShellConstructedMs
            backgroundCompletedMs = [double]$summary.BackgroundCompletedMs
            firstFrameVisibleMs = [double]$summary.FirstFrameVisibleMs
            interfaceReadyMs = [double]$summary.InterfaceReadyMs
            backgroundWorkCount = [int]$found.BackgroundWorkCount
        }

        $process.Refresh()
        if (-not $process.CloseMainWindow()) {
            throw "Could not request a graceful close (run $Index)."
        }
        if (-not $process.WaitForExit(10000)) {
            throw "ForgeLine did not exit within 10 seconds after close (run $Index)."
        }
        if ($process.ExitCode -ne 0) {
            throw "ForgeLine exited with code $($process.ExitCode) (run $Index)."
        }

        return $sample
    }
    finally {
        if (-not $process.HasExited) {
            try {
                $process.Kill()
            }
            catch {
                Write-Warning "Could not kill ForgeLine while cleaning up: $($_.Exception.Message)"
            }
        }
    }
}

$metricNames = @(
    'externalStartToT0Ms',
    'externalStartToT2Ms',
    't0ToT1Ms',
    't0ToT2Ms',
    'configurationCompletedMs',
    'loggingStartedMs',
    'preferencesCompletedMs',
    'appInitializedMs',
    'containerRegisteredMs',
    'themeAppliedMs',
    'shellConstructedMs',
    'firstFrameVisibleMs',
    'interfaceReadyMs',
    'backgroundCompletedMs'
)

$warmups = [System.Collections.Generic.List[object]]::new()
$samples = [System.Collections.Generic.List[object]]::new()
$knownT0 = [System.Collections.Generic.HashSet[string]]::new()

try {
    foreach ($record in @(Get-SummaryRecords)) {
        [void]$knownT0.Add($record.T0Key)
    }

    Write-Host "ForgeLine startup sampling (Release, warm/process restart)"
    Write-Host "Executable: $executablePath"
    Write-Host "Warm-up runs: $WarmupRuns; measured runs: $Runs"

    for ($i = 1; $i -le $WarmupRuns; $i++) {
        $warmup = Invoke-MeasuredLaunch -Index $i -KnownT0 $knownT0
        $warmups.Add($warmup)
        Write-Host ("warm-up {0}: T0->T2 {1:N1} ms" -f $i, $warmup.t0ToT2Ms)
        Start-Sleep -Milliseconds 200
    }

    for ($i = 1; $i -le $Runs; $i++) {
        $sample = Invoke-MeasuredLaunch -Index $i -KnownT0 $knownT0
        $samples.Add($sample)
        Write-Host ("sample {0}/{1}: T0->T1 {2:N1} ms, T0->T2 {3:N1} ms, external->T2 {4:N1} ms" -f `
            $i, $Runs, $sample.t0ToT1Ms, $sample.t0ToT2Ms, $sample.externalStartToT2Ms)
        Start-Sleep -Milliseconds 200
    }

    $statistics = [ordered]@{}
    foreach ($name in $metricNames) {
        $values = [double[]]@($samples | ForEach-Object { [double]$_.PSObject.Properties[$name].Value })
        $statistics[$name] = [ordered]@{
            count = $values.Count
            min = [Math]::Round(($values | Measure-Object -Minimum).Minimum, 3)
            p50 = [Math]::Round((Get-Percentile $values 0.50), 3)
            p95 = [Math]::Round((Get-Percentile $values 0.95), 3)
            max = [Math]::Round(($values | Measure-Object -Maximum).Maximum, 3)
        }
    }

    $operatingSystem = Get-CimInstance -ClassName Win32_OperatingSystem
    $processor = Get-CimInstance -ClassName Win32_Processor | Select-Object -First 1
    $preferencesInfo = 'not present'
    if ($preferencesExisted) {
        try {
            $parsedPreferences = [System.IO.File]::ReadAllText($preferencesPath) | ConvertFrom-Json
            $preferencesInfo = [ordered]@{
                theme = [string]$parsedPreferences.theme
                windowState = [string]$parsedPreferences.window.state
                width = [double]$parsedPreferences.window.width
                height = [double]$parsedPreferences.window.height
            }
        }
        catch {
            $preferencesInfo = 'present but not parsed'
        }
    }

    $executableForReport = if ($executablePath.StartsWith($repoRoot, [StringComparison]::OrdinalIgnoreCase)) {
        [System.IO.Path]::GetRelativePath($repoRoot, $executablePath)
    }
    else {
        $executablePath
    }

    $metadata = [ordered]@{
        measuredAtUtc = [DateTime]::UtcNow.ToString('o')
        measurement = 'warm-process-restart'
        note = 'Warm means the process exits and a new process is launched. System reboot/cold start was not measured.'
        runs = $Runs
        warmupRuns = $WarmupRuns
        executable = $executableForReport
        executableSha256 = (Get-FileHash -LiteralPath $executablePath -Algorithm SHA256).Hash
        executableLastWriteTimeUtc = (Get-Item -LiteralPath $executablePath).LastWriteTimeUtc.ToString('o')
        buildConfiguration = 'Release'
        osCaption = [string]$operatingSystem.Caption
        osVersion = [string]$operatingSystem.Version
        osBuildNumber = [string]$operatingSystem.BuildNumber
        cpuName = [string]$processor.Name
        logicalProcessors = [int]$processor.NumberOfLogicalProcessors
        physicalMemoryGB = [Math]::Round($operatingSystem.TotalVisibleMemorySize / 1MB, 2)
        dotnetSdk = (& dotnet --version 2>$null | Out-String).Trim()
        powershell = $PSVersionTable.PSVersion.ToString()
        logDirectory = '%LOCALAPPDATA%\ForgeLine\Logs'
        preferences = $preferencesInfo
        percentileMethod = 'Linear interpolation between closest ranks (position=(n-1)*p); p95 is not nearest-rank.'
        timings = 'T0 = StartupTimer construction in App object; T1 = first ContentRendered; T2 = T1 + initial Overview navigation success, ApplicationIdle. ExternalStart* uses wall-clock UTC just before Process.Start; it includes OS process creation/host/JIT and is approximate.'
    }

    $report = [ordered]@{
        schemaVersion = 1
        kind = 'forgeline-startup-baseline'
        metadata = $metadata
        warmupSamples = $warmups.ToArray()
        samples = $samples.ToArray()
        statistics = $statistics
    }

    $outputDirectory = Split-Path -Parent $OutputPath
    if (-not [string]::IsNullOrWhiteSpace($outputDirectory)) {
        [void][System.IO.Directory]::CreateDirectory($outputDirectory)
    }
    $report | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $OutputPath -Encoding utf8

    Write-Host ''
    Write-Host 'Summary (milliseconds):'
    foreach ($name in @('externalStartToT0Ms', 'externalStartToT2Ms', 't0ToT1Ms', 't0ToT2Ms')) {
        $stats = $statistics[$name]
        Write-Host ("  {0,-24} p50={1,9:N1}  p95={2,9:N1}  min={3,9:N1}  max={4,9:N1}" -f `
            $name, $stats.p50, $stats.p95, $stats.min, $stats.max)
    }
    Write-Host "Report written to: $OutputPath"
}
finally {
    try {
        if ($preferencesExisted) {
            [System.IO.File]::WriteAllBytes($preferencesPath, $preferencesBefore)
        }
        elseif (Test-Path -LiteralPath $preferencesPath) {
            Remove-Item -LiteralPath $preferencesPath -Force
        }
    }
    catch {
        Write-Warning "Could not restore preferences after sampling: $($_.Exception.Message)"
    }
}
