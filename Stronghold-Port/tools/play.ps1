#requires -Version 5.1
<#
  tools/play.ps1 — 一键启动 C# 服务器并打开浏览器。

  用法：
    .\play.cmd                    默认 3100 端口
    .\play.cmd -Port 3200         换端口
    .\play.cmd -Rebuild           强制重新编译后再启动
    .\play.cmd -NoBrowser         只启动服务器，不自动开浏览器
    .\play.cmd -App "D:\..."      指定发行包目录（默认由服务器决定）
#>
param(
    [int]$Port = 3100,
    [string]$App = "",
    [switch]$Rebuild,
    [switch]$NoBrowser
)

$ErrorActionPreference = 'Stop'

# 本机启动默认开启测试模式（测试房间 / 大厅「全量模拟」）。公网监听仍会被 testModeGate 拦下。
if (-not $env:SP_TEST_MODE) { $env:SP_TEST_MODE = '1' }

# 仓库根 = tools 的上一级；无论从哪里调用都切过去
$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

function Open-Url([string]$url) {
    try { Start-Process $url } catch { Write-Host "请手动打开: $url" -ForegroundColor Yellow }
}

function Test-PortOpen([int]$p) {
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $iar = $client.BeginConnect('127.0.0.1', $p, $null, $null)
        if (-not $iar.AsyncWaitHandle.WaitOne(300)) { return $false }
        $client.EndConnect($iar)
        return $true
    } catch {
        return $false
    } finally {
        $client.Close()
    }
}

function Test-Health([string]$base) {
    try {
        $r = Invoke-WebRequest -Uri "$base/healthz" -UseBasicParsing -TimeoutSec 2
        return ($r.StatusCode -eq 200)
    } catch {
        return $false
    }
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Host "[错误] 找不到 dotnet，请先安装 .NET SDK 9.0。" -ForegroundColor Red
    exit 1
}

$url = "http://127.0.0.1:$Port"

# 端口已被占用：如果是我方服务器，直接开浏览器；否则报错
if (Test-PortOpen $Port) {
    if (Test-Health $url) {
        Write-Host "检测到服务器已在 $url 运行，直接打开浏览器。" -ForegroundColor Green
        if (-not $NoBrowser) { Open-Url $url }
        exit 0
    }
    Write-Host "[错误] 端口 $Port 已被其它程序占用，请换一个： .\play.cmd -Port 3200" -ForegroundColor Red
    exit 1
}

# 没有构建产物时不能加 --no-build
$dll = Join-Path $repoRoot 'artifacts\Stronghold.Server\bin\Debug\net9.0\Stronghold.Server.dll'
$needBuild = $Rebuild -or (-not (Test-Path $dll))

$dotnetArgs = @('run', '--project', 'src\Stronghold.Server')
if (-not $needBuild) { $dotnetArgs += '--no-build' }
$dotnetArgs += @('--', '--port', "$Port")
if ($App) { $dotnetArgs += @('--app', $App) }

Write-Host ""
Write-Host "  强堡协议 · C# 服务器" -ForegroundColor Cyan
Write-Host "  地址: $url" -ForegroundColor Cyan
if ($needBuild) {
    Write-Host "  模式: 编译后启动（首次约需 20~40 秒）"
} else {
    Write-Host "  模式: 直接启动（首次约 15~20 秒做资源哈希）"
}
Write-Host "  停止: Ctrl+C" -ForegroundColor DarkGray
Write-Host ""

# 后台等服务器就绪后开浏览器；前台留给 dotnet 的输出和 Ctrl+C
$opener = $null
if (-not $NoBrowser) {
    $opener = Start-Job -ArgumentList $url -ScriptBlock {
        param($u)
        for ($i = 0; $i -lt 240; $i++) {
            try {
                $r = Invoke-WebRequest -Uri "$u/healthz" -UseBasicParsing -TimeoutSec 2
                if ($r.StatusCode -eq 200) { Start-Process $u; return }
            } catch { }
            Start-Sleep -Milliseconds 500
        }
    }
}

$code = 0
try {
    & dotnet @dotnetArgs
    $code = $LASTEXITCODE
} finally {
    if ($opener) {
        Stop-Job $opener -ErrorAction SilentlyContinue | Out-Null
        Remove-Job $opener -Force -ErrorAction SilentlyContinue | Out-Null
    }
}

if ($code -ne 0) {
    Write-Host "[错误] 服务器退出码 $code" -ForegroundColor Red
}
exit $code
