# Builds "Deadlock Match Report.exe" with the C# compiler that ships with Windows. Nothing to install.
# -Test also builds and runs the tests.
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path "$root\assets\pack.zip")) { & "$root\tools\update-assets.ps1" }
$refs = 'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Security.dll', 'System.IO.Compression.dll', 'System.Web.Extensions.dll' | ForEach-Object { "/r:$_" }
$common = @('/nologo', '/optimize+', '/highentropyva+', '/codepage:65001', '/warn:4', "/resource:$root\assets\pack.zip,pack.zip", "/resource:$root\assets\map.png,map.png", "/resource:$root\assets\fonts\Figtree-Regular.ttf,font1", "/resource:$root\assets\fonts\Figtree-SemiBold.ttf,font2") + $refs
$src = Get-ChildItem "$root\src\*.cs" | ForEach-Object FullName
$exe = "$root\Deadlock Match Report.exe"
& $csc @common /target:winexe "/win32icon:$root\assets\app.ico" "/out:$exe" $src
if ($LASTEXITCODE) { throw 'Build failed' }
"Built $exe ($([math]::Round((Get-Item $exe).Length / 1KB)) KB)"
if ($Test) {
    $out = Join-Path ([IO.Path]::GetTempPath()) 'dmr-tests.exe'
    & $csc @common /target:exe /main:DeadlockReport.Tests "/out:$out" $src (Get-ChildItem "$root\tests\*.cs" | ForEach-Object FullName)
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & $out @args
    if ($LASTEXITCODE) { throw 'Tests failed' }
}
