$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$WarningPreference='SilentlyContinue'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$phase='Ön kontrol'
try {
    Import-Module "$PSHOME\Modules\Storage\Storage.psd1"
    Import-Module "$PSHOME\Modules\BitLocker\BitLocker.psd1"
    $data=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String([Console]::ReadLine())) | ConvertFrom-Json
    $secure=ConvertTo-SecureString -String $data.Password -AsPlainText -Force
    $data.Password=$null
    if (!$secure -or $secure.Length -lt 12 -or $secure.Length -gt 128) {throw 'Parola uzunluğu geçersiz.'}
    function CheckVolume {
        $disk=Get-Disk -Number ([int]$data.Id)
        $keyNow=[string]::Join('|',@($disk.Number,$disk.Size,$disk.Path,$disk.UniqueId,$disk.SerialNumber,$disk.FriendlyName,$disk.LogicalSectorSize))
        if(!$disk -or $keyNow -cne $data.Key -or $disk.BusType -ne 'USB' -or $disk.IsSystem -ne $false -or $disk.IsBoot -ne $false -or
            $disk.IsReadOnly -ne $false -or $disk.IsOffline -ne $false -or $disk.Size -ne $data.Size -or
            $disk.IsClustered -or $data.Letter -notmatch '^[A-Z]$' -or ($data.Letter+':') -eq $env:SystemDrive){throw 'USB değişti.'}
        $p=@(Get-Partition -Disk $disk | Where-Object {$_.PartitionNumber -eq $data.Part -and $_.DriveLetter -eq $data.Letter})
        if($p.Count -ne 1 -or $p[0].IsSystem -or $p[0].IsBoot -or $p[0].IsReadOnly -or $p[0].Offset -ne $data.Offset -or $p[0].Size -ne $data.PartSize){throw 'Bölüm doğrulanamadı.'}
        $v=@(Get-Volume -Partition $p[0])
        if($v.Count -ne 1 -or !$v[0].Path -or $v[0].Path -ne $data.Guid){throw 'Hedef birim değişti.'}
    }
    CheckVolume
    $mount=$data.Letter+':'
    $status=Get-BitLockerVolume -MountPoint $mount
    if(!$status -or $status.VolumeType -eq 'OperatingSystem' -or $status.VolumeStatus -ne 'FullyDecrypted' -or @($status.KeyProtector | Where-Object {$_}).Count -ne 0){ throw 'Sadece koruyucusu olmayan, şifresiz veri birimleri seçilebilir.'}
    if([IO.File]::Exists($data.Backup) -or [IO.Path]::GetPathRoot($data.Backup) -eq ($mount+'\')){throw 'Ayrı bir kurtarma konumu seçin.'}
    $phase='Anahtar dosyası hazırlanıyor'
    $f=[IO.File]::Open($data.Backup,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
    try {
    $phase='Kurtarma anahtarı oluşturuluyor'
    CheckVolume
    $null=Add-BitLockerKeyProtector -MountPoint $mount -RecoveryPasswordProtector -Confirm:$false
    $key=@((Get-BitLockerVolume -MountPoint $mount).KeyProtector | Where-Object {$_.KeyProtectorType -eq 'RecoveryPassword'})
    if($key.Count -ne 1 -or $key[0].RecoveryPassword -notmatch '^\d{6}(-\d{6}){7}$'){throw 'Kurtarma anahtarı doğrulanamadı.'}
    $phase='Anahtar kaydediliyor'
    $out="BitLocker · "+$mount+[Environment]::NewLine+$key[0].KeyProtectorId+[Environment]::NewLine+$key[0].RecoveryPassword
    $buf=[Text.Encoding]::UTF8.GetBytes($out);$f.Write($buf,0,$buf.Length);$f.Flush($true)
    } finally {$f.Dispose()}
    if([IO.File]::ReadAllText($data.Backup) -cne $out){throw 'Kurtarma anahtarı diskte doğrulanamadı.'}
    CheckVolume
    $phase='BitLocker etkinleştiriliyor'
    $null=Enable-BitLocker -MountPoint $mount -EncryptionMethod Aes256 -PasswordProtector -Password $secure -Confirm:$false
    $final=Get-BitLockerVolume -MountPoint $mount
    if($final.VolumeStatus -notin 'EncryptionInProgress','FullyEncrypted' -or !($final.KeyProtector | Where-Object {$_.KeyProtectorType -eq 'Password'})){throw 'BitLocker durumunu Windows üzerinden kontrol edin.'}
    if(!($final.KeyProtector | Where-Object {$_.KeyProtectorId -eq $key[0].KeyProtectorId -and $_.KeyProtectorType -eq 'RecoveryPassword'})){throw 'Anahtar doğrulanamadı.'}
    [Console]::WriteLine('LUMA_OK '+[string]$final.EncryptionPercentage)
} catch {
    [Console]::WriteLine('LUMA_ERR '+$phase+' aşamasında Windows işlemi tamamlayamadı. BitLocker yönetiminden koruyucuları ve şifreleme durumunu kontrol edin. Hata '+$_.Exception.HResult)
    exit 1
} finally { if($secure){$secure.Dispose()} }
