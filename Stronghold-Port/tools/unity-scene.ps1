# tools/unity-scene.ps1 - Build the first playable scene and verify it end to end.
# Usage: .\tools\unity-scene.ps1 [-UnityPath <Unity.exe>]
param(
    [string]$UnityPath = 'D:\Unity\2022.3.62f3c1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if (-not (Test-Path $UnityPath)) { throw "Unity not found: $UnityPath" }
node tools/sync-unity-data.mjs | Out-Host

function Invoke-Unity([string]$method, [string]$logName, [string]$expect) {
    $log = Join-Path $root $logName
    if (Test-Path $log) { Remove-Item $log }
    $unityArgs = @(
        '-batchmode', '-nographics', '-quit',
        '-projectPath', (Join-Path $root 'unity/Port'),
        '-executeMethod', $method,
        '-logFile', $log
    )
    $p = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -Wait -PassThru
    $text = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
    if ($text) { ($text -split "`n" | Select-String -Pattern "$expect|error CS|Exception" | Select-Object -First 20) }
    if ($p.ExitCode -ne 0 -or $text -notmatch $expect) { throw "$method failed (exit=$($p.ExitCode))" }
}

Invoke-Unity 'Stronghold.Port.Editor.PortScene.Build' 'unity-scene-build.log' 'PORT-SCENE-BUILD OK'
Invoke-Unity 'Stronghold.Port.Editor.PortScene.Verify' 'unity-scene.log' 'PORT-SCENE OK'
Write-Output 'UNITY SCENE OK'
