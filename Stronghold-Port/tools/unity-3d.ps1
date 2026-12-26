# tools/unity-3d.ps1 - 3D board smoke: sync data, run Port3DSmoke in batchmode, assert PORT-3D OK.
# Usage: .\tools\unity-3d.ps1 [-UnityPath <Unity.exe>]
param(
    [string]$UnityPath = 'D:\Unity\2022.3.62f3c1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if (-not (Test-Path $UnityPath)) { throw "Unity not found: $UnityPath" }
node tools/sync-unity-data.mjs | Out-Host

$log = Join-Path $root 'unity-3d.log'
if (Test-Path $log) { Remove-Item $log }
$unityArgs = @(
    '-batchmode', '-quit',
    '-projectPath', (Join-Path $root 'unity/Port'),
    '-executeMethod', 'Stronghold.Port.Editor.Port3DSmoke.Run',
    '-logFile', $log
)
$p = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -Wait -PassThru

$text = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
$ok = $text -match 'PORT-3D OK'
if ($text) { ($text -split "`n" | Select-String -Pattern 'PORT-3D|error CS|Exception' | Select-Object -First 20) }
if ($p.ExitCode -ne 0 -or -not $ok) { throw "Unity 3D smoke failed (exit=$($p.ExitCode))" }

$log2 = Join-Path $root 'unity-3d-battle.log'
if (Test-Path $log2) { Remove-Item $log2 }
$unityArgs2 = @(
    '-batchmode', '-quit',
    '-projectPath', (Join-Path $root 'unity/Port'),
    '-executeMethod', 'Stronghold.Port.Editor.Port3DBattleSmoke.Run',
    '-logFile', $log2
)
$p2 = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs2 -Wait -PassThru
$text2 = if (Test-Path $log2) { Get-Content $log2 -Raw } else { '' }
$ok2 = $text2 -match 'PORT-3D-BATTLE OK'
if ($text2) { ($text2 -split "`n" | Select-String -Pattern 'PORT-3D-BATTLE|error CS|Exception' | Select-Object -First 20) }
if ($p2.ExitCode -ne 0 -or -not $ok2) { throw "Unity 3D battle smoke failed (exit=$($p2.ExitCode))" }

$log3 = Join-Path $root 'unity-pick.log'
if (Test-Path $log3) { Remove-Item $log3 }
$unityArgs3 = @(
    '-batchmode', '-nographics', '-quit',
    '-projectPath', (Join-Path $root 'unity/Port'),
    '-executeMethod', 'Stronghold.Port.Editor.PortPickSmoke.Run',
    '-logFile', $log3
)
$p3 = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs3 -Wait -PassThru
$text3 = if (Test-Path $log3) { Get-Content $log3 -Raw } else { '' }
$ok3 = $text3 -match 'PORT-PICK OK'
if ($text3) { ($text3 -split "`n" | Select-String -Pattern 'PORT-PICK|error CS|Exception' | Select-Object -First 20) }
if ($p3.ExitCode -ne 0 -or -not $ok3) { throw "Unity pick smoke failed (exit=$($p3.ExitCode))" }
Write-Output 'UNITY 3D OK'
