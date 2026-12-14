# SPDX-License-Identifier: MIT
# Copyright (c) 2026 QuickRes Contributors

$ErrorActionPreference = "Stop"
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$fwDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fwDir "csc.exe"
$testExe = Join-Path $dir "QuickRes.Tests.exe"

$coreSources = Get-ChildItem -Path (Join-Path $dir "src\Core") -Filter "*.cs" | ForEach-Object { $_.FullName }
$testSource = Join-Path $dir "tests\QuickRes.Tests.cs"

& $csc /nologo /optimize+ /warn:4 /target:exe /platform:anycpu `
    /out:$testExe `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Runtime.Serialization.dll `
    $coreSources $testSource

if ($LASTEXITCODE -ne 0) { throw "测试编译失败" }

try {
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw "单元测试未通过" }
}
finally {
    if (Test-Path $testExe) { Remove-Item $testExe -Force }
}
