# tools/import-assets.ps1 — 把 Forge 发行包的 asset-pack（863 个 zip）解压成 Unity 可直接按路径读取的资源树。
#
# 用法：
#   powershell -NoProfile -File tools/import-assets.ps1                 # 全量导入
#   powershell -NoProfile -File tools/import-assets.ps1 -Groups local/ui,ui,char
#
# 产物：unity/Port/Assets/StreamingAssets/stronghold-assets/assets/...（与 web 端 `/assets/...` 同路径）
# 目标目录不入库（见 .gitignore），放到别处时用 -Dest。
param(
    [string]$Pack,
    [string]$Dest,
    [string[]]$Only
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$repo = Split-Path -Parent $PSScriptRoot
if (-not $Pack) {
    $cand = Get-ChildItem (Join-Path (Split-Path -Parent $repo) 'Stronghold-Protocol-Forge-*') -Directory -ErrorAction SilentlyContinue |
        ForEach-Object { Join-Path $_.FullName 'app\dist\asset-pack' } |
        Where-Object { Test-Path (Join-Path $_ 'manifest.json') }
    if (-not $cand) { throw '找不到 asset-pack：用 -Pack 指定目录（应含 manifest.json）' }
    $Pack = @($cand)[0]
}
if (-not $Dest) { $Dest = Join-Path $repo 'unity\Port\Assets\StreamingAssets\stronghold-assets' }
if (-not (Test-Path $Pack)) { throw "asset-pack 不存在：$Pack" }

$manifest = Get-Content (Join-Path $Pack 'manifest.json') -Raw | ConvertFrom-Json
$picked = @($manifest.groups)
if ($Only) { $picked = @($picked | Where-Object { $Only -contains $_.id }) }
if (-not $picked.Count) { throw '没有匹配的资源组' }

New-Item -ItemType Directory -Force -Path $Dest | Out-Null
$destFull = (Resolve-Path $Dest).Path
$n = 0
$bytes = 0
$skipped = 0
foreach ($g in $picked) {
    $zip = Join-Path $Pack $g.file
    if (-not (Test-Path $zip)) { Write-Warning "缺少 $($g.file)（组 $($g.id)）"; $skipped++; continue }
    $z = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        foreach ($e in $z.Entries) {
            if ($e.FullName.EndsWith('/')) { continue }
            $out = Join-Path $destFull ($e.FullName -replace '/', '\')
            $dir = Split-Path -Parent $out
            if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $out, $true)
            $n++
            $bytes += $e.Length
        }
    } finally { $z.Dispose() }
}

# 与 manifest 的条目数对账（每个组的 files 之和 = 应解压的文件数；路径即 web 端 `/assets/...`）
$check = ''
if (-not $Only) {
    $want = 0
    foreach ($g in $manifest.groups) { $want += [int]$g.files }
    $check = "  期望 files=$want  ->  " +
        $(if ($n -eq $want) { 'MATCH' } else { "DIFF ($($n - $want))" })
}
Write-Host ("imported {0} files, {1:N0} MB -> {2}" -f $n, ($bytes / 1MB), $destFull)
if ($skipped) { Write-Host "skipped groups: $skipped" }
if ($check) { Write-Host $check }
