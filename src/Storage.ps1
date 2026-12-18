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
function ListParts($d) {
    if ([string]$d.PartitionStyle -in 'RAW','0') { return }
    $parts = @(Get-Partition -Disk $d -ErrorAction SilentlyContinue | Sort-Object PartitionNumber)
    if ($null -ne $d.NumberOfPartitions -and $d.NumberOfPartitions -ne $parts.Count) { throw 'Bölüm tablosu eksik okundu.' }
    foreach ($p in $parts) {
        if ($p.IsBoot -or $p.IsSystem -or $p.DiskNumber -ne $d.Number) { throw 'Korunan bölüm.' }
        $letter = ([string]$p.DriveLetter).Trim([char]0)
        if ($letter -and ($letter -notmatch '^[A-Z]$' -or ($letter + ':') -eq $env:SystemDrive)) { throw 'Sistem birimi.' }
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
function Describe($d) {
    $pp = @(ListParts $d)
    return [pscustomobject]@{ Id=[int]$d.Number; Name=[string]$d.FriendlyName; Serial=([string]$d.SerialNumber).Trim()
      Key=(Identity $d); Layout=(Layout $d $pp); Size=[long]$d.Size; ReadOnly=($d.IsReadOnly -ne $false)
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
    if ($r.Op -eq 'list') {
        $devices = @()
        $skipped=0
        foreach ($d in @(Get-Disk)) {
            if (SafeDisk $d) {
                try { $devices += (Describe $d) } catch { $skipped++ }
            }
        }
        return @{ Disks=$devices; Skipped=$skipped }
    }
    if ($r.Op -eq 'mount') {
        $iso=Get-DiskImage -ImagePath $r.Path
        $own=!$iso.Attached
        if ($own) { $iso=Mount-DiskImage -ImagePath $r.Path -StorageType ISO -Access ReadOnly -PassThru }
        try {
            for ($i=0; $i -lt 20; $i++) {
                $vol=@(Get-Volume -DiskImage $iso -ErrorAction SilentlyContinue | Where-Object { $_.DriveLetter -match '^[A-Z]$' })
                if ($vol.Count -eq 1) { return @{ Value=[string]$vol[0].DriveLetter; Own=$own } }
                Start-Sleep -Milliseconds 350
            }
            throw 'ISO için sürücü harfi alınamadı.'
        } catch {
            if ($own) { Dismount-DiskImage -ImagePath $r.Path | Out-Null }
            throw
        }
    }
    if ($r.Op -eq 'unmount') { Dismount-DiskImage -ImagePath $r.Path | Out-Null; return @{} }
    $d=CheckedDisk
    if ($r.Op -eq 'guard') { return @{} }
    if ($r.Op -eq 'health') {
        $info=@{Disk=(Describe $d);Status=[string]$d.OperationalStatus;SensorSource='';SensorError=''}
        $pd=@()
        try {
            $pd=@(Get-PhysicalDisk -DeviceNumber ([string]$d.Number) | Where-Object {
                [string]$_.BusType -in 'USB','7' -and $_.Size -eq $d.Size -and [int]$_.DeviceId -eq $d.Number
            })
            if ($pd.Count -eq 1) { $info.Media=[string]$pd[0].MediaType }
        } catch {}
        $extraTemp=$null
        $counter=@()
        try { $counter=@(Get-StorageReliabilityCounter -Disk $d -ErrorAction Stop) }
        catch { $info.SensorError=$_.Exception.Message }
        $info.SensorSource='Windows'
        $incomplete=($counter.Count -ne 1 -or !$counter[0].Temperature -or $counter[0].Temperature -eq 255)
        if ($incomplete -and $pd.Count -eq 1) {
            try {
                $more=@(Get-StorageReliabilityCounter -PhysicalDisk $pd[0] -ErrorAction Stop)
                if($more.Count -eq 1){
                    if($counter.Count -ne 1){
                        $counter=$more
                        $info.SensorSource='Fiziksel disk'
                    } elseif($more[0].Temperature -gt 0 -and $more[0].Temperature -lt 151) {
                        $extraTemp=$more[0].Temperature
                        $info.SensorSource='Windows ve fiziksel disk'
                    }
                    $info.SensorError=''
                }
            } catch { if($counter.Count -ne 1){$info.SensorError=$_.Exception.Message} }
        }
        if ($counter.Count -eq 1) {
            $c=$counter[0]
            $temp=if($extraTemp){$extraTemp}else{$c.Temperature}
            $info.Sensor=@{ Temperature=$temp; Maximum=$c.TemperatureMax; Wear=$c.Wear
              Hours=$c.PowerOnHours; ReadErrors=$c.ReadErrorsUncorrected; WriteErrors=$c.WriteErrorsUncorrected
              ReadTotal=$c.ReadErrorsTotal; WriteTotal=$c.WriteErrorsTotal; ReadLatency=$c.ReadLatencyMax; WriteLatency=$c.WriteLatencyMax }
        } else { $info.SensorSource='' }
        return $info
    }
    if (!$r.Write) { throw 'Yazma yetkisi yok.' }
    if ($r.Op -in 'reset','format' -and $r.Fs -notin 'FAT32','NTFS','exFAT') { throw 'Geçersiz dosya sistemi.' }
    $letters=@(ListParts $d | Where-Object { $_.Letter } | ForEach-Object { $_.Letter + ':' })
    foreach($page in @(Get-CimInstance -ClassName Win32_PageFileUsage)) {
        if ($page.Name -and $letters -contains $page.Name.Substring(0,2)) { throw 'Bu disk Windows disk belleği dosyasını içeriyor.' }
    }
    $d=CheckedDisk
    if ($r.Op -in 'rename','format','repairGuard') {
        $p=@(Get-Partition -Disk $d | Where-Object { $_.PartitionNumber -eq $r.Part -and $_.DriveLetter -eq $r.Letter })
        if ($p.Count -ne 1 -or $r.Letter -notmatch '^[A-Z]$') { throw 'Hedef bölüm bulunamadı.' }
        if ($r.Op -eq 'repairGuard') {
            if ($p[0].IsBoot -or $p[0].IsSystem -or $p[0].IsReadOnly) { throw 'Korunan bölüm.' }
            $v=@(Get-Volume -Partition $p[0])
            if ($v.Count -ne 1 -or $v[0].FileSystem -notin 'FAT','exFAT','NTFS','FAT32' -or !$v[0].Path) { throw 'Onarım için dosya sistemi olan bir bölüm seçin.' }
            return @{Value=[string]$v[0].Path}
        }
        if ($r.Op -eq 'rename') {
            $v=@(Get-Volume -Partition $p[0])
            if ($v.Count -ne 1) { throw 'Birim bulunamadı.' }
            Set-Volume -InputObject $v[0] -NewFileSystemLabel $r.Label | Out-Null
            return @{}
        }
        $part=$p[0]
    } elseif ($r.Op -in 'reset','clear','isolate') {
        if ($r.Op -eq 'isolate') {
            $a=[long]$r.SliceStart
            $n=[long]$r.SliceSize
            if($r.Style -ne 'GPT' -or $r.Fs -ne 'exFAT' -or $a -lt 32MB -or $n -lt 256MB -or $a%1MB -or $n%1MB -or $a+$n -gt $d.Size-32MB){ throw 'Yalıtım aralığı geçersiz.' }
        }
        if ($r.Op -eq 'reset' -and $r.Style -notin 'MBR','GPT') { throw 'Geçersiz düzen.' }
        if ([string]$d.PartitionStyle -notin 'RAW','0') {
            Clear-Disk -InputObject $d -RemoveData -RemoveOEM -Confirm:$false | Out-Null
        }
        $d=CheckedDisk $false
        if ([string]$d.PartitionStyle -notin 'RAW','0' -or $d.NumberOfPartitions -gt 0) { throw 'Disk sıfırlanamadı.' }
        if ($r.Op -eq 'clear') { return @{} }
        Initialize-Disk -InputObject $d -PartitionStyle $r.Style | Out-Null
        $d=CheckedDisk $false
        $argsNew=@{InputObject=$d; AssignDriveLetter=$true}
        if ($r.Style -eq 'MBR' -and $r.Fs -eq 'FAT32') { $argsNew.MbrType='FAT32' }
        if ($r.Op -eq 'isolate') { $argsNew.Offset=[uint64]$a; $argsNew.Size=[uint64]$n }
        elseif ($r.Fs -eq 'FAT32' -and $d.Size -gt 32GB) { $argsNew.Size=31GB }
        else { $argsNew.UseMaximumSize=$true }
        $part=New-Partition @argsNew
        if ($r.Op -eq 'isolate' -and ($part.Offset -ne $a -or $part.Size -ne $n)) { throw 'Bölüm sınırları beklenenden farklı.' }
        if ($part.DiskNumber -ne $d.Number) { throw 'Yeni bölüm doğrulanamadı.' }
        $null=CheckedDisk $false
    } else { throw 'Tanımsız işlem.' }
    if ($part.IsBoot -or $part.IsSystem -or $part.DiskNumber -ne $d.Number) {throw 'Korunan hedef.'}
    $fmt=@{Partition=$part; FileSystem=$r.Fs; NewFileSystemLabel=$r.Label; Full=[bool]$r.Full; Confirm=$false; Force=$true}
    if ($r.Unit -gt 0) { $fmt.AllocationUnitSize=[uint32]$r.Unit }
    Format-Volume @fmt | Out-Null
    $d=CheckedDisk $false
    return @{ Disk=(Describe $d); Value=[string]$part.PartitionNumber }
}
try {
    $response=RunRequest
    [Console]::WriteLine((ConvertTo-Json -InputObject $response -Compress -Depth 8))
} catch {
    [Console]::WriteLine((ConvertTo-Json -InputObject @{ Error=$_.Exception.Message } -Compress))
    exit 1
}
