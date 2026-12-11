param([string]$PacksDirectory,[string]$BuildDirectory="",[string]$SourceDirectory="")
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot
$taskBuild=if($BuildDirectory){(Resolve-Path $BuildDirectory).Path}else{(Resolve-Path (Join-Path $taskRoot 'Distribution\Build')).Path}
if(!$SourceDirectory){$SourceDirectory=Join-Path $taskRoot 'Source'}
$locator=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$c=& $locator -latest -products '*' -find 'MSBuild/**/Bin/Roslyn/csc.exe'|Select-Object -First 1
$refs=@('/nologo','/target:exe','/platform:x64','/codepage:65001','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:System.Xml.Linq.dll','/r:System.Windows.Forms.dll',('/r:'+$taskBuild+'\Pathing.dll'))
$refs+=@(Get-ChildItem (Join-Path $taskBuild 'references') -File|Where-Object {$_.Extension -eq '.dll' -or $_.Name -eq 'Blish HUD.exe'}|ForEach-Object {'/r:'+$_.FullName})
$facade=Get-ChildItem -Path 'C:\Program Files*\Microsoft Visual Studio\*\*\Common7\IDE\Remote Debugger\x64\netstandard.dll'|Select-Object -First 1
$refs+='/r:'+$facade.FullName
& $c $refs ('/out:'+$taskBuild+'\ReplayNativeTests.exe') (Join-Path $PSScriptRoot 'ReplayNativeTests.cs') (Join-Path $PSScriptRoot 'ProbeStandardBehaviorFilter.cs')
if($LASTEXITCODE -ne 0){throw 'Replay test compilation failed'}
& "$taskBuild/ReplayNativeTests.exe" $taskBuild $PacksDirectory
if($LASTEXITCODE -ne 0){throw 'Replay tests failed'}

# Exercise the real ReplayMenu against the official host mouse-down guard.
& $c /nologo /target:exe /codepage:65001 ("/out:"+$PSScriptRoot+"\ReplayMenuMouseLifecycle.exe") (Join-Path $PSScriptRoot "ReplayMenuMouseLifecycle.cs") (Join-Path $SourceDirectory "UI\Controls\ReplayMenu.cs")
if($LASTEXITCODE -ne 0){throw "Mouse lifecycle compilation failed"}
& (Join-Path $PSScriptRoot "ReplayMenuMouseLifecycle.exe")
if($LASTEXITCODE -ne 0){throw "Mouse lifecycle checks failed"}
