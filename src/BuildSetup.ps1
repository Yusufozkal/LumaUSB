param([switch]$Test,[string]$Dest='',[string]$Guide='')
$ErrorActionPreference='Stop'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!$Dest) {$Dest=Join-Path $PSScriptRoot 'bin'}
if (!$Guide) {$Guide=& "$PSScriptRoot\BuildGuide.ps1" -Dest $Dest}
if (!(Test-Path -LiteralPath $Guide -PathType Leaf)) {throw 'Manual not found.'}
$null=New-Item -Path $Dest -ItemType Directory -Force
& "$PSScriptRoot\Build.ps1" -Dest $Dest
$Guide=(Resolve-Path -LiteralPath $Guide).Path
$Dest=(Resolve-Path -LiteralPath $Dest).Path
$file=if($Test){'SetupTest.exe'}else{'LumaUSB-Kurulum.exe'}
$output=Join-Path $Dest $file
$argsBuild=@('/nologo','/platform:x64','/optimize+','/codepage:65001','/utf8output',"/out:$output","/win32manifest:$PSScriptRoot\app.manifest","/lib:$fx\WPF",
    '/r:System.Xaml.dll','/r:WindowsBase.dll','/r:PresentationCore.dll','/r:PresentationFramework.dll',
    "/win32icon:$PSScriptRoot\Luma.ico","/resource:$Dest\LumaUSB.exe,LumaUSB.exe","/resource:$Guide,LumaUSB-Kilavuz.html")
if ($Test){$argsBuild+='/target:exe','/define:INSTALLER,SETUPTEST','/main:Luma.SetupTests'}
else {$argsBuild+='/target:winexe','/define:INSTALLER','/main:Luma.Installer'}
foreach($res in 'Drive.xaml','Styles.xaml','Logo.xaml') {$argsBuild+="/resource:$PSScriptRoot\$res,$res"}
foreach($cs in 'Visual.cs','Personal.cs','Setup.cs','SetupFiles.cs','SetupTests.cs') {$argsBuild+="$PSScriptRoot\$cs"}
& "$fx\csc.exe" @argsBuild
if($LASTEXITCODE -ne 0) {throw 'Setup build failed.'}
Write-Output $output
