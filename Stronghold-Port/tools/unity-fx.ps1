# tools/unity-fx.ps1 — 官方特效 prefab 管线冒烟：同步数据 → 批处理跑 PortFxSmoke → 断言 PORT-FX OK。
# 用法：.\tools\unity-fx.ps1 [-UnityPath <Unity.exe>]
param(
    [string]$UnityPath = 'D:\Unity\2022.3.62f3c1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if (-not (Test-Path $UnityPath)) { throw "Unity not found: $UnityPath" }
node tools/sync-unity-data.mjs | Out-Host

$log = Join-Path $root 'unity-fx.log'
if (Test-Path $log) { Remove-Item $log }
$p = Start-Process -FilePath $UnityPath -ArgumentList @(
    '-batchmode', '-quit',
    '-projectPath', (Join-Path $root 'unity/Port'),
    '-executeMethod', 'Stronghold.Port.Editor.PortFxSmoke.Run',
    '-logFile', $log
) -Wait -PassThru

$text = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
$ok = $text -match 'PORT-FX OK'
if ($text) { ($text -split "`n" | Select-String -Pattern 'PORT-FX|error CS|Exception' | Select-Object -First 20) }
if ($p.ExitCode -ne 0 -or -not $ok) { throw "Unity fx smoke failed (exit=$($p.ExitCode))" }
Write-Output 'UNITY FX OK'
