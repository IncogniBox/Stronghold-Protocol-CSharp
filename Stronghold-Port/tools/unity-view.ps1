# tools/unity-view.ps1 - Unity presentation smoke: sync data, run PortViewSmoke in batchmode, assert PORT-VIEW OK.
# Usage: .\tools\unity-view.ps1 [-UnityPath <Unity.exe>] [-Render]
# Default is -nographics (validates board tiles + unit markers). -Render drops -nographics to render port-view.png.
param(
    [string]$UnityPath = 'D:\Unity\2022.3.62f3c1\Editor\Unity.exe',
    [switch]$Render
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if (-not (Test-Path $UnityPath)) { throw "Unity not found: $UnityPath" }
node tools/sync-unity-data.mjs | Out-Host

$log = Join-Path $root 'unity-view.log'
if (Test-Path $log) { Remove-Item $log }
$unityArgs = @('-batchmode')
if (-not $Render) { $unityArgs += '-nographics' }
$unityArgs += @(
    '-quit',
    '-projectPath', (Join-Path $root 'unity/Port'),
    '-executeMethod', 'Stronghold.Port.Editor.PortViewSmoke.Run',
    '-logFile', $log
)
$p = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -Wait -PassThru

$text = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
$ok = $text -match 'PORT-VIEW OK'
if ($text) { ($text -split "`n" | Select-String -Pattern 'PORT-VIEW|error CS|Exception' | Select-Object -First 20) }
if ($p.ExitCode -ne 0 -or -not $ok) { throw "Unity view smoke failed (exit=$($p.ExitCode))" }
Write-Output 'UNITY VIEW OK'
