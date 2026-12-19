<p align="center">
  <img src="docs/assets/cover-en.png" width="100%" alt="Luma USB 3.0 • Windows 10 / 11 x64 • Boot media, diagnostics and recovery">
</p>

<p align="center">
  <a href="README.md">Türkçe</a> &nbsp; / &nbsp; <strong>English</strong>
</p>

<p align="center">
  <a href="https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Kurulum.exe"><img src="docs/assets/download-en.png" width="30%" alt="Download setup"></a>&nbsp;
  <a href="https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB.exe"><img src="docs/assets/portable-en.png" width="30%" alt="Portable version"></a>&nbsp;
  <a href="https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Kilavuz.zip"><img src="docs/assets/guide-en.png" width="30%" alt="Offline guide"></a>
</p>

<p align="center">
  <a href="https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Tanitim.zip"><strong>Download interactive tour</strong></a> &nbsp; · &nbsp;
  <a href="#downloads">Downloads</a> &nbsp; · &nbsp;
  <a href="#tour">Feature tour</a> &nbsp; · &nbsp;
  <a href="#safety">Safety</a> &nbsp; · &nbsp;
  <a href="#build">Build</a> &nbsp; · &nbsp;
  <a href="https://github.com/Yusufozkal/LumaUSB/tree/main/downloads/v3.0.0">Release notes</a>
</p>

**Luma USB** is a Windows desktop utility for preparing boot media, inspecting USB drives and backing up files. The application, installer and offline guide are in **Turkish**.

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/assets/auto-dark.png">
    <img src="src/docs/auto-devices.png" width="96%" alt="Guided selection of a USB device, external SSD or hard drive">
  </picture>
</p>

> [!IMPORTANT]
> If a drive contains lost files, avoid formatting, repair and write speed tests. First create a recovery image on a different physical drive under **Kurtarma → Kurtarma imajı al**. Scan that copy for files.

| Guided mode | Detailed mode |
| --- | --- |
| [<img src="src/docs/actions.png" alt="Guided actions" width="460">](src/docs/actions.png) | [<img src="src/docs/all-devices.png" alt="USB and internal drives" width="460">](src/docs/all-devices.png) |
| Choose a device, an action and review the proposed settings. Available actions depend on media type and reported health. | Prepare a USB drive, customize a Windows ISO or view internal drives in read-only mode. System disks have no raw scan or write actions. |

<details>
<summary><strong>Which allocation unit size should I choose?</strong></summary>

Leave the default if unsure. Select **?** or press **F1** to compare the space used by a 5 KiB file. The assistant recommends sizes for your data. Applying a suggestion only changes the selection.

<img src="src/docs/units-help.png" width="790" alt="Allocation unit comparison for a 5 KiB file">
</details>

## Downloads

Windows 10 or 11 x64 with .NET Framework 4.8 is required. Both executables are unsigned.

| Package | What to expect |
| --- | --- |
| [Setup](https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Kurulum.exe) | Per-user installation with palette, motion and shortcut choices. |
| [Portable app](https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB.exe) | Start directly from a drive other than the target USB. Appearance and badge preferences are stored in the Windows user profile. |
| [Offline guide](https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Kilavuz.zip) | Illustrated instructions in Turkish. Extract the ZIP and open the HTML file locally. |
| [SHA-256 checksums](https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/SHA256SUMS.txt) | Compare the downloaded file with the corresponding release hash using `Get-FileHash`. |

## Tour

[Download the interactive tour in Turkish](https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Tanitim.zip) and extract the ZIP. Open its HTML file in your browser to explore eight tool categories and three installer themes. No installation is required.

<details open>
<summary><strong>Disk health and read-only scans</strong></summary>

Run a quick sample or a full pass. The 256-region map separates slow reads, retries and unreadable sectors. Export the report to another drive. SMART, temperature and wear data depend on hardware, USB bridge support and permissions.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/surface-night.png">
  <img src="src/docs/surface-result.png" width="100%" alt="Simulated surface scan with a retry and an unreadable sector">
</picture>
</details>

<details>
<summary><strong>Windows installation media</strong></summary>

Choose an edition, a computer name, Turkish regional settings and setup preferences. Include a folder of additional files. Save a separate ISO or write a FAT32 UEFI installer. Windows setup policies may override account preferences.

<img src="src/docs/studio.png" width="100%" alt="Windows ISO customisation screen">
</details>

<details>
<summary><strong>Formatting, partitioning and recovery</strong></summary>

Quick and full formats support exFAT, NTFS and FAT32. Luma USB limits FAT32 to 32 GiB and allocates 31 GiB when preparing larger drives. Use verified backup or image recovery to save data elsewhere before making changes. Scan a copy for contiguous JPEG, PNG, PDF and ZIP files.

<img src="docs/assets/recovery.png" width="100%" alt="Recovery from a disk image">
</details>

<details>
<summary><strong>Encryption and backups</strong></summary>

On supported Windows editions, use BitLocker with a recovery key saved to another physical drive. VeraCrypt requires a separate installation and device selection in its own wizard. An encrypted `.luma` backup leaves the original files readable. This archive format has not been independently audited.

<img src="docs/assets/lock2.png" width="100%" alt="Three options for protecting USB data">
</details>

<details>
<summary><strong>Custom setup</strong></summary>

Choose from three palettes, light or dark appearance and reduced motion. Eight optional badges reward activities such as verified backups. Formatting and repair grant no points.

<img src="src/docs/setup-dark.png" width="100%" alt="Dark Orchid installer theme">
</details>

## Safety

- Formatting erases the selected volume. Repartitioning and writing boot media erase the entire target. Check the disk number, capacity and drive letter before confirming.
- Fault isolation can place a new partition outside failed logical addresses after a completed full scan. This erases the device. Formatting that partition preserves its bounds. Repartitioning and raw image writing may remove them. Software cannot guarantee permanent physical flash repair.
- The screenshots use simulated data. The local suite passed 367 checks. Separate tests verified generated ISOs through Windows virtual DVD drives. Physical USB formatting, repair, encryption and image writing, and booting a real Windows installer remain untested.

## Build

From the repository root in PowerShell on Windows x64, run

```powershell
.\src\BuildSetup.ps1
.\src\Test.ps1
```

[Build and test details in Turkish](src/README.md) · [Source package](https://github.com/Yusufozkal/LumaUSB/raw/refs/heads/main/downloads/v3.0.0/LumaUSB-Kaynak.zip) · [Report an issue](https://github.com/Yusufozkal/LumaUSB/issues/new)
