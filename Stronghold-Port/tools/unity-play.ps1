# tools/unity-play.ps1 - Unity runtime host smoke: sync data, run PortPlaySmoke in batchmode, assert PORT-PLAY OK.
# Usage: .\tools\unity-play.ps1 [-UnityPath <Unity.exe>] [-Version stardust-1] [-App <appDir>]
param(
    [string]$UnityPath = 'D:\Unity\2022.3.62f3c1\Editor\Unity.exe',
    [string]$Version = '',
    [string]$App = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if (-not (Test-Path $UnityPath)) { throw "Unity not found: $UnityPath" }
$sync = @('tools/sync-unity-data.mjs')
if ($App) { $sync += @('--app', $App) }
if ($Version) { $sync += @('--versions', $Version) }
node @sync | Out-Host
if ($Version) { $env:SP_DATA_VERSION = $Version } else { Remove-Item Env:\SP_DATA_VERSION -ErrorAction SilentlyContinue }

$log = Join-Path $root 'unity-play.log'
if (Test-Path $log) { Remove-Item $log }
$unityArgs = @(
    '-batchmode', '-nographics', '-quit',
    '-projectPath', (Join-Path $root 'unity/Port'),
    '-executeMethod', 'Stronghold.Port.Editor.PortPlaySmoke.Run',
    '-logFile', $log
)
$p = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -Wait -PassThru

$text = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
$ok = $text -match 'PORT-PLAY OK'
if ($text) { ($text -split "`n" | Select-String -Pattern 'PORT-PLAY|error CS|Exception' | Select-Object -First 20) }
if ($p.ExitCode -ne 0 -or -not $ok) { throw "Unity play smoke failed (exit=$($p.ExitCode))" }
Write-Output 'UNITY PLAY OK'
