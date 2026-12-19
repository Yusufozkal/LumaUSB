    # Read-only inventory and health. Never initialise, mount, alter or eject a target here.
    if ($r.Write -or $r.Op -notin 'list','inventory','health','guard') { throw 'Yalnızca inceleme yapılabilir.' }
    function LocalBus($d) {
        return ($null -ne $d -and [string]$d.BusType -in 'ATA','3','SATA','11','NVMe','17','SAS','10','RAID','8','SCSI','1','SD','12','MMC','13','UFS','19' -and
          $d.IsOffline -eq $false -and !$d.IsClustered -and $d.Size -gt 0 -and $d.Number -ge 0 -and $d.Path -and $d.LogicalSectorSize -gt 0)
    }
    function MatchPhysical($d,$physical) {
        $pd=@($physical | Where-Object {
            [string]$_.DeviceId -ceq [string]$d.Number -and $_.Size -eq $d.Size -and
            ([string]$_.BusType -eq [string]$d.BusType -or ([string]$_.BusType -in '7','USB' -and [string]$d.BusType -in '7','USB')) -and
            (!$_.SerialNumber -or !$d.SerialNumber -or ([string]$_.SerialNumber).Trim() -eq ([string]$d.SerialNumber).Trim())
        })
        if ($pd.Count -eq 1) { return $pd[0] }
    }
    function MediaName($pd) {
        if ([string]$pd.MediaType -in '3','HDD') { return 'HDD' }
        if ([string]$pd.MediaType -in '4','SSD') { return 'SSD' }
        return ''
    }
    if ($r.Op -ne 'guard') {
        $physical=@()
        try { $physical=@(Get-PhysicalDisk -ErrorAction Stop) } catch {}
    }
    if ($r.Op -in 'list','inventory') {
        $devices=@()
        $skipped=0
        foreach ($d in @(Get-Disk | Sort-Object Number)) {
            $observe=($r.Op -eq 'inventory' -and (LocalBus $d))
            if ($observe -or (SafeDisk $d)) {
                try {
                    $item=Describe $d $observe
                    $item.Media=MediaName (MatchPhysical $d $physical)
                    $devices+=$item
                } catch { $skipped++ }
            }
        }
        return @{ Disks=$devices; Skipped=$skipped }
    }
    if ($r.Monitor) {
        $found=@(Get-Disk -Number ([int]$r.Id))
        if ($found.Count -ne 1 -or !(LocalBus $found[0]) -or (Identity $found[0]) -cne $r.Key -or [string]$found[0].BusType -ne $r.Bus) {
            throw 'Disk bağlantısı değişti. Listeyi yenileyin.'
        }
        $d=$found[0]
        $item=Describe $d $true
        if ($item.Layout -cne $r.Layout -or $item.SystemDisk -ne $r.SystemDisk -or $item.Partial -ne $r.Partial) { throw 'Disk düzeni veya sistem durumu değişti.' }
    } else {
        $d=CheckedDisk
        if ($r.Op -eq 'health') { $item=Describe $d }
    }
    if ($r.Op -eq 'guard') { return @{} }
    if ($r.Op -eq 'health') {
        $info=@{Disk=$item;Status=[string]$d.OperationalStatus;SensorSource='';SensorError=''}
        $pd=@(MatchPhysical $d $physical)
        if ($pd.Count -eq 1) { $item.Media=MediaName $pd[0] }
        $info.Media=$item.Media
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
