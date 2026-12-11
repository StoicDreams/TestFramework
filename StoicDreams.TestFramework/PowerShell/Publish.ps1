<#
.SYNOPSIS
Prepares a commit of Test Framework: updates its NuGet dependencies, runs its tests, and then increments its version.

.DESCRIPTION
Select this script in Task Proxy's Git Controller (Run Before Commit) to run it before every commit. If any step fails,
the commit is cancelled.

Only changes to its code count: files in .taskproxy/ and StoicDreams.TestFramework/PowerShell/, and Markdown files,
change no version.
StoicDreams.TestFramework and StoicDreams.TestFramework.Blazor share one version: PreBuild.ps1 increments it, and
PostBuild.ps1 copies it to the Blazor project and to the local projects and READMEs that reference either package.
Pushing the commit to main publishes both packages to NuGet.

.PARAMETER Version
Which part of the version to increment (patch, minor or major).

.PARAMETER All
Run every step whatever changed.

.PARAMETER DryRun
Only report the changed files and the steps that would run. Changes nothing.

.PARAMETER SkipDependencyUpdate
Do not run dotnet package update, so the projects keep the package versions they reference.

.PARAMETER SkipTests
Do not run the tests.

.PARAMETER SkipIncrementVersion
Leave the version as it is.
#>
[CmdletBinding()]
param(
    [ValidateSet('patch', 'minor', 'major')]
    [string]$Version = 'patch',
    [switch]$All,
    [switch]$DryRun,
    [switch]$SkipDependencyUpdate,
    [switch]$SkipTests,
    [switch]$SkipIncrementVersion
)
$ErrorActionPreference = 'Stop'

# A Publish that fails leaves everything it printed in .logs (which git ignores), so the failure can be read after the
# terminal is gone. Each Publish starts by clearing the logs before it, and one that passes leaves none.
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$publishLogs = Join-Path $root '.logs'
if (Test-Path -LiteralPath $publishLogs) { Get-ChildItem -LiteralPath $publishLogs -Force | Remove-Item -Recurse -Force }
$null = New-Item -ItemType Directory -Force -Path $publishLogs
$publishLog = Join-Path $publishLogs ('publish-{0:yyyy-MM-dd-HHmmss}.log' -f (Get-Date))
$null = Start-Transcript -LiteralPath $publishLog -UseMinimalHeader
# While the log is kept, PowerShell takes what programs print to stderr (dotnet's progress, git's notes) for errors
# and shows it red. Show it plain; a real failure stops at the trap, which shows red again.
$publishErrorStyle = $PSStyle.Formatting.Error
$PSStyle.Formatting.Error = ''
trap {
    $PSStyle.Formatting.Error = $publishErrorStyle
    $null = Stop-Transcript
    Add-Content -LiteralPath $publishLog -Value ($_ | Out-String)
    Write-Host "Publish failed. What it printed is in $publishLog" -ForegroundColor Red
    break
}
function Complete-PublishLog {
    $PSStyle.Formatting.Error = $publishErrorStyle
    $null = Stop-Transcript
    Remove-Item -LiteralPath $publishLog -Force -ErrorAction SilentlyContinue
}

# Some steps clear the screen when they start, which would hide what the earlier steps did.
function Clear-Host { }

# $Passes: the exit codes that mean the step worked (dotnet package update exits 2 when nothing needed updating).
function Invoke-Check([string]$Name, [scriptblock]$Command, [int[]]$Passes = @(0)) {
    Write-Host "== $Name" -ForegroundColor Cyan
    if ($DryRun) { return }
    # (Back with Set-Location -LiteralPath: Pop-Location reads [ ] in a folder's name as a wildcard, 2026-12-10)
    $startedIn = (Get-Location).ProviderPath
    Set-Location -LiteralPath $root
    # The exit code is checked here, against $Passes: Task Proxy's Run Before Commit turns this on, which made any
    # exit code but 0 stop Publish ("a command failed with exit code 2", 2026-12-11).
    $PSNativeCommandUseErrorActionPreference = $false
    try {
        $global:LASTEXITCODE = 0
        # (Its errors are read with its output, as text: a program's stderr run in a script block was written to the
        # log twice, 2026-12-08)
        & ([scriptblock]::Create("$Command 2>&1")) | ForEach-Object { "$_" } | Out-Host
        if ($LASTEXITCODE -notin $Passes) { throw "$Name failed with exit code $LASTEXITCODE." }
        $global:LASTEXITCODE = 0
    }
    finally {
        Set-Location -LiteralPath $startedIn
    }
}

# The files this commit changes, as git reports them (read only: --no-optional-locks keeps git status from refreshing
# the index), leaving out what changes no version.
function Get-CodeChanges {
    $global:LASTEXITCODE = 0
    $raw = git -C $root --no-optional-locks status --porcelain=v1 -z --untracked-files=all
    if ($LASTEXITCODE) { throw "git status failed with exit code $LASTEXITCODE." }
    $fields = ($raw -join "`0").Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)
    $files = @()
    for ($i = 0; $i -lt $fields.Count; $i++) {
        $status = $fields[$i].Substring(0, 2)
        $path = $fields[$i].Substring(3)
        # (A rename or copy is followed by the path it came from)
        if ($status -match '[RC]') { $i++ }
        $files += $path
    }
    return @($files | Where-Object { $_ -notmatch '^(\.taskproxy|StoicDreams\.TestFramework/PowerShell)/' -and $_ -notmatch '\.md$' })
}

$changes = @(Get-CodeChanges)
$changes | ForEach-Object { Write-Host "  $_" -ForegroundColor DarkGray }
if (-not $All -and -not $changes.Count) {
    Write-Host 'No code changed, so no version change.' -ForegroundColor Yellow
    Complete-PublishLog
    Write-Host 'Ready to commit.' -ForegroundColor Green
    return
}
# First, so the tests use the updated dependencies (security fixes such as the ones Dependabot reports).
if (-not $SkipDependencyUpdate) {
    Invoke-Check "Update Test Framework's NuGet dependencies" { dotnet package update --project StoicDreams.TestFramework.slnx } -Passes 0, 2
}
# In Release, as GitHub Actions builds and packs it.
if (-not $SkipTests) {
    Invoke-Check "Run Test Framework's tests" { dotnet test --solution StoicDreams.TestFramework.slnx --configuration Release }
}
# Last, once everything has passed, so a Publish that fails leaves the version alone.
if (-not $SkipIncrementVersion) {
    Write-Host "== Increment Test Framework's $Version version" -ForegroundColor Cyan
    if (-not $DryRun) {
        $arguments = @{}
        if ($Version -eq 'major') { $arguments.major = $true }
        if ($Version -eq 'minor') { $arguments.minor = $true }
        & (Join-Path $PSScriptRoot 'PreBuild.ps1') @arguments
        & (Join-Path $PSScriptRoot 'PostBuild.ps1')
    }
}
Complete-PublishLog
Write-Host 'Ready to commit.' -ForegroundColor Green
