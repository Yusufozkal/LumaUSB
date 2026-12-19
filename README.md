<p align="center">
  <img src="docs/assets/cover.png" width="100%" alt="Luma USB 3.0 • Windows 10 / 11 x64 • Kurulum medyası, disk sağlığı ve kurtarma">
</p>

<p align="center">
  <strong>Türkçe</strong> &nbsp; / &nbsp; <a href="README.en.md">English</a>
</p>

<p align="center">
  <a href="https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Kurulum.exe"><img src="docs/assets/download.png" width="30%" alt="Kurulumu indir"></a>&nbsp;
  <a href="https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB.exe"><img src="docs/assets/portable.png" width="30%" alt="Taşınabilir sürüm"></a>&nbsp;
  <a href="https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Kilavuz.zip"><img src="docs/assets/guide.png" width="30%" alt="Kılavuzu indir"></a>
</p>

<p align="center">
  <a href="https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Tanitim.zip"><strong>Etkileşimli turu indir</strong></a> &nbsp; · &nbsp;
  <a href="#kurulum">Kurulum</a> &nbsp; · &nbsp;
  <a href="#ekranlar">Ekranlar</a> &nbsp; · &nbsp;
  <a href="#sss">Sık sorulanlar</a> &nbsp; · &nbsp;
  <a href="#derleme">Derleme</a> &nbsp; · &nbsp;
  <a href="https://github.com/Yusufozkal/LumaUSB/tree/main/downloads/v3.0.0">Sürüm notları</a>
</p>

**Luma USB 3.0** ile USB belleğini, harici SSD’ni veya sabit diskini seç. **Tam otomatik** modda ne yapmak istediğini söyle, önerilen ayarları gözden geçir. **Detaylı** modda uzun biçimlendirme, Windows ISO atölyesi ve disk tanılama araçlarına ulaş.

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/assets/auto-dark.png">
    <img src="src/docs/auto-devices.png" width="96%" alt="Tam otomatik modda USB bellek, harici SSD ve HDD seçimi">
  </picture>
</p>

> [!IMPORTANT]
> **USB’de kayıp dosyaların mı var?** Biçimlendirme, onarım veya hız testi başlatma. Önce **Kurtarma → Kurtarma imajı al** ile farklı bir fiziksel diske kopya al. Kurtarmayı bu kopya üzerinde dene.

| Tam otomatik | Detaylı |
| --- | --- |
| [<img src="src/docs/actions.png" alt="Tam otomatik moddaki işlem kartları" width="460">](src/docs/actions.png) | [<img src="src/docs/all-devices.png" alt="USB ve dahili diskler" width="460">](src/docs/all-devices.png) |
| Aygıt → İşlem → Hazırlık. Disk türüne ve sağlık uyarılarına göre seçenekler değişir. | USB’ye özel yönetim araçları ve dahili diskler için salt okunur inceleme. |

<details>
<summary><strong>Ayırma biriminde hangisini seçmeliyim?</strong></summary>

Emin değilsen Varsayılan’ı koru. **?** düğmesi veya **F1** ile 5 KiB’lık örneği incele. Küçük belgeler, günlük kullanım ve büyük dosyalar için öneriler al. Öneriyi uyguladığında yalnızca ayar değişir.

<img src="src/docs/units-help.png" width="790" alt="5 KiB dosya örneği ve renkli boş alan karşılaştırması">
</details>

## Kurulum

| Kullanım | İndir | Nasıl başlarım? |
| --- | --- | --- |
| Bu bilgisayara kurmak istiyorum | [LumaUSB-Kurulum.exe](https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Kurulum.exe) | Rengi ve kısayolları seç, ardından **Luma USB’yi kur** düğmesine bas. |
| Kurmadan çalıştıracağım | [LumaUSB.exe](https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB.exe) | Uygulamayı işlem yapacağın USB’nin dışındaki bir sürücüden aç. |
| Adım adım anlatıma ihtiyacım var | [Resimli kılavuz](https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Kilavuz.zip) | ZIP’i çıkar ve içindeki HTML dosyasını tarayıcında aç. Kılavuzu çevrimdışı okuyabilirsin. |

Windows 10 veya 11 x64 ve .NET Framework 4.8 gerekir. Kurucu ve uygulama dijital imzasızdır. [SHA-256 değerlerini](https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/SHA256SUMS.txt) sürüm klasöründe görebilirsin.

<details>
<summary><strong>Dosya bütünlüğünü PowerShell ile kontrol et</strong></summary>

İndirdiğin klasörde PowerShell aç ve kullandığın dosyanın komutunu çalıştır.

```powershell
Get-FileHash .\LumaUSB-Kurulum.exe -Algorithm SHA256
Get-FileHash .\LumaUSB.exe -Algorithm SHA256
```

Sonucu aynı sürümün `SHA256SUMS.txt` dosyasındaki karşılığıyla karşılaştır. Özet eşleşmesi yayıncı kimliğini doğrulamaz.

</details>

## Ekranlar

İlgini çeken başlığa tıkla veya [etkileşimli turu indir](https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Tanitim.zip). ZIP’i çıkar ve içindeki HTML dosyasını aç. Sekiz araç grubunu ve üç kurulum temasını kurulum yapmadan inceleyebilirsin. Görseller örnek aygıtlarla hazırlandı.

<details open>
<summary><strong>01 &nbsp; Disk sağlığı ve bad sektör taraması</strong></summary>

Hızlı örnekleme veya tam yüzey taraması seç. 256 bölgeli haritada yavaş yanıtları, tekrar okunabilen blokları ve okunamayan sektörleri ayrı renklerle izle. Adresleri TXT raporuna aktar.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/surface-night.png">
  <img src="src/docs/surface-result.png" width="100%" alt="Tam yüzey taraması, 256 bölgeli okuma haritası ve renk açıklamaları">
</picture>

</details>

<details>
<summary><strong>02 &nbsp; Windows ISO atölyesi ve önyükleme</strong></summary>

ISO içinden Windows sürümünü seç, bilgisayar adını ve Türkçe Q klavyeyi ayarla. İstersen dosyalarını `LumaEkler` klasörüne ekle. Yeni ISO kaydederken kaynak kalıp korunur. USB’ye yazma seçeneği ise hedefteki tüm bölümleri siler.

<img src="src/docs/studio.png" width="100%" alt="Windows sürüm seçimi, Türkiye ayarları, yerel kurulum tercihi ve ek dosyalar">

Windows UEFI hazırlığında büyük `install.wim` dosyaları DISM ile bölünür. IMG, DD, RAW, BIN ve uyumlu hibrit ISO kalıplarında ham yazma ve SHA-256 ile geri okuma kontrolü bulunur.

</details>

<details>
<summary><strong>03 &nbsp; Hızlı ve uzun biçimlendirme</strong></summary>

exFAT, NTFS veya FAT32 ile bir bölümü biçimlendir. Tüm diski düzenlemek istersen GPT ya da MBR seçebilirsin. Silme için ekrandaki disk numarasını içeren onay metni gerekir.

<img src="docs/assets/full.png" width="100%" alt="Tam biçimlendirme ve bölüm düzeni seçenekleri">

Bu sürümde FAT32 sınırı 32 GiB. Daha büyük bir USB tek FAT32 bölümüne dönüştürülürse 31 GiB ayrılır.

</details>

<details>
<summary><strong>04 &nbsp; USB şifreleme ve dosya kasası</strong></summary>

Desteklenen Windows sürümlerinde BitLocker ile seçili veri bölümünü şifrele. Kurtarma anahtarını ayrı bir fiziksel diskte sakla. Windows Home’da bölüm şifreleme için ayrı kurulan VeraCrypt’in sihirbazını kullanabilirsin.

<img src="docs/assets/lock2.png" width="100%" alt="BitLocker, VeraCrypt ve şifreli USB içerik kasası seçenekleri">

İçerik kasası, erişilebilir dosyaları şifreli bir `.luma` yedeğine alır. Kaynak dosyalar şifresiz kalır. Bu kasa biçimi bağımsız güvenlik denetiminden geçmedi.

</details>

<details>
<summary><strong>05 &nbsp; Yedekleme ve kurtarma</strong></summary>

Dosya yedeği veya tam disk imajı oluştur. Kurtarma imajı, okunamayan aralıkları raporlar. Kopyanın içinde JPEG, PNG, PDF ve ZIP imzalarını arayabilirsin. Bulunan dosyaların eksiksiz olması garanti edilmez.

<img src="docs/assets/recovery.png" width="100%" alt="İmaj dosyası üzerinden JPEG, PNG, PDF ve ZIP kurtarma">

</details>

<details>
<summary><strong>06 &nbsp; Onarım ve sorunlu alanları bölüm dışında bırakma</strong></summary>

CHKDSK ile dosya sistemi hatalarını onarmayı dene. Tam tarama doğrulanmış okuma hataları bulursa program, bu adresleri dışarıda tutacak kesintisiz alanı önizler.

<img src="src/docs/exclude.png" width="100%" alt="Yeni bölüm önizlemesi ve kullanım dışında kalacak kapasite">

**Yeni bölüm oluşturmak USB’nin tamamını siler.** Aynı bölümü biçimlendirmek sınırlarını korur. Yeniden bölümleme veya ham imaj yazma bu ayrımı kaldırabilir. Fiziksel hasar giderilmez.

</details>

<details>
<summary><strong>07 &nbsp; Kişiselleştirme, seviyeler ve rozetler</strong></summary>

Başlangıç modunu ve Buz, Orkide veya Nane paletini seç. Hareketleri azaltabilir, sekiz görev ve beş seviyeden oluşan rozet sistemini kapatabilirsin. Onarım ve biçimlendirme puan kazandırmaz.

<img src="src/docs/setup-dark.png" width="100%" alt="Orkide temalı Luma USB kurucusu">
<img src="docs/assets/missions.png" width="100%" alt="Görevler ve rozetler ekranı">

</details>

## SSS

**USB neden listede görünmüyor?**<br>
F5 ile yenile. Windows’un USB olarak bildirdiği, çevrimiçi ve kimliği doğrulanabilen aygıtlar desteklenir. Dahili diskleri Detaylı modda inceleyebilirsin. Sistem diski yazma ve ham tarama işlemlerine kapalıdır.

**Sıcaklık ve SMART görünmüyor. Ne yapabilirim?**<br>
Yönetici modunda aygıtı yeniden seç ve ölç. İstersen Ayarlar’dan smartmontools desteğini ekle. Bazı USB bellekler ve adaptörler bu değerleri iletmez. Tarama kapsamı bir sağlık puanı değildir.

**Bozuk sektörleri kalıcı olarak kapatabilir miyim?**<br>
Fiziksel hücreleri USB denetleyicisi yönetir. Bölüm dışında bırakma yalnızca mantıksal adreslere uygulanır. Arızası tekrarlayan bir bellekte önemli verilerin tek kopyasını tutma.

**Windows kurulumu çevrimiçi hesap isteyecek mi?**<br>
Yerel kurulum tercihi ilgili ekranları gizlemeyi talep eder. Windows sürümü ve kurulum ilkeleri sonucu değiştirebilir.

## Derleme

Windows x64 üzerinde depoyu indirip kök klasörde PowerShell aç.

```powershell
.\src\BuildSetup.ps1
.\src\Test.ps1
```

[Derleme ve test ayrıntıları](src/README.md) · [Kaynak paketi](https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Kaynak.zip) · [Sorun bildir](https://github.com/Yusufozkal/LumaUSB/issues/new)

**367 yerel kontrol geçti.** Örnek ISO’lar Windows’ta sanal DVD olarak ayrıca doğrulandı. Gerçek USB’ye biçimlendirme, onarım, şifreleme ve imaj yazımı ile gerçek Windows önyüklemesi denenmedi. İlk denemeler için yedeği alınmış bir test belleği kullan.

<p align="center"><a href="#kurulum">İndirmelere dön ↑</a></p>
