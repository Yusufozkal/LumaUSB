$ErrorActionPreference = 'Stop'
$WarningPreference = 'SilentlyContinue'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
Import-Module "$PSHOME\Modules\Storage\Storage.psd1" -ErrorAction Stop
$r = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($env:LUMA_REQUEST)) | ConvertFrom-Json
function SafeDisk($d) {
    return ($null -ne $d -and [string]$d.BusType -in 'USB','7' -and $d.IsBoot -eq $false -and
        $d.IsSystem -eq $false -and $d.IsOffline -eq $false -and !$d.IsClustered -and
        $d.Size -gt 0 -and $d.Number -ge 0 -and $d.Path -and $d.LogicalSectorSize -gt 0)
}
function Identity($d) {
    return [string]::Join('|',@($d.Number,$d.Size,$d.Path,$d.UniqueId,$d.SerialNumber,$d.FriendlyName,$d.LogicalSectorSize))
}
function ListParts($d,[bool]$observe=$false) {
    if ([string]$d.PartitionStyle -in 'RAW','0') { return }
    $parts = @(Get-Partition -Disk $d -ErrorAction SilentlyContinue | Sort-Object PartitionNumber)
    if ($null -ne $d.NumberOfPartitions -and $d.NumberOfPartitions -ne $parts.Count) { throw 'Bölüm tablosu eksik okundu.' }
    foreach ($p in $parts) {
        if ($p.DiskNumber -ne $d.Number -or (!$observe -and ($p.IsBoot -or $p.IsSystem))) { throw 'Korunan bölüm.' }
        $letter = ([string]$p.DriveLetter).Trim([char]0)
        if ($letter -and ($letter -notmatch '^[A-Z]$' -or (!$observe -and ($letter + ':') -eq $env:SystemDrive))) { throw 'Sistem birimi.' }
        $v = $null
        if ($letter) { $v = Get-Volume -Partition $p -ErrorAction SilentlyContinue }
        [pscustomobject]@{ Number=[int]$p.PartitionNumber; Size=[long]$p.Size; Offset=[long]$p.Offset; Id=[string]$p.Guid
          Letter=$letter; Label=[string]$v.FileSystemLabel; Fs=[string]$v.FileSystem; Guid=[string]$v.Path
          Free=[long]$v.SizeRemaining; Capacity=[long]$v.Size }
    }
}
function Layout($d,$parts) {
    return ("$($d.PartitionStyle)|$($d.Guid)|$($d.Signature)|" + [string]::Join(';',@($parts | ForEach-Object {
        "$($_.Number),$($_.Offset),$($_.Size),$($_.Letter),$($_.Id),$($_.Guid),$($_.Fs),$($_.Label)"
    })))
}
function Describe($d,[bool]$observe=$false) {
    $partial=$false
    try { $pp = @(ListParts $d $observe) }
    catch { if(!$observe){throw}; $partial=$true; $pp=@() }
    $os=($d.IsBoot -ne $false -or $d.IsSystem -ne $false)
    if ($observe) {
        foreach ($p in $pp) { if($p.Letter -and ($p.Letter+':') -eq $env:SystemDrive) { $os=$true } }
    }
    return [pscustomobject]@{ Id=[int]$d.Number; Name=[string]$d.FriendlyName; Serial=([string]$d.SerialNumber).Trim()
      Key=(Identity $d); Layout=(Layout $d $pp); Size=[long]$d.Size; ReadOnly=($observe -or $d.IsReadOnly -ne $false)
      Bus=[string]$d.BusType; Media=""; Monitor=$observe; SystemDisk=$os; Partial=$partial
      Style=[string]$d.PartitionStyle; Parts=$pp; Sector=[int]$d.LogicalSectorSize; Health=[string]$d.HealthStatus }
}
function CheckedDisk([bool]$layout=$true) {
    $found = @(Get-Disk -Number ([int]$r.Id))
    if ($found.Count -ne 1 -or !(SafeDisk $found[0]) -or (Identity $found[0]) -cne $r.Key) {
        throw 'USB kimliği değişti. Aygıtları yenileyip tekrar seçin.'
    }
    $d=$found[0]
    if ($layout -and (Layout $d @(ListParts $d)) -cne $r.Layout) { throw 'Bölümler değişti. Listeyi yenileyin.' }
    if ($r.Write -and $d.IsReadOnly -ne $false) { throw 'Disk yazmaya karşı korumalı.' }
    if ($r.Write -and ([string]::IsNullOrWhiteSpace($d.SerialNumber) -and [string]::IsNullOrWhiteSpace($d.UniqueId))) { throw 'USB için benzersiz kimlik alınamadı.' }
    return $d
}
function RunRequest {
    #LUMA_OPERATIONS
}
try {
    $response=RunRequest
    [Console]::WriteLine((ConvertTo-Json -InputObject $response -Compress -Depth 8))
} catch {
    [Console]::WriteLine((ConvertTo-Json -InputObject @{ Error=$_.Exception.Message } -Compress))
    exit 1
}
