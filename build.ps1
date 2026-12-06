param(
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src = Join-Path $root 'src'
$dist = Join-Path $root 'dist'
$testDir = Join-Path $root 'tests'

$cscCandidates = @(
    'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe',
    'C:\Program Files\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe',
    'C:\Program Files (x86)\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe',
    'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe'
)
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) {
    $csc = Get-ChildItem 'C:\Program Files*' -Recurse -Filter csc.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -like '*Roslyn*' } |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $csc) {
    throw '找不到 Roslyn C# 编译器 csc.exe。请安装 .NET Framework 4.8 和 Visual Studio Build Tools（或 Visual Studio 2022）。'
}

New-Item -ItemType Directory -Force -Path $dist | Out-Null
$out = Join-Path $dist 'RdpScreenWall.exe'
$manifest = Join-Path $src 'app.manifest'
$icon = Join-Path $src 'app.ico'
$sources = @(Get-ChildItem $src -Recurse -Filter *.cs | ForEach-Object { $_.FullName })
$refs = @(
    'System.dll',
    'System.Core.dll',
    'System.Drawing.dll',
    'System.Windows.Forms.dll',
    'System.Security.dll',
    'System.Runtime.Serialization.dll',
    'System.Xml.dll',
    'Microsoft.CSharp.dll'
)
$args = @('/nologo', '/target:winexe', '/langversion:7.3', "/out:$out", "/win32manifest:$manifest")
if (Test-Path $icon) { $args += "/win32icon:$icon" }
foreach ($r in $refs) { $args += "/r:$r" }
$args += $sources

Write-Host '正在编译 RDP 屏幕墙…'
& $csc @args
if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }

Copy-Item (Join-Path $src 'app.config') (Join-Path $dist 'RdpScreenWall.exe.config') -Force

if (-not $SkipTests) {
    Write-Host '正在运行核心测试…'
    $testOut = Join-Path $testDir 'CoreTests.exe'
    $testSources = @(
        (Join-Path $src 'Models.cs'),
        (Join-Path $src 'Storage.cs'),
        (Join-Path $src 'CsvImport.cs'),
        (Join-Path $testDir 'CoreTests.cs')
    )
    $testArgs = @('/nologo', '/target:exe', '/langversion:7.3', "/out:$testOut",
        '/r:System.dll', '/r:System.Core.dll', '/r:System.Security.dll',
        '/r:System.Runtime.Serialization.dll', '/r:System.Xml.dll') + $testSources
    & $csc @testArgs
    if ($LASTEXITCODE -ne 0) { throw '测试程序编译失败' }
    & $testOut
    if ($LASTEXITCODE -ne 0) { throw '核心测试未通过' }
}

$info = Get-Item $out
Write-Host ''
Write-Host ("构建完成：{0}  ({1:N0} bytes)" -f $info.FullName, $info.Length)
