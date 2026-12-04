#requires -version 5.1
<#
.SYNOPSIS
    把计算器插件装进 ICC-CE。

.DESCRIPTION
    优先走「插件包」流程：把 .icpx 放进 <程序目录>\PluginPackages\，
    宿主下次启动时自动解压安装到 Plugins\<Id>\。
    加上 -Direct 则跳过打包流程，直接铺文件到 Plugins\<Id>\（调试更快）。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\install.ps1 -HostDir 'D:\InkCanvasForClass'

.EXAMPLE
    # 先 build.ps1，再直接铺文件
    powershell -ExecutionPolicy Bypass -File .\install.ps1 -Direct
#>
[CmdletBinding()]
param(
    [string]$HostDir,
    [switch]$Direct
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Definition

$manifest = Get-Content (Join-Path $root 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$pluginId = $manifest.Id
$entryDll = $manifest.EntranceAssembly
$outDir   = Join-Path $root 'bin\Release\net6.0-windows10.0.19041.0'
$package  = Join-Path $root "dist\$pluginId.icpx"

# ── 定位宿主目录 ───────────────────────────────────────────────────────────
function Find-HostDirectory {
    $candidates = @(
        'C:\Program Files\InkCanvasForClass',
        'C:\Program Files (x86)\InkCanvasForClass',
        (Join-Path $env:LOCALAPPDATA 'InkCanvasForClass'),
        (Join-Path $env:ProgramFiles 'InkCanvasForClass')
    )

    foreach ($path in $candidates) {
        if ($path -and (Test-Path (Join-Path $path 'InkCanvasForClass.exe'))) { return $path }
    }

    # 退一步：在 Program Files 下按 exe 名找一层
    foreach ($base in @($env:ProgramFiles, ${env:ProgramFiles(x86)})) {
        if (-not $base) { continue }
        $hit = Get-ChildItem -Path $base -Filter 'InkCanvasForClass.exe' -Recurse -Depth 2 -ErrorAction SilentlyContinue |
               Select-Object -First 1
        if ($hit) { return $hit.DirectoryName }
    }

    return $null
}

if (-not $HostDir) {
    $HostDir = Find-HostDirectory
    if (-not $HostDir) {
        throw "没找到 ICC-CE 安装目录，请用 -HostDir 指定，例如：-HostDir 'D:\InkCanvasForClass'"
    }
    Write-Host "自动识别宿主目录：$HostDir" -ForegroundColor Cyan
}

if (-not (Test-Path $HostDir)) { throw "目录不存在：$HostDir" }

$pluginsRoot = Join-Path $HostDir 'Plugins'
$packagesDir = Join-Path $HostDir 'PluginPackages'
$targetDir   = Join-Path $pluginsRoot $pluginId

# 宿主必须已退出，否则文件被占用
$running = Get-Process -Name 'InkCanvasForClass' -ErrorAction SilentlyContinue
if ($running) {
    Write-Warning 'ICC-CE 正在运行，请先完全退出再安装。'
    $answer = Read-Host '现在结束进程？(y/N)'
    if ($answer -eq 'y') { $running | Stop-Process -Force; Start-Sleep -Seconds 2 }
    else { throw '已取消安装' }
}

if ($Direct) {
    # ── 调试模式：直接铺文件 ─────────────────────────────────────────────
    Write-Host "`n直接安装到 $targetDir ..." -ForegroundColor Cyan
    if (-not (Test-Path $outDir)) { throw "找不到 $outDir，请先运行 build.ps1" }

    if (Test-Path $targetDir) { Remove-Item $targetDir -Recurse -Force }
    New-Item -ItemType Directory -Path $targetDir -Force | Out-Null

    foreach ($file in @('manifest.json', $entryDll, ($entryDll -replace '\.dll$', '.deps.json'))) {
        Copy-Item (Join-Path $outDir $file) $targetDir
    }
}
else {
    # ── 正式流程：投入 PluginPackages，由宿主安装 ────────────────────────
    if (-not (Test-Path $package)) { throw "找不到 $package，请先运行 build.ps1" }
    if (-not (Test-Path $packagesDir)) { New-Item -ItemType Directory -Path $packagesDir -Force | Out-Null }

    $destination = Join-Path $packagesDir "$pluginId.icpx"
    Copy-Item $package $destination -Force
    Write-Host "`n已放入：$destination" -ForegroundColor Cyan
    Write-Host '宿主下次启动时会自动安装到 Plugins 目录。'
}

Write-Host "`n目录：$targetDir" -ForegroundColor Green
Write-Host '启动 ICC-CE 后，主界面工具栏会出现「计算」组件（也可在 设置 → 工具栏 的组件列表里调整显示与位置）。' -ForegroundColor Yellow
