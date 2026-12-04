#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Revision,
    [string]$FromRevision,
    [string]$EditorPath,
    [switch]$LegacyUpgrade,
    [switch]$Compatibility
)

$ErrorActionPreference = 'Stop'
$repository = 'https://github.com/9ikii5ec/OpenGameCore.git'
if ($LegacyUpgrade -and -not $FromRevision) { throw 'LegacyUpgrade requires FromRevision.' }
if ($Compatibility -and $FromRevision) { throw 'Run Compatibility and FromRevision separately.' }
if ($Compatibility -and -not $IsWindows) { throw 'Compatibility builds and runs a Windows standalone player.' }
$env:OGC_CHECK_LEGACY = if ($LegacyUpgrade) { '1' } else { '0' }
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$versionLine = Get-Content -LiteralPath (Join-Path $root 'ProjectSettings/ProjectVersion.txt') -TotalCount 1
$editorVersion = ($versionLine -split ':\s+', 2)[1]
if (-not $EditorPath) {
    $editors = unity editors --installed --format json | ConvertFrom-Json
    $EditorPath = ($editors.data.items | Where-Object version -eq $editorVersion | Select-Object -First 1).location
    if (-not $EditorPath) { throw "Unity $editorVersion is not installed." }
}

$env:OGC_CHECK_ID = 'ReleaseCheck-' + [Guid]::NewGuid().ToString('N')
$run = Join-Path $root ('Artifacts/ReleaseChecks/' + $env:OGC_CHECK_ID)
$project = Join-Path $run 'Project'
$packageDirectory = Join-Path $project 'Packages'
$editorDirectory = Join-Path $project 'Assets/Editor'
$testsDirectory = Join-Path $project 'Assets/Tests'
$settingsDirectory = Join-Path $project 'ProjectSettings'
New-Item -ItemType Directory -Force $packageDirectory,$editorDirectory,$testsDirectory,$settingsDirectory | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Install.cs') -Destination $editorDirectory
if ($Compatibility) {
    $env:OGC_CHECK_CONTRACT_BASELINE = Join-Path $PSScriptRoot 'Contracts'
    $env:OGC_CHECK_CONTRACT_OUTPUT = $run
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Compatibility.cs'),
        (Join-Path $env:OGC_CHECK_CONTRACT_BASELINE 'ContractCheck.cs') -Destination $editorDirectory
} else {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'PlayMode.cs'),(Join-Path $PSScriptRoot 'PlayMode.asmdef'),
        (Join-Path $PSScriptRoot 'LegacySlotPlayMode.cs'),(Join-Path $PSScriptRoot 'ReleaseCheckSaveParticipant.cs') -Destination $testsDirectory
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Fixtures') -Destination (Join-Path $project 'Fixtures') -Recurse
}
Copy-Item -LiteralPath (Join-Path $root 'ProjectSettings/ProjectVersion.txt') -Destination $settingsDirectory
$manifest = Join-Path $packageDirectory 'manifest.json'
$env:UNITY_NO_UPDATE_CHECK = '1'
$env:GIT_TERMINAL_PROMPT = '0'

function Resolve-ReleaseCommit([string]$reference) {
    $refs = @(git ls-remote --exit-code $repository "refs/tags/$reference" "refs/tags/$reference^{}" "refs/heads/$reference")
    if ($LASTEXITCODE) { throw "Could not resolve Git ref $reference in $repository." }
    $peeledTag = "refs/tags/$reference" + '^{}'
    $tag = $refs | Where-Object { ($_ -split '\t', 2)[-1] -eq $peeledTag } | Select-Object -First 1
    if (-not $tag) { $tag = $refs | Select-Object -First 1 }
    return ($tag -split '\s+')[0]
}

function Set-CheckRevision([string]$reference, [string]$phase) {
    $env:OGC_CHECK_PHASE = $phase
    $env:OGC_CHECK_COMMIT = Resolve-ReleaseCommit $reference
    if (Test-Path -LiteralPath $manifest) {
        $configuration = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json -AsHashtable
    } else {
        $configuration = @{ dependencies = [ordered]@{
            'com.unity.test-framework' = '1.6.0'
            'com.unity.modules.imgui' = '1.0.0'
            'com.unity.modules.uielements' = '1.0.0'
            'com.unity.modules.jsonserialize' = '1.0.0'
        } }
    }
    $configuration.dependencies['com.opengamecore.base'] = "${repository}?path=/Packages/com.opengamecore.base#$reference"
    $configuration | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $manifest -Encoding utf8
}

function Start-CheckedProcess([string]$file, [string[]]$arguments, [int]$timeoutSeconds, [string]$log, [string]$marker) {
    $startOptions = @{ FilePath = $file; ArgumentList = $arguments; PassThru = $true }
    if ($IsWindows) { $startOptions.WindowStyle = 'Hidden' }
    $process = Start-Process @startOptions
    if (-not $process.WaitForExit($timeoutSeconds * 1000)) {
        $process.Kill()
        $process.WaitForExit()
        throw "Unity timed out. See $log"
    }
    if ($process.ExitCode -ne 0) { throw "Unity exited with code $($process.ExitCode). See $log" }
    $pass = Select-String -LiteralPath $log -SimpleMatch $marker | Select-Object -Last 1
    if (-not $pass) { throw "Unity did not confirm $marker. See $log" }
    Write-Output $pass.Line
}

function Invoke-CheckEditor([string]$method, [string]$log, [string]$marker, [int]$timeoutSeconds, [switch]$Quit) {
    $arguments = @('-batchmode', '-nographics', '-projectPath', ('"' + $project + '"'),
        '-executeMethod', $method, '-logFile', ('"' + $log + '"'))
    if ($Quit) { $arguments += '-quit' }
    Start-CheckedProcess $EditorPath $arguments $timeoutSeconds $log $marker
}

function Invoke-CheckPlayMode([string]$phase, [int]$expectedTests) {
    $report = Join-Path $run "$phase-playmode.xml"
    $testLog = Join-Path $run "$phase-playmode.log"
    unity test $project --editor-version $editorVersion --mode PlayMode --output $report --report-format junit --timeout 150 *> $testLog
    if ($LASTEXITCODE) { throw "Play Mode verification failed. See $report and $testLog" }
    [xml]$result = Get-Content -LiteralPath $report -Raw
    if ($result.SelectNodes('//testcase').Count -ne $expectedTests -or
        $result.SelectNodes('//failure | //error | //skipped').Count -ne 0) {
        throw "Unity did not report $expectedTests passing Play Mode tests. See $report"
    }
    Write-Output "Play Mode passed ($phase). Reports: $run"
}

function Invoke-CheckPhase([string]$reference, [string]$phase) {
    Set-CheckRevision $reference $phase
    Invoke-CheckEditor 'ReleaseCheckInstall.Run' (Join-Path $run "$phase-install.log") 'OGC_RELEASE_INSTALL_PASS' 180
    Invoke-CheckPlayMode $phase 3
}

if ($Compatibility) {
    Set-CheckRevision $Revision 'compatibility'
    $setupLog = Join-Path $run 'compatibility-install.log'
    Invoke-CheckEditor 'ReleaseCheckCompatibility.Run' $setupLog 'OGC_COMPAT_INSTALL_PASS' 300
    Select-String -LiteralPath $setupLog -SimpleMatch 'OGC_COMPAT_CONFIGURATION_PASS' |
        ForEach-Object { Write-Output $_.Line }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Action2D/Runtime') -Destination (Join-Path $project 'Assets/Action2DChecks') -Recurse
    Copy-Item -Path (Join-Path $PSScriptRoot 'Action2D/Tests/*') -Destination $testsDirectory
    Invoke-CheckPlayMode 'action-2d' 3

    $env:OGC_CHECK_PLAYER = Join-Path $project 'CompatibilityPlayer/OpenGameCoreCheck.exe'
    Invoke-CheckEditor 'ReleaseCheckCompatibility.BuildPlayer' (Join-Path $run 'player-build.log') 'OGC_COMPAT_BUILD_PASS' 360 -Quit
    $playerLog = Join-Path $run 'player.log'
    $playerArguments = @('-batchmode', '-nographics', '-logFile', ('"' + $playerLog + '"'))
    Start-CheckedProcess $env:OGC_CHECK_PLAYER $playerArguments 60 $playerLog 'OGC_COMPAT_PLAYER_PASS'
    Write-Output "Standalone player passed. Reports: $run"
} elseif ($FromRevision) {
    Invoke-CheckPhase $FromRevision 'seed'
    Invoke-CheckPhase $Revision 'restore'
} else {
    Invoke-CheckPhase $Revision 'fresh'
}

$resolvedProject = (Resolve-Path -LiteralPath $project).Path
if ($resolvedProject -ne [IO.Path]::GetFullPath($project) -or
    ((Get-Item -LiteralPath $resolvedProject).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw "Unexpected verification project path: $resolvedProject"
}
Remove-Item -LiteralPath $resolvedProject -Recurse -Force
