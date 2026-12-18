param([string]$Dest='')
$ErrorActionPreference='Stop'
if (!$Dest) {$Dest=Join-Path $PSScriptRoot 'bin\tests'}
$null=New-Item -Path $Dest -ItemType Directory -Force
$Dest=(Resolve-Path -LiteralPath $Dest).Path
$ui=Join-Path $Dest 'screens'
$fixtures=Join-Path $Dest 'fixtures'
& "$PSScriptRoot\Build.ps1" -Test -Dest $Dest
& "$PSScriptRoot\BuildSetup.ps1" -Test -Dest $Dest
$tests=Join-Path $Dest 'LumaTest.exe'
$installer=Join-Path $Dest 'SetupTest.exe'
function Invoke-LocalCheck([string]$Name,[string]$Executable,[string[]]$Parameters) {
    $result=@(& $Executable @Parameters)
    if ($LASTEXITCODE -ne 0) {throw "$Name failed ($LASTEXITCODE)."}
    $result | Set-Content -LiteralPath (Join-Path $Dest ($Name+'.txt')) -Encoding utf8
    $n=@($result | Where-Object {$_ -match '^(OK|PASS) '}).Count
    if ($n -lt 1) {throw "No results for $Name"}
    Write-Host "$Name - $n passed"
    return $n
}
$count=0
$count+=Invoke-LocalCheck 'core' $tests @('core',$fixtures)
$count+=Invoke-LocalCheck 'interaction' $tests @('interact',$ui)
$count+=Invoke-LocalCheck 'installer' $installer @($fixtures,$ui)
if(Test-Path -LiteralPath (Join-Path $env:ProgramFiles '7-Zip\7z.exe')) {
    $count+=Invoke-LocalCheck 'iso' $tests @('iso',$fixtures)
}else{Write-Warning '7-Zip missing. Optional ISO fixture tests skipped.'}
foreach($testScript in 'StorageTests','ProtectionTests') {
    if($testScript -eq 'ProtectionTests'){
        $items=@(& "$PSScriptRoot\$testScript.ps1" -Dest $fixtures)
    }else{$items=@(& "$PSScriptRoot\$testScript.ps1")}
    $items | Set-Content -LiteralPath (Join-Path $Dest ($testScript+'.txt')) -Encoding utf8
    $n=@($items | Where-Object {$_ -match '^PASS '}).Count
    if($n -lt 1) {throw "No results for $testScript"}
    $count+=$n
    Write-Host "$testScript - $n passed"
}
& $tests render $ui | Set-Content -LiteralPath (Join-Path $Dest 'screens.txt') -Encoding utf8
if($LASTEXITCODE -ne 0){throw 'UI render failed'}
Write-Host "$count checks passed. No physical disk actions or live installation."
