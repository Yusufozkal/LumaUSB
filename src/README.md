# Luma USB 3.0

Windows 10/11 x64 için Türkçe WPF masaüstü uygulaması. .NET Framework 4.8 veya üstü ve yerleşik Windows PowerShell Depolama modülü gerekir. Paket yöneticisi ve ek SDK gerekmez.

## İki kullanım modu

**Tam otomatik** ilk açılışta USB üzerinden bağlı aygıtları gösterir. Kartı seçin, işlemi seçin, hazırlığı kontrol edin. Disk türü bildirilmezse geçici bir SSD veya HDD tercihi yapabilirsiniz. Sağlık uyarısı olan sürücülere otomatik modda yazılmaz. Biçimlendirme ve Windows USB’si için hedef numarasıyla ayrıca onay gerekir.

**Detaylı** modda USB’ler ve Windows’un tanıdığı dahili sürücüler ayrı gruplardadır. Sistem diski yalnızca bilgi amaçlı görünür. Uygun diğer dahili disklerde salt okunur sektör taraması yapılabilir. Bu diskler değişiklik yapan komutlara kapalıdır. Biçimlendirme sırasında ayırma biriminin yanındaki soru işareti veya F1, örnek hesabı ve önerileri açar.

## Derleme

Bu klasörde komut dosyalarına izin veren PowerShell açın. Windows x64 ile birlikte gelen .NET Framework C# derleyicisi kullanılır. Derleme için internet veya ek paket gerekmez.

```powershell
.\BuildSetup.ps1
```

Bu komut `bin` klasörüne taşınabilir `LumaUSB.exe`, resimli `LumaUSB-Kilavuz.html` ve her ikisini de içeren `LumaUSB-Kurulum.exe` dosyalarını yazar. Sadece taşınabilir uygulama için `.\Build.ps1` yeterlidir. Alternatif hedef klasör için `-Dest` kullanın.

Gömülü XAML, simge, Storage.ps1, Inventory.ps1, Manage.ps1 ve Protect.ps1 derlemeye eklenir. Uygulama tek EXE olarak çalışır. Sürüm imzasızdır. Üretim sürümünde komut satırından disk işlemi veya sessiz kurulum başlatma seçeneği yoktur.

Kullanıcıya özel kurulum dizini `%LOCALAPPDATA%\Programs\Luma USB` olarak belirlenmiştir. Kısayollar, seçime göre Başlat ve masaüstüne eklenir. Kaldırma kaydı `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\LumaUSB.User` yolundadır. Kaldırıcı, kendi yürütülebilir dosyasını kaldırabilmek için Windows’un geçici dosya klasöründe benzersiz bir kopyadan çalışır. Bu kopya geçici klasörde kalabilir. Yalnızca kendi kurulum kaydındaki dosyaları ve uygulamaya giden kısayolları kaldırır. Kullanım modu, kişisel görünüm ve rozetler `HKCU\Software\Luma USB` anahtarında saklanır. Kaldırma bu tercihleri korur.

## Yerel testler

```powershell
.\Test.ps1
```

Tek komut testleri derler, çalıştırır, WPF görsellerini ve sonuçları `bin\tests` altına kaydeder. İsteğe bağlı ISO testi, deneme WIM dosyası için 7-Zip’in varsayılan konumda kurulu olmasını gerektirir. Kurulu değilse yalnız bu grup atlanır. Testler kendi oluşturduğu klasörlerde ve bellek akışlarında çalışır. Çalışmalar yeni dosyalar oluşturur.

- Core paketi kasa açma ve bütünlük, kurtarma, bozuk sektör benzetimi, sıcaklık, SMART, bölüm sınırları ve disk imajı dosyalarını sınar.
- WPF testleri örnek USB’lerle sayfaları çizer ve düğmelere basar. USB işlemi başlatmaz.
- StorageTests.ps1 ve ProtectionTests.ps1 gerçek Windows depolama ve BitLocker komutlarının yerlerine bellek içi denemeler koyar. Beklenmeyen bir PowerShell komutu görülürse testi durdurur.
- SetupTest, kısayollar dahil kurulum ve kaldırmayı kendi test klasörüne yapar. Kaldırma kaydını geçici bir bellek modeli üzerinde oluşturur, sınar ve geri alır. Gerçek Windows kayıt defterini değiştirmez.
- ISO, Windows IMAPI2FS ile örnek bir UDF kalıbı yazar. Önyükleme dosyaları temsili olduğundan bu bir Windows yükleyicisi değildir.

İsteğe bağlı bütünleşme testleri aşağıdaki komutlardır. Varsayılan test dizisine dahil değiller.

```powershell
.\bin\tests\LumaTest.exe mountcheck .\bin\tests\media
.\bin\tests\LumaTest.exe list
.\bin\tests\LumaTest.exe inventory
.\bin\tests\LumaTest.exe sensors
```

İlk komut kendi ürettiği kaynak ve özelleştirilmiş deneme ISO’larını Windows’ta salt okunur sanal DVD olarak bağlar. İki sürümü, ekleri, otomatik yanıt dosyasını ve kaynak özetini karşılaştırır. Yalnız kendi bağladığı kalıpları ayırır. Diğer üç komut gerçek Windows aygıt meta verilerini sorgular. `list` disk ve bölüm kimliklerini eşleştirir. `inventory` dahili aygıtları ve sağlık bilgisi erişimini de salt okunur olarak denetler. `sensors` sağlık verilerini de sorgular. Kullanıcı dosyaları veya disk yüzeyi taranmaz.

## Kaynak düzeni

- Guided, Plans ve Devices üç adımlı akışı, Units bağlama göre ayırma birimi önerisini oluşturur. GuideTests cihaz sınıflandırmasını, mod değişikliklerini ve korumaları sınar.
- Shell, Visual, Pages, Dialogs, Tools ve HealthView arayüzü oluşturur. Personal ve Missions tercihler ile güvenli görevleri tutar.
- Setup ve SetupFiles ayrı kurulum EXE’sinde derlenir. BuildGuide, Guide.template.html şablonuna docs dizinindeki PNG ekranlarını gömer.
- WindowsImage, Editions ve Studio Windows kurulum yanıtını, WIM sürümlerini ve UEFI önyükleme kataloğunu yönetir. Kaynak ISO salt okunur bağlanır.
- Smart ve Health, Windows sayaçları, yerel sıcaklık arabirimi ve isteğe bağlı smartctl ile rapor üretir.
- DriveLock, Protect.ps1 ve Addons isteğe bağlı araçları, BitLocker koruyucularını ve VeraCrypt’in ayrı sihirbazını yönetir.
- Isolation yalnızca eksiksiz taramada doğrulanmış hataları dışarıda bırakan bir bölüm planı hesaplar.
- Storage.cs ve Storage.ps1 aygıt kimliğini denetler. Inventory.ps1 salt okunur sorguları, Manage.ps1 USB yönetimini yürütür. Kullanıcı değerleri JSON veri alanlarıyla taşınır.
- DirectIO, sektör hizalı erişim ve geçici hız testi dosyasını yönetir.
- Files, Boot, Recovery ve Health, dosya aktarımı, imaj işlemleri, tarama ve raporları içerir.
- Vault, Windows CNG ve .NET şifreleme kitaplıklarını kullanır.

## LUMA0001 kasa dosyası

Dosya, 8 bayt ASCII LUMA0001, 16 bayt rastgele tuz, 16 bayt rastgele IV, şifreli ZIP akışı ve 32 bayt HMAC-SHA-256 etiketi içerir. Parolanın UTF-8 baytlarından PBKDF2-HMAC-SHA-256 ve 600.000 yineleme ile 64 bayt türetilir. İlk 32 bayt AES-256-CBC için, kalan 32 bayt HMAC için kullanılır. PKCS7 dolgusu uygulanır. Etiket başlık ve şifreli veri üzerinde hesaplanır. Şifre çözmeden önce doğrulanır. Bu uygulamaya özgü dosya biçimi bağımsız güvenlik denetiminden geçmemiştir.

## Sınırlar

- Yazma işlemleri Windows’un USB olarak bildirdiği uygun çevrimiçi disklerle sınırlıdır. Sistem ve önyükleme diskleri korumalıdır. Biçimlendirme, bölüm yenileme ve ham imaj yazma hedefteki verileri siler.
- Tam disk kopyası çalışan bir dosya sisteminin anlık görüntüsü değildir. Diğer uygulamalardaki yazmaları önceden durdurun.
- Sağlık sayaçları aygıt ve sürücüye bağlıdır. 256 bölge rengi en ağır gözlenen durumu gösterir. Kırmızı, yeniden denemede de okunamayan mantıksal sektör anlamındadır. Sektör taraması onarım yapmaz.
- Onarım görünümü, yalnızca kullanıcının seçtiği ve yeniden doğrulanan birim kimliği üzerinde CHKDSK /f ya da /r çalıştırır. /x ile zorla ayırma yapılmaz. Kullanıcıdan ayrı bir onay istenir. Komutun Windows konsolu etkileşimlidir. Fiziksel arıza bu yöntemle giderilemez.
- Aynı bölümün biçimlendirilmesi, bölümün dışında bırakılan mantıksal adresleri korur. Yeniden bölümleme ve ham imaj yazma bu sınırları değiştirebilir. USB’nin fiziksel hücre eşlemesini aygıt yönetir.
- Fiziksel USB’de onarım, şifreleme, silme, biçimlendirme, Windows kurulumu başlatma ve gerçek arızalı medyada kurtarma test edilmedi. Dağıtımdan önce yalnızca bu amaç için ayrılmış, verisi yedekli cihazlarla doğrulayın.
