[CmdletBinding()]
param(
    [switch]$SkipRemote
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$script:failures = 0
$script:warnings = 0

function Write-Ok([string]$Message) {
    Write-Host "[ OK ] $Message" -ForegroundColor Green
}

function Write-Warn([string]$Message) {
    $script:warnings++
    Write-Host "[WARN] $Message" -ForegroundColor Yellow
}

function Write-Fail([string]$Message) {
    $script:failures++
    Write-Host "[FAIL] $Message" -ForegroundColor Red
}

Write-Host "ForgeLine environment check"
Write-Host "Repository: $repoRoot"

$git = Get-Command git -ErrorAction SilentlyContinue
if ($null -eq $git) {
    Write-Fail "Git is not on PATH. Install Git for Windows, then reopen the terminal."
}
else {
    $gitVersion = (& git --version 2>&1 | Out-String).Trim()
    Write-Ok $gitVersion
}

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if ($null -eq $dotnet) {
    Write-Fail "dotnet is not on PATH. Install the .NET SDK 10.0.4xx, then reopen the terminal."
}
else {
    $dotnetVersion = (& dotnet --version 2>&1 | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $dotnetVersion -notmatch '^10\.0\.(\d+)') {
        Write-Fail "SDK '$dotnetVersion' does not satisfy global.json (10.0.4xx). Run 'dotnet --info' and install the .NET SDK 10.0.4xx."
    }
    elseif ([int]$Matches[1] -lt 400) {
        Write-Fail "SDK $dotnetVersion is older than the pinned 10.0.401 feature band. Install .NET SDK 10.0.4xx or newer."
    }
    else {
        Write-Ok "dotnet SDK $dotnetVersion (global.json pin: 10.0.401, rollForward: latestFeature)"
    }
}

if ($null -ne $git -and (Test-Path -LiteralPath (Join-Path $repoRoot '.git'))) {
    $top = (& git -C $repoRoot rev-parse --show-toplevel 2>$null | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($top)) {
        Write-Fail "Cannot determine the Git repository root."
    }
    else {
        $expected = (Resolve-Path -LiteralPath $repoRoot).Path.TrimEnd('\', '/')
        $actual = (Resolve-Path -LiteralPath $top).Path.TrimEnd('\', '/')
        if (-not [StringComparer]::OrdinalIgnoreCase.Equals($expected, $actual)) {
            Write-Warn "This script is inside '$actual', not the expected repository root."
        }
        else {
            Write-Ok "Git repository root matches this ForgeLine checkout."
        }
    }

    $origin = (& git -C $repoRoot remote get-url origin 2>$null | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($origin)) {
        Write-Fail "No 'origin' remote. Expected git@github.com:lhfzys/forgeline-scaffold.git."
    }
    elseif ($origin -notmatch 'forgeline-scaffold(\.git)?$') {
        Write-Warn "origin is '$origin' (expected the ForgeLine scaffold repository)."
    }
    else {
        Write-Ok "origin = $origin"
    }

    $branch = (& git -C $repoRoot branch --show-current 2>$null | Out-String).Trim()
    if ($branch -eq 'main') {
        Write-Ok "Current branch is main."
    }
    else {
        Write-Warn "Current branch is '$branch' (main is the integration branch)."
    }

    $dirty = @(& git -C $repoRoot status --porcelain 2>$null)
    if ($dirty.Count -eq 0) {
        Write-Ok "Working tree is clean."
    }
    else {
        Write-Warn "Working tree has uncommitted changes; review them before pulling or switching computers."
    }

    if (-not $SkipRemote -and -not [string]::IsNullOrWhiteSpace($origin)) {
        $oldPrompt = $env:GIT_TERMINAL_PROMPT
        $oldSsh = $env:GIT_SSH_COMMAND
        try {
            $env:GIT_TERMINAL_PROMPT = '0'
            $env:GIT_SSH_COMMAND = 'ssh -o BatchMode=yes -o StrictHostKeyChecking=accept-new -o ConnectTimeout=12'
            $remoteResult = & git -C $repoRoot ls-remote --heads origin 2>&1 | Out-String
            if ($LASTEXITCODE -eq 0) {
                Write-Ok "origin is reachable (SSH authentication succeeded)."
            }
            else {
                Write-Warn "Cannot reach origin with the current SSH setup. Configure a per-machine key and add its public key to GitHub; see docs/ENVIRONMENT.md. Use -SkipRemote for an offline check."
            }
        }
        finally {
            $env:GIT_TERMINAL_PROMPT = $oldPrompt
            $env:GIT_SSH_COMMAND = $oldSsh
        }
    }
    elseif ($SkipRemote) {
        Write-Warn "Remote connectivity check skipped (-SkipRemote)."
    }
}
else {
    Write-Fail "This folder is not a Git checkout (.git is missing). Clone the ForgeLine repository instead of copying a folder."
}

Write-Host ""
if ($script:failures -gt 0) {
    Write-Host "Result: FAILED ($($script:failures) failure(s), $($script:warnings) warning(s))." -ForegroundColor Red
    exit 1
}

Write-Host "Result: READY ($($script:warnings) warning(s)). Next: read docs/DEVELOPMENT_PLAN.md." -ForegroundColor Green
exit 0
