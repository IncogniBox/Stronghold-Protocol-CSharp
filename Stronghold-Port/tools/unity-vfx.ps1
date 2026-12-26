# tools/unity-vfx.ps1 — Unity 接线冒烟：同步数据 → 批处理跑 PortVfxPureSmoke → 断言 PORT-VFX OK。
# 用法：.\tools\unity-vfx.ps1 [-UnityPath <Unity.exe>]
param(
    [string]$UnityPath = 'D:\Unity\2022.3.62f3c1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if (-not (Test-Path $UnityPath)) { throw "Unity not found: $UnityPath" }
node tools/sync-unity-data.mjs | Out-Host

$log = Join-Path $root 'unity-batch.log'
if (Test-Path $log) { Remove-Item $log }
$p = Start-Process -FilePath $UnityPath -ArgumentList @(
    '-batchmode', '-nographics', '-quit',
    '-projectPath', (Join-Path $root 'unity/Port'),
    '-executeMethod', 'Stronghold.Port.Editor.PortVfxPureSmoke.Run',
    '-logFile', $log
) -Wait -PassThru

$text = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
$ok = $text -match 'PORT-VFX OK'
if ($text) { ($text -split "`n" | Select-String -Pattern 'PORT-VFX|error CS|Exception' | Select-Object -First 20) }
if ($p.ExitCode -ne 0 -or -not $ok) { throw "Unity vfx smoke failed (exit=$($p.ExitCode))" }
Write-Output 'UNITY VFX OK'
