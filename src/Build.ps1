param([switch]$Test,[string]$Dest='')
$ErrorActionPreference='Stop'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!$Dest) {$Dest=Join-Path $PSScriptRoot 'bin'}
$null=New-Item -Path $Dest -ItemType Directory -Force
$file=if($Test){'LumaTest.exe'}else{'LumaUSB.exe'}
$output=Join-Path $Dest $file
$argsBuild=@('/nologo','/platform:x64','/optimize+','/codepage:65001','/utf8output',"/out:$output","/win32manifest:$PSScriptRoot\app.manifest","/lib:$fx\WPF",
    '/r:System.Xaml.dll','/r:WindowsBase.dll','/r:PresentationCore.dll','/r:PresentationFramework.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll')
if ($Test){$argsBuild+='/target:exe','/define:TEST','/main:Luma.Tests'}
else {$argsBuild+='/target:winexe','/main:Luma.Program'}
if(Test-Path "$PSScriptRoot\Luma.ico") {$argsBuild+="/win32icon:$PSScriptRoot\Luma.ico"}
foreach($res in 'Drive.xaml','Solid.xaml','Platter.xaml','Styles.xaml','Logo.xaml','Storage.ps1','Inventory.ps1','Manage.ps1','Protect.ps1') {$argsBuild+="/resource:$PSScriptRoot\$res,$res"}
$argsBuild+=(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName
& "$fx\csc.exe" @argsBuild
if($LASTEXITCODE -ne 0) {throw 'Build failed.'}
Write-Output $output
