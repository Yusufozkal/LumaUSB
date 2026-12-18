param([string]$Dest='')
$ErrorActionPreference='Stop'
if(!$Dest){$Dest=Join-Path $PSScriptRoot 'bin\fixtures'}
$dir=[IO.Path]::GetFullPath((Join-Path $Dest ('protect-'+[guid]::NewGuid().ToString('N'))))
$null=[IO.Directory]::CreateDirectory($dir)
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Protect.ps1'))
$start=$source.IndexOf('$secure=ConvertTo-SecureString')
$end=$source.IndexOf("[Console]::WriteLine('LUMA_OK")
if($start -lt 0 -or $end -lt $start){throw 'Unexpected program'}
$unit=$source.Substring($start,$end-$start)
$mocked='Get-Disk|Get-Partition|Get-Volume|Get-BitLockerVolume|Add-BitLockerKeyProtector|Enable-BitLocker'
$unit=$unit -replace "\b($mocked)\b",'Mock-$1'
$tokens=$null;$errors=$null
$ast=[Management.Automation.Language.Parser]::ParseInput($unit,[ref]$tokens,[ref]$errors)
if($errors) {throw $errors[0]}
foreach($cmd in $ast.FindAll({param($n) $n -is [Management.Automation.Language.CommandAst]},$true)) {
    $name=$cmd.GetCommandName()
    if($name -notmatch "^Mock-($mocked)$" -and $name -notin 'ConvertTo-SecureString','CheckVolume','Where-Object') {throw "Unexpected command $name"}
}
$mockBody=[scriptblock]::Create($unit)
function Mock-Get-Disk($Number) {
    $script:checks++
    if($script:checks -eq $script:swapAt){$diskState.SerialNumber='SWAPPED'}
    return $script:diskState
}
function Mock-Get-Partition($Disk){return $script:partition}
function Mock-Get-Volume($Partition){return $script:volume}
function Mock-Get-BitLockerVolume($MountPoint){return $script:protection}
function Mock-Add-BitLockerKeyProtector($MountPoint,[switch]$RecoveryPasswordProtector,[switch]$Confirm) {
    if($MountPoint -ne 'R:' -or !$RecoveryPasswordProtector -or $Confirm){throw 'Invalid recovery settings'}
    $script:ops+='recovery'
    $script:protection.KeyProtector=@([pscustomobject]@{KeyProtectorType='RecoveryPassword';KeyProtectorId='MOCK';RecoveryPassword=$script:fakeKey})
}
function Mock-Enable-BitLocker($MountPoint,$EncryptionMethod,[switch]$PasswordProtector,$Password,[switch]$Confirm) {
    if($MountPoint -ne 'R:' -or $EncryptionMethod -ne 'Aes256' -or !$PasswordProtector -or $Password -isnot [Security.SecureString] -or $Confirm){throw 'Invalid password settings'}
    if(!([IO.File]::ReadAllText($data.Backup)).EndsWith($script:fakeKey)){throw 'No recovery key before enable'}
    $script:ops+='enable'
    $script:protection.VolumeStatus='EncryptionInProgress'
    $script:protection.KeyProtector+=[pscustomobject]@{KeyProtectorType='Password';KeyProtectorId='MOCKP'}
    if($script:lostKey){$script:protection.KeyProtector=@($script:protection.KeyProtector[1])}
}
function New-Fixture {
    $script:ops=@();$script:checks=0;$script:swapAt=-1;$script:lostKey=$false
    $script:fakeKey=(@('000000')*8) -join '-'
    $script:diskState=[pscustomobject]@{Number=72;Size=64GB;BusType='USB';Path='Mock';UniqueId='Mock';SerialNumber='Mock';FriendlyName='Demo';LogicalSectorSize=512;IsSystem=$false;IsBoot=$false;IsClustered=$false;IsOffline=$false;IsReadOnly=$false}
    $script:partition=[pscustomobject]@{PartitionNumber=2;DriveLetter='R';Size=40GB;Offset=128MB;IsReadOnly=$false;IsBoot=$false;IsSystem=$false}
    $script:volume=[pscustomobject]@{Path='GUID-EXAMPLE'}
    $script:protection=[pscustomobject]@{VolumeType='Data';VolumeStatus='FullyDecrypted';KeyProtector=@()}
    $script:data=[pscustomobject]@{Id=72;Size=64GB;Key='72|68719476736|Mock|Mock|Mock|Demo|512';Part=2;Offset=128MB;PartSize=40GB;Letter='R';Guid='GUID-EXAMPLE';Password='TEST-ONLY-luma';Backup=(Join-Path $dir (([guid]::NewGuid().ToString('N'))+'.txt'))}
}
$script:count=0
function Scenario($label,$modify,$expected='',[bool]$shouldFail=$true) {
    New-Fixture
    & $modify
    $failed=$false
    try {& $mockBody} catch {$failed=$true;$reason=$_.Exception.Message}
    if(($script:ops -join ',') -ne $expected -or $failed -ne $shouldFail){throw "FAIL $label $script:ops $reason"}
    $script:count++;"PASS $label"
}
Scenario 'Save verified external key before password encryption' {} 'recovery,enable' $false
Scenario 'Unrelated serial' {$diskState.SerialNumber='X'}
Scenario 'Internal drive' {$diskState.BusType='NVMe'}
Scenario 'System disk' {$diskState.IsSystem=$true}
Scenario 'Boot disk' {$diskState.IsBoot=$true}
Scenario 'Write-protected disk' {$diskState.IsReadOnly=$true}
Scenario 'Offline disk' {$diskState.IsOffline=$true}
Scenario 'Changed offset' {$partition.Offset=256MB}
Scenario 'Changed partition length' {$partition.Size=32GB}
Scenario 'Changed partition number' {$partition.PartitionNumber=1}
Scenario 'Different drive letter' {$partition.DriveLetter='A'}
Scenario 'Unexpected volume identity' {$volume.Path='OTHER'}
Scenario 'Short password' {$data.Password='Test'}
Scenario 'OS volume' {$protection.VolumeType='OperatingSystem'}
Scenario 'Already encrypted' {$protection.VolumeStatus='FullyEncrypted'}
Scenario 'Existing protector' {$protection.KeyProtector=@([pscustomobject]@{KeyProtectorType='Password'})}
Scenario 'Existing recovery file is preserved' {[IO.File]::WriteAllText($data.Backup,'DATA')}
if([IO.File]::ReadAllText($data.Backup) -cne 'DATA'){throw 'Overwritten recovery file'}
Scenario 'Unavailable backup location before protector' {$data.Backup=Join-Path $dir 'missing\key.txt'}
Scenario 'Device swapped before key creation' {$script:swapAt=2}
Scenario 'Invalid recovery key blocks enable' {$script:fakeKey='bad'} 'recovery'
Scenario 'Swap before encryption blocks enable' {$script:swapAt=3} 'recovery'
Scenario 'Post-check requires recovery protector' {$script:lostKey=$true} 'recovery,enable'
"PASSED $script:count protection checks, all storage commands mocked"
