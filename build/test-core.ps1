#requires -Version 7.0
<#
    DesktopUPsetting 核心真机测试
    编译并运行 tests\TestRunner.cs：会在本机创建带 DUT 前缀的临时 Run 项、快捷方式、计划任务与服务，
    使用 tests\bin\testdata 独立数据目录，结束时自动清理，不触碰真实启动项。
    需要管理员权限的 PowerShell 7。
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$bin = Join-Path $root 'tests\bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null

$id = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal $id
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw '请以管理员身份运行测试（需要读写 HKLM、计划任务与服务）。'
}

$srcs = @()
$srcs += Get-ChildItem -LiteralPath (Join-Path $root 'src\Core') -Filter '*.cs' | ForEach-Object { $_.FullName }
$testExe = Join-Path $bin 'TestRunner.exe'
& $csc /nologo /codepage:65001 /target:exe /main:TestRunner /out:$testExe /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /r:System.ServiceProcess.dll /r:System.Xml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll (Join-Path $root 'tests\TestRunner.cs') @srcs
if ($LASTEXITCODE -ne 0) { throw '测试程序编译失败' }

& $testExe
$code = $LASTEXITCODE
if ($code -ne 0) { throw "核心测试未全部通过（exit $code）" }
Write-Host "核心测试全部通过（exit 0）" -ForegroundColor Green
