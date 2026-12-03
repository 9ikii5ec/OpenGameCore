#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Revision,
    [string]$FromRevision,
    [string]$EditorPath,
    [switch]$LegacyUpgrade
)

$ErrorActionPreference = 'Stop'
$repository = 'https://github.com/9ikii5ec/OpenGameCore.git'
if ($LegacyUpgrade -and -not $FromRevision) { throw 'LegacyUpgrade requires FromRevision.' }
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
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'PlayMode.cs'),(Join-Path $PSScriptRoot 'PlayMode.asmdef') -Destination $testsDirectory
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

function Invoke-CheckPhase([string]$reference, [string]$phase) {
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

    $installLog = Join-Path $run "$phase-install.log"
    $arguments = @('-batchmode', '-nographics', '-projectPath', ('"' + $project + '"'),
        '-executeMethod', 'ReleaseCheckInstall.Run', '-logFile', ('"' + $installLog + '"'))
    $startOptions = @{ FilePath = $EditorPath; ArgumentList = $arguments; PassThru = $true }
    if ($IsWindows) { $startOptions.WindowStyle = 'Hidden' }
    $unityEditor = Start-Process @startOptions
    if (-not $unityEditor.WaitForExit(180000)) {
        $unityEditor.Kill()
        $unityEditor.WaitForExit()
        throw "Setup timed out. See $installLog"
    }
    if ($unityEditor.ExitCode -ne 0) { throw "Setup failed. See $installLog" }
    $pass = Select-String -LiteralPath $installLog -SimpleMatch 'OGC_RELEASE_INSTALL_PASS' | Select-Object -Last 1
    if (-not $pass) { throw "Unity did not confirm the package installation. See $installLog" }
    Write-Output $pass.Line

    $report = Join-Path $run "$phase-playmode.xml"
    $testLog = Join-Path $run "$phase-playmode.log"
    unity test $project --editor-version $editorVersion --mode PlayMode --output $report --report-format junit --timeout 150 *> $testLog
    if ($LASTEXITCODE) { throw "Play Mode verification failed. See $report and $testLog" }
    [xml]$result = Get-Content -LiteralPath $report -Raw
    $suite = $result.SelectSingleNode('//testsuite')
    if (-not $suite -or $suite.failures -ne '0' -or [int]$suite.tests -ne 1) {
        throw "Unity did not report a passing Play Mode test. See $report"
    }
    Write-Output "Play Mode passed ($phase). Reports: $run"
}

if ($FromRevision) {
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
