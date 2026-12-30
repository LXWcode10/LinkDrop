param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (!(Test-Path $csc)) { throw '找不到 .NET Framework C# 编译器' }
$target = if ($Test) {'exe'} else {'winexe'}
$output = if ($Test) {'LinkDrop-test.exe'} else {'LinkDrop.exe'}
& $csc /nologo /codepage:65001 "/target:$target" /optimize+ "/out:$output" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /resource:index.html,index.html /resource:style.css,style.css /resource:app.js,app.js LinkDrop.cs Qr.cs SelfTest.cs
if ($LASTEXITCODE -ne 0) { throw '编译失败' }
if ($Test) {
    $testDir = Join-Path $PSScriptRoot ('test-' + [Guid]::NewGuid().ToString('N'))
    & (Join-Path $PSScriptRoot $output) --self-test $testDir
    if ($LASTEXITCODE -ne 0) { throw '测试失败' }
}
Write-Host "已生成 $output"
