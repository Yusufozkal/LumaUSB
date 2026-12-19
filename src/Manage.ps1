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
