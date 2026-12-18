# Runs the embedded functions against in-memory objects only.
$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Storage.ps1'))
$start=$source.IndexOf('function SafeDisk')
$end=$source.LastIndexOf('try {', $source.IndexOf('$response=RunRequest'))
$unit=$source.Substring($start,$end-$start)
$mocked='Get-DiskImage|Mount-DiskImage|Dismount-DiskImage|Get-CimInstance|Get-PhysicalDisk|Get-StorageReliabilityCounter|Get-Disk|Get-Partition|Get-Volume|Clear-Disk|New-Partition|Initialize-Disk|Format-Volume|Set-Volume'
$unit=$unit -replace "\b($mocked)\b",'Fake-$1'
$tokens=$null
$errors=$null
$ast=[Management.Automation.Language.Parser]::ParseInput($unit,[ref]$tokens,[ref]$errors)
if($errors) {throw $errors[0]}
foreach($cmd in $ast.FindAll({param($node) $node -is [Management.Automation.Language.CommandAst]},$true)) {
    $name=$cmd.GetCommandName()
    if($name -notmatch "^Fake-($mocked)$" -and $name -notin 'SafeDisk','Identity','ListParts','Layout','Describe','CheckedDisk','Where-Object','ForEach-Object','Sort-Object','Start-Sleep','Out-Null') {throw "Unexpected command $name"}
}
. ([scriptblock]::Create($unit))
function Fake-Get-Disk($Number) { return $script:media }
function Fake-Get-Partition($Disk,$ErrorAction) { if ($Disk -ne $script:media) {throw 'Wrong disk'}; return $script:partitions }
function Fake-Get-Volume($Partition,$DiskImage,$ErrorAction) {
    if($DiskImage) {return [pscustomobject]@{DriveLetter='X'}}
    return $script:vol
}
function Fake-Get-CimInstance($ClassName) {return $script:pageFile}
function Fake-Get-PhysicalDisk($DeviceNumber){ return [pscustomobject]@{DeviceId='42';BusType='USB';Size=$script:media.Size;MediaType='SSD'} }
function Fake-Get-StorageReliabilityCounter($Disk,$ErrorAction,$PhysicalDisk) {
    if($PhysicalDisk -and $script:fallback){return [pscustomobject]@{Temperature=27;Wear=4}}
    if ($Disk -ne $script:media){throw 'Unexpected disk'}
    if($script:missingTemp){return [pscustomobject]@{Temperature=0;PowerOnHours=99;Wear=7}}
    if($script:unavailable){ throw 'No sensors on this device' }
    return [pscustomobject]@{ Temperature=33; Wear=8; PowerOnHours=429; ReadErrorsUncorrected=0 }
}
function Fake-Clear-Disk($InputObject,[switch]$RemoveData,[switch]$RemoveOEM,[switch]$Confirm) {
    if($InputObject -ne $script:media -or !$RemoveData -or !$RemoveOEM -or $Confirm) {throw 'Clear arguments'}
    $script:history+='clear'
    $script:media.PartitionStyle='RAW';$script:media.NumberOfPartitions=0;$script:partitions=@()
    if($script:swap) {$script:media.SerialNumber='CHANGED'}
}
function Fake-Initialize-Disk($InputObject,$PartitionStyle) {
    if($InputObject -ne $script:media -or $InputObject.PartitionStyle -ne 'RAW') {throw 'Initialize arguments'}
    $script:history+='init-'+$PartitionStyle
    $script:media.PartitionStyle=$PartitionStyle
}
function Fake-New-Partition($InputObject,[switch]$AssignDriveLetter,[switch]$UseMaximumSize,$Size,$Offset) {
    if($InputObject -ne $script:media -or !$AssignDriveLetter -or (!$UseMaximumSize -and !$Size)) {throw 'Partition arguments'}
    $script:history+='new'
    $script:media.NumberOfPartitions=1
    $script:partitions=@(MakePart)
    if($Size){$script:partitions[0].Size=$Size}
    if($Offset){$script:partitions[0].Offset=$Offset}
    return $script:partitions[0]
}
function Fake-Format-Volume($Partition,$FileSystem,$NewFileSystemLabel,[switch]$Full,[switch]$Force,[switch]$Confirm,$AllocationUnitSize) {
    if($Partition -ne $script:partitions[0] -or !$Force -or $Confirm) {throw 'Format arguments'}
    $script:history+="format-$Full-$FileSystem-$AllocationUnitSize"
    $script:vol.FileSystem=$FileSystem; $script:vol.FileSystemLabel=$NewFileSystemLabel
}
function Fake-Set-Volume($InputObject,$NewFileSystemLabel) {
    if($InputObject -ne $script:vol){throw 'Rename arguments'}
    $script:history+='rename';$script:vol.FileSystemLabel=$NewFileSystemLabel
}
function Fake-Get-DiskImage($ImagePath){return [pscustomobject]@{Attached=$script:attached}}
function Fake-Mount-DiskImage($ImagePath,$StorageType,$Access,[switch]$PassThru){
    if($Access -ne 'ReadOnly' -or $StorageType -ne 'ISO'){throw 'Mount arguments'}
    $script:history+='mount';return [pscustomobject]@{Attached=$true}
}
function Fake-Dismount-DiskImage($ImagePath) {$script:history+='detach'}
function MakePart {
    [pscustomobject]@{DiskNumber=42;PartitionNumber=1;DriveLetter='R';Offset=1MB;Size=63GB;IsBoot=$false;IsSystem=$false;Guid='PART-A'}
}
function SetupCase {
    $script:media=[pscustomobject]@{BusType='USB';Number=42;Path='FAKE';Size=64GB;UniqueId='ID';SerialNumber='SERIAL';FriendlyName='Example';LogicalSectorSize=512;IsBoot=$false;IsSystem=$false;IsOffline=$false;IsReadOnly=$false;IsClustered=$false;PartitionStyle='GPT';NumberOfPartitions=1;Guid='FAKE-GUID'}
    $script:partitions=@(MakePart)
    $script:vol=[pscustomobject]@{Path='GUID123';FileSystem='exFAT';Size=63GB;SizeRemaining=31GB;FileSystemLabel='Example'}
    $script:history=@();$script:attached=$false;$script:swap=$false;$script:pageFile=@()
    $view=Describe $script:media
    $script:r=[pscustomobject]@{Op='reset';Write=$true;Id=42;Key=$view.Key;Layout=$view.Layout;Part=1;Letter='R';Unit=0;Label='Yeni';Fs='exFAT';Full=$false;Style='GPT';Path='fake.iso'}
}
$script:count=0
function Check($result,$name) {if(!$result){throw "FAILED $name ($script:history)"};$script:count++;"PASS $name"}
function Reject($name,$change,$history='') {
    SetupCase
    & $change
    $caught=$false
    try {$null=RunRequest} catch {$caught=$true}
    Check ($caught -and ($script:history -join ',') -eq $history) $name
}
Reject 'internal' {$media.BusType='NVMe'}
Reject 'boot' {$media.IsBoot=$true}
Reject 'system' {$media.IsSystem=$true}
Reject 'cluster' {$media.IsClustered=$true}
Reject 'unknown boot status' {$media.IsBoot=$null}
Reject 'offline' {$media.IsOffline=$true}
Reject 'read only' {$media.IsReadOnly=$true}
Reject 'page file' {$script:pageFile=@([pscustomobject]@{Name='R:\pagefile.sys'})}
Reject 'system partition' {$partitions[0].IsSystem=$true}
Reject 'system drive' {$partitions[0].DriveLetter=$env:SystemDrive.Substring(0,1)}
Reject 'changed serial' {$media.SerialNumber='New'}
Reject 'changed layout' {$partitions[0].Offset=2MB}
Reject 'changed GUID' {$media.Guid='CHANGED'}
Reject 'missing partition' {$media.NumberOfPartitions=2}
Reject 'lost drive letter' {$partitions[0].DriveLetter=$null}
Reject 'mismatched partition' {$r.Op='format';$r.Part=2}
Reject 'invalid layout' {$r.Style='OTHER'}
Reject 'invalid file system' {$r.Fs='OTHER'}
Reject 'no write flag' {$r.Write=$false}
Reject 'changed while preparing' {$script:swap=$true} 'clear'
SetupCase
$r.Op='list';$res=RunRequest
Check ($res.Disks.Count -eq 1 -and $res.Disks[0].Parts.Count -eq 1 -and !$history.Count) 'list'
SetupCase
$r.Op='format';$r.Full=$true;$r.Unit=4096;$r.Fs='NTFS';$res=RunRequest
Check (($history -join ',') -eq 'format-True-NTFS-4096' -and $res.Disk.Parts[0].Fs -eq 'NTFS') 'full format'
SetupCase
$r.Op='format';$res=RunRequest
Check (($history -join ',') -eq 'format-False-exFAT-') 'quick format'
SetupCase
$r.Fs='FAT32';$r.Style='MBR';$res=RunRequest
Check (($history -join ',') -eq 'clear,init-MBR,new,format-False-FAT32-' -and $res.Disk.Parts[0].Size -eq 31GB) 'FAT32 USB preparation'
SetupCase
$res=RunRequest
Check (($history -join ',') -eq 'clear,init-GPT,new,format-False-exFAT-') 'GPT restore'
SetupCase
$r.Op='clear';$res=RunRequest
Check (($history -join ',') -eq 'clear') 'raw preparation'
SetupCase
$r.Op='rename';$res=RunRequest
Check (($history -join ',') -eq 'rename' -and $vol.FileSystemLabel -eq 'Yeni') 'rename only'
SetupCase
$r.Op='mount';$res=RunRequest
Check ($res.Own -and $res.Value -eq 'X' -and $history[0] -eq 'mount') 'mount read-only'
SetupCase
$attached=$true;$r.Op='mount';$res=RunRequest
Check (!$res.Own -and $res.Value -eq 'X' -and !$history.Count) 'keep pre-mounted ISO'
SetupCase
$r.Write=$false;$r.Op='health';$unavailable=$false;$res=RunRequest
Check ($res.Sensor.Hours -eq 429 -and $res.Sensor.Temperature -eq 33 -and !$history.Count) 'health read only'
$unavailable=$true;$res=RunRequest
Check ($null -eq $res.Sensor -and !$history.Count) 'unsupported health counters'
SetupCase
$r.Op='repairGuard'
$res=RunRequest
Check ($res.Value -eq 'GUID123' -and !$history.Count) 'repair guard just returns verified volume identity'
Reject 'repair guard read-only partition' {$r.Op='repairGuard'; Add-Member -InputObject $partitions[0] -MemberType NoteProperty -Name IsReadOnly -Value $true}
Reject 'repair guard changed USB' {$r.Op='repairGuard';$media.SerialNumber='NEW'}
Reject 'repair guard non USB' {$r.Op='repairGuard';$media.BusType='NVMe'}
Reject 'repair guard changed filesystem' {$r.Op='repairGuard';$vol.FileSystem='RAW'}
SetupCase
$r.Write=$false;$r.Op='health';$unavailable=$true;$fallback=$true
$res=RunRequest
Check ($res.Sensor.Temperature -eq 27 -and $res.Media -eq 'SSD' -and $res.SensorError -eq '' -and !$history.Count) 'alternate physical disk sensor'
$missingTemp=$true;$unavailable=$false;$res=RunRequest
Check ($res.Sensor.Temperature -eq 27 -and $res.Sensor.Hours -eq 99 -and $res.Sensor.Wear -eq 7 -and !$history.Count) 'fill missing temperature while retaining primary counters'
Reject 'isolation prevents misaligned start' {$r.Op='isolate';$r|Add-Member SliceStart (128MB+512);$r|Add-Member SliceSize (1000MB)}
Reject 'isolation refuses empty range before clear' {$r.Op='isolate'}
SetupCase
$r.Op='isolate';$r|Add-Member SliceStart (128MB);$r|Add-Member SliceSize (1000MB)
$res=RunRequest
Check ($res.Disk.Parts[0].Offset -eq 128MB -and $res.Disk.Parts[0].Size -eq 1000MB) 'isolated region exact boundaries'
"PASSED $script:count mock cases"
