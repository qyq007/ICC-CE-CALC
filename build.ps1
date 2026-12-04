#requires -version 5.1
<#
.SYNOPSIS
    构建 ICC-CE 计算器插件，并打包成 .icpx。

.DESCRIPTION
    .icpx 本质是 zip，但宿主对包内文件有硬性要求：只允许
    manifest.json + 入口 dll + 同名 deps.json 三个文件。
    本脚本从 Release 输出目录里挑出这三个文件再压缩，避免把 pdb、
    依赖 dll 之类的东西带进去导致宿主拒绝安装。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\build.ps1
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Definition
Set-Location $root

$assemblyName = 'ICCCalc'
$manifestPath = Join-Path $root 'manifest.json'
$outDir       = Join-Path $root "bin\$Configuration\net6.0-windows10.0.19041.0"
$distDir      = Join-Path $root 'dist'

# ── 1. 读取清单，确定包名与入口程序集 ─────────────────────────────────────
if (-not (Test-Path $manifestPath)) { throw "找不到 manifest.json：$manifestPath" }
$manifest = Get-Content $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$pluginId = $manifest.Id
$entryDll = $manifest.EntranceAssembly

Write-Host "插件：$($manifest.Name) $($manifest.Version)" -ForegroundColor Cyan
Write-Host "Id  ：$pluginId"

# ── 2. 编译 ────────────────────────────────────────────────────────────────
Write-Host "`n[1/4] 编译（$Configuration）..." -ForegroundColor Cyan
dotnet build "$root\$assemblyName.csproj" -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) { throw "编译失败" }

# ── 3. 组装包 ──────────────────────────────────────────────────────────────
Write-Host "`n[2/4] 组装 .icpx ..." -ForegroundColor Cyan

$staging = Join-Path $env:TEMP "icpx_$pluginId"
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Path $staging | Out-Null

$expected = @(
    'manifest.json',
    $entryDll,
    ($entryDll -replace '\.dll$', '.deps.json')
)

foreach ($file in $expected) {
    $source = Join-Path $outDir $file
    if (-not (Test-Path $source)) { throw "输出目录缺少 $file，请先确认编译是否成功" }
    Copy-Item $source $staging
}

# 宿主禁止分发的程序集：出现即说明 SDK / Controls 的引用配置被改坏了
$forbidden = @(
    'WinRT.Runtime.dll',
    'Microsoft.Windows.SDK.NET.dll',
    'InkCanvas.PluginSdk.dll',
    'InkCanvas.Controls.dll'
)
foreach ($name in $forbidden) {
    if (Test-Path (Join-Path $staging $name)) {
        throw "包里出现不应分发的程序集：$name（请检查 PackageReference 的 ExcludeAssets）"
    }
}

if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir | Out-Null }
$packagePath = Join-Path $distDir "$pluginId.icpx"
if (Test-Path $packagePath) { Remove-Item $packagePath -Force }

Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($staging, $packagePath)

# ── 4. 校验包内容 ──────────────────────────────────────────────────────────
Write-Host "`n[3/4] 校验包内容 ..." -ForegroundColor Cyan

$zip = [System.IO.Compression.ZipFile]::OpenRead($packagePath)
try {
    $entries = $zip.Entries | ForEach-Object { $_.FullName }
} finally {
    $zip.Dispose()
}

$unexpected = $entries | Where-Object { $_ -notin $expected }
$missing    = $expected | Where-Object { $_ -notin $entries }

if ($unexpected) { throw "包内出现意外条目：$($unexpected -join ', ')" }
if ($missing)    { throw "包内缺少条目：$($missing -join ', ')" }

Write-Host "  包内文件：$($entries -join ', ')" -ForegroundColor Green

$hash = (Get-FileHash $packagePath -Algorithm SHA256).Hash.ToLower()
Write-Host "`n[4/4] 完成" -ForegroundColor Cyan
Write-Host "  安装包：$packagePath"
Write-Host "  大小  ：$([math]::Round((Get-Item $packagePath).Length / 1KB, 1)) KB"
Write-Host "  SHA256：$hash"
Write-Host "`n下一步：运行 .\install.ps1 -HostDir '<ICC-CE 程序目录>' 安装，或手动把 .icpx 放进 <程序目录>\PluginPackages\ 后重启宿主。" -ForegroundColor Yellow

Remove-Item $staging -Recurse -Force
