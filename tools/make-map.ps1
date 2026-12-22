# Redraws assets\map.png, the background of the Macro tab, from the matches saved on this PC.
# Run this after a Deadlock patch changes the map and you have played some matches on it, then run build.ps1.
# Matches from before the change would mix the old streets in, so point -Matches at a folder with only the new ones.
param([string]$Matches = "$env:LOCALAPPDATA\DeadlockMatchReport\matches")
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$refs = 'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Security.dll', 'System.IO.Compression.dll', 'System.Web.Extensions.dll' | ForEach-Object { "/r:$_" }
$exe = Join-Path ([IO.Path]::GetTempPath()) 'dmr-map.exe'
& $csc /nologo /optimize+ /codepage:65001 /target:exe /main:DeadlockReport.MakeMap "/out:$exe" "/resource:$root\assets\pack.zip,pack.zip" @refs (Get-ChildItem "$root\src\*.cs" | ForEach-Object FullName) "$root\tools\MakeMap.cs"
if ($LASTEXITCODE) { throw 'Build failed' }
& $exe $Matches "$root\assets\map.png"
if ($LASTEXITCODE) { throw 'Drawing the map failed' }
Remove-Item $exe
"Wrote $root\assets\map.png ($([math]::Round((Get-Item "$root\assets\map.png").Length / 1KB)) KB)"
