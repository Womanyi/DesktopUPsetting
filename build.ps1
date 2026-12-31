#requires -Version 7.0
<#
    DesktopUPsetting 一键构建脚本
    图标检查 -> 编译主程序（.NET Framework 自带 csc.exe，C# 5）-> 完整安装包 / 精简安装包 -> 绿色 7z -> SHA256
    用法：pwsh -NoProfile -ExecutionPolicy Bypass -File .\build\build.ps1 [-SkipInstaller]
#>
param(
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$version = '1.1.0'
$appName = 'DesktopUPsetting'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sdkDir = 'D:\我的资料\deepseekWork\运行库和sdk'
$sevenZip = Join-Path $sdkDir '7zip-full\7z.exe'
if (-not (Test-Path -LiteralPath $sevenZip)) {
    $cmd = Get-Command 7z -ErrorAction SilentlyContinue
    if ($cmd) { $sevenZip = $cmd.Source }
}
$iscc = 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe'
if (-not (Test-Path -LiteralPath $iscc)) {
    $cmd = Get-Command ISCC -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}
if (-not (Test-Path -LiteralPath $csc)) { throw "未找到 .NET Framework 编译器：$csc" }

$stage = Join-Path $root 'build\stage'
$dist = Join-Path $root 'dist'
$toolsBin = Join-Path $root 'build\tools'
$icon = Join-Path $root 'assets\icon.ico'
$iconPng = Join-Path $root 'assets\icon-256.png'

Write-Host '[1/5] 准备工作目录与图标' -ForegroundColor Cyan
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage, $dist | Out-Null

if (-not (Test-Path -LiteralPath $icon)) {
    New-Item -ItemType Directory -Force -Path $toolsBin | Out-Null
    $genExe = Join-Path $toolsBin 'IconGen.exe'
    & $csc /nologo /codepage:65001 /out:$genExe /r:System.Drawing.dll (Join-Path $root 'tools\IconGen.cs')
    if ($LASTEXITCODE -ne 0) { throw '图标生成器编译失败' }
    & $genExe $icon $iconPng
    if ($LASTEXITCODE -ne 0) { throw '图标生成失败' }
}

Write-Host '[2/5] 编译主程序' -ForegroundColor Cyan
$srcs = @()
$srcs += Get-ChildItem -LiteralPath (Join-Path $root 'src\Core') -Filter '*.cs' | ForEach-Object { $_.FullName }
$srcs += Get-ChildItem -LiteralPath (Join-Path $root 'src\UI') -Filter '*.cs' | ForEach-Object { $_.FullName }
$srcs += (Join-Path $root 'src\Program.cs')
$srcs += (Join-Path $root 'src\AssemblyInfo.cs')
$exeOut = Join-Path $stage "$appName.exe"
$manifestArg = '/win32manifest:' + (Join-Path $root 'src\app.manifest')
& $csc /nologo /codepage:65001 /optimize+ /target:winexe /out:$exeOut /win32icon:$icon $manifestArg /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /r:System.ServiceProcess.dll /r:System.Xml.dll $srcs
if ($LASTEXITCODE -ne 0) { throw '主程序编译失败' }
Write-Host ("      已生成 " + $exeOut + " (" + [math]::Round((Get-Item -LiteralPath $exeOut).Length / 1KB, 1) + " KB)")

Write-Host '[3/5] 整理发布文件' -ForegroundColor Cyan
Copy-Item -LiteralPath (Join-Path $root 'README.md'), (Join-Path $root 'CHANGELOG.md'), (Join-Path $root 'LICENSE') -Destination $stage -Force
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'docs\screenshots') | Out-Null
Copy-Item -Path (Join-Path $root 'docs\*.md') -Destination (Join-Path $stage 'docs') -Force
if (Test-Path -LiteralPath (Join-Path $root 'docs\screenshots\main.png')) {
    Copy-Item -LiteralPath (Join-Path $root 'docs\screenshots\main.png') -Destination (Join-Path $stage 'docs\screenshots') -Force
}

if ($SkipInstaller) {
    Write-Host '已跳过安装包与绿色包生成（-SkipInstaller）' -ForegroundColor Yellow
    return
}

if (-not (Test-Path -LiteralPath $iscc)) { throw "未找到 Inno Setup 6：$iscc" }
if (-not (Test-Path -LiteralPath $sevenZip)) { throw "未找到 7-Zip：$sevenZip" }

Write-Host '[4/5] 生成安装包与绿色压缩包' -ForegroundColor Cyan
& $iscc "/DMyAppVersion=$version" (Join-Path $PSScriptRoot 'installer.iss')
if ($LASTEXITCODE -ne 0) { throw '完整安装包生成失败' }
& $iscc "/DMyAppVersion=$version" (Join-Path $PSScriptRoot 'installer-lite.iss')
if ($LASTEXITCODE -ne 0) { throw '精简安装包生成失败' }

$portable = Join-Path $dist ("$appName-Portable-$version.7z")
if (Test-Path -LiteralPath $portable) { Remove-Item -LiteralPath $portable -Force }
$stageItems = Get-ChildItem -LiteralPath $stage -Force | ForEach-Object { $_.FullName }
& $sevenZip a -t7z -mx=9 -ms=on -bsp0 -bso0 $portable @stageItems
if ($LASTEXITCODE -ne 0) { throw '绿色压缩包生成失败' }

Write-Host '[5/5] 生成 SHA256 校验清单' -ForegroundColor Cyan
$arts = @(
    "$appName-Setup-$version.exe",
    "$appName-Setup-Lite-$version.exe",
    "$appName-Portable-$version.7z"
)
$lines = @()
foreach ($a in $arts) {
    $p = Join-Path $dist $a
    if (-not (Test-Path -LiteralPath $p)) { throw "缺少产物：$p" }
    $h = (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()
    $lines += "$h  $a"
}
[IO.File]::WriteAllLines((Join-Path $dist 'SHA256SUMS.txt'), $lines, (New-Object System.Text.UTF8Encoding($false)))

Write-Host ''
Write-Host '构建完成，产物位于 dist\ ：' -ForegroundColor Green
Get-ChildItem -LiteralPath $dist | Sort-Object Name | ForEach-Object {
    Write-Host ("  {0,-46} {1,10:N1} KB" -f $_.Name, ($_.Length / 1KB))
}
