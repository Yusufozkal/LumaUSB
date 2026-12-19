param([string]$Dest='')
$ErrorActionPreference='Stop'
if(!$Dest){$Dest=Join-Path $PSScriptRoot 'bin'}
$null=New-Item -Path $Dest -ItemType Directory -Force
$guide=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Guide.template.html'))
$icon=[IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'Luma.ico'))
$i=6+4*16
$logo=[Convert]::ToBase64String($icon,[BitConverter]::ToInt32($icon,$i+12),[BitConverter]::ToInt32($icon,$i+8))
$guide=$guide.Replace('@@LOGO@@',$logo)
$names=@{HOME='auto-devices';ACTIONS='actions';DETAIL='all-devices';PLAN='plan-Format';UNIT='units-help';SCAN='surface-result';SETUP='setup-dark';STUDIO='studio';EXCLUDE='exclude';LOCK='lock1'}
foreach($key in $names.Keys){
    $path=Join-Path $PSScriptRoot ('docs\'+$names[$key]+'.png')
    $bytes=[IO.File]::ReadAllBytes($path)
    $guide=$guide.Replace('@@'+$key+'@@',[Convert]::ToBase64String($bytes))
}
if($guide.Contains('@@') -or ($guide -split 'data:image/png;base64,iVBOR').Count -ne ($names.Count+2)){throw 'Guide images missing.'}
$target=Join-Path (Resolve-Path -LiteralPath $Dest).Path 'LumaUSB-Kilavuz.html'
[IO.File]::WriteAllText($target,$guide,(New-Object System.Text.UTF8Encoding($false)))
Write-Output $target
