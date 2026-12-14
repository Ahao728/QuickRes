# SPDX-License-Identifier: MIT
# Copyright (c) 2026 QuickRes Contributors

$ErrorActionPreference = "Stop"
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$fwDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fwDir "csc.exe"
$wpfDir = Join-Path $fwDir "WPF"
$out = Join-Path $dir "QuickRes.exe"
$ico = Join-Path $dir "QuickRes.ico"

if (-not (Test-Path $csc)) {
    throw "未找到 .NET Framework 编译器: $csc"
}

# Stop running QuickRes instance if any before overwriting binary
Get-Process -Name "QuickRes" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 150

# Generate crisp 32x32 monitor icon (.ico)
Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap(32, 32)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

$bezelBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(18, 24, 38))
$borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(99, 102, 241), 2.2)
$g.FillRectangle($bezelBrush, 3, 4, 26, 18)
$g.DrawRectangle($borderPen, 3, 4, 26, 18)

$blueBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(56, 189, 248))
$greenBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(16, 185, 129))
$standBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(148, 163, 184))
$g.FillRectangle($blueBrush, 7, 8, 11, 4)
$g.FillRectangle($greenBrush, 7, 14, 18, 4)
$g.FillRectangle($standBrush, 13, 23, 6, 3)
$g.FillRectangle($standBrush, 9, 26, 14, 2)

$pngStream = New-Object System.IO.MemoryStream
$bmp.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $pngStream.ToArray()

$fs = [System.IO.File]::Create($ico)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]1)
$bw.Write([Byte]32)
$bw.Write([Byte]32)
$bw.Write([Byte]0)
$bw.Write([Byte]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]32)
$bw.Write([UInt32]$pngBytes.Length)
$bw.Write([UInt32]22)
$bw.Write($pngBytes)
$bw.Close()
$fs.Close()
$g.Dispose()
$bmp.Dispose()

$sources = Get-ChildItem -Path (Join-Path $dir "src") -Filter "*.cs" -Recurse | ForEach-Object { $_.FullName }

& $csc /nologo /optimize+ /warn:4 /target:winexe /platform:anycpu `
    /win32icon:$ico `
    /out:$out `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.Runtime.Serialization.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.Xaml.dll `
    /reference:"$wpfDir\WindowsBase.dll" `
    /reference:"$wpfDir\PresentationCore.dll" `
    /reference:"$wpfDir\PresentationFramework.dll" `
    $sources

if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码: $LASTEXITCODE"
}

$sizeKB = [Math]::Round((Get-Item $out).Length / 1KB, 1)
Write-Host "编译成功: $out ($sizeKB KB)" -ForegroundColor Green
