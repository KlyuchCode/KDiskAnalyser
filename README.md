<div align="center">
  <img src="docs/screenshots/logo.png" alt="KDiskAnalyser Logo" width="84" height="84" />
  <h1>KDiskAnalyser</h1>
  <p><strong>Real-Time Disk Telemetry, SMART Diagnostics, Live Process I/O & Space Analyser for Windows</strong></p>

  <p>
    <a href="https://github.com/KlyuchCode/KDiskAnalyser/releases/latest">
      <img src="https://img.shields.io/badge/version-v1.5.1-2F81F7?style=flat-square" alt="Version" />
    </a>
    <img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20x64-0078D6?style=flat-square" alt="Platform" />
    <img src="https://img.shields.io/badge/runtime-.NET%20Framework%204.x%20WPF-512BD4?style=flat-square" alt="Runtime" />
    <img src="https://img.shields.io/badge/languages-English%20%7C%20%E4%B8%AD%E6%96%87%20%7C%20%D0%A0%D1%83%D1%81%D1%81%D0%BA%D0%B8%D0%B9-2EA043?style=flat-square" alt="Languages" />
    <a href="LICENSE">
      <img src="https://img.shields.io/badge/license-MIT-8B949E?style=flat-square" alt="License" />
    </a>
  </p>

  <p>
    <a href="https://github.com/KlyuchCode/KDiskAnalyser/releases/latest/download/KDiskAnalyser_Setup.exe"><strong>Download Installer (KDiskAnalyser_Setup.exe)</strong></a>
    &nbsp;•&nbsp;
    <a href="https://github.com/KlyuchCode/KDiskAnalyser/releases/latest/download/KDiskAnalyser.exe">Download Portable (.exe)</a>
    &nbsp;•&nbsp;
    <a href="CHANGELOG.md">Changelog</a>
  </p>
</div>

---

## Screenshots

### 1. Disk Monitor & Live I/O
Real-time speedometer, SMART health ring with explicit telemetry source, 60-second Read/Write graph, active disk I/O processes, and live file write stream.

![KDiskAnalyser Disk Monitor](docs/screenshots/screen_disks.png)

### 2. Memory (RAM) Monitor
Live RAM usage ring and Top-15 memory-consuming processes with proportional load bars.

![KDiskAnalyser Memory Monitor](docs/screenshots/screen_ram.png)

### 3. Settings (Language & Theme)
Instant switching between **English**, **中文**, and **Русский**, plus **Dark** and **Light** themes.

![KDiskAnalyser Settings](docs/screenshots/screen_settings.png)

### 4. Installer (`KDiskAnalyser_Setup.exe`)
Standalone dark-mode installer with embedded executable, custom path selection, Start Menu / Desktop shortcuts, and Windows Apps registration.

<div align="center">
  <img src="docs/screenshots/screen_setup.png" alt="KDiskAnalyser Setup" width="520" />
</div>

---

## Installation & Usage

### Option 1: Installer (Recommended)
1. Download [**KDiskAnalyser_Setup.exe**](https://github.com/KlyuchCode/KDiskAnalyser/releases/latest/download/KDiskAnalyser_Setup.exe).
2. Run it and confirm the UAC prompt (Administrator rights are required for full SMART attributes and system process I/O).
3. Choose the installation folder, select shortcuts, and click **Install**.

### Option 2: Portable
1. Download [**KDiskAnalyser.exe**](https://github.com/KlyuchCode/KDiskAnalyser/releases/latest/download/KDiskAnalyser.exe) (~140 KB, zero external dependencies).
2. Run it anywhere on Windows 10 or Windows 11 (x64).

---

## Key Features

| Module | What it does |
| :--- | :--- |
| **Disk Monitor** | Live Read/Write speedometers, 60s dual-channel chart, Disk Active %, I/O Queue, and total combined storage across all PC drives. |
| **SMART Diagnostics** | Parses raw SMART attributes (`MSStorageDriver_FailurePredictData`) and `MSFT_StorageReliabilityCounter`. Clearly displays telemetry source, Temperature (°C), Power-On Hours, SSD Wear %, and Reallocated Sectors. |
| **Live Process I/O** | Shows which processes are actively reading/writing to disks right now (`GetProcessIoCounters`) with proportional load bars. |
| **Live File Writes** | Streams files currently being created, modified, or written on the selected drive (`FileSystemWatcher`). |
| **Memory (RAM)** | Live RAM usage ring and Top-15 memory-consuming processes. |
| **Space Analyser** | Scans installed applications/games (Registry + `Program Files` + `AppData`) and largest folders on any drive with quick Explorer access. |
| **Themes & Languages** | Strict **Dark** and **Light** themes + instant switching between **English**, **中文**, and **Русский** (persisted in `%AppData%\KDiskAnalyser\settings.ini`). |
| **Auto-Updater** | Automatically checks `KlyuchCode/KDiskAnalyser` on startup and every 24 hours, showing an update banner when a new release is available. Also supports 1-click update from a local `.exe` file. |

---

## Building from Source

No Visual Studio or external SDKs required — compiles using the built-in Windows `.NET Framework 4.x` C# compiler (`csc.exe`):

```bat
git clone https://github.com/KlyuchCode/KDiskAnalyser.git
cd KDiskAnalyser
build.bat
```

### Project Structure

```text
KDiskAnalyser/
├── src/
│   ├── App.cs               # Entry point & global exception handling
│   ├── MainWindow.cs        # Main WPF UI, tabs, animations, auto-updater
│   ├── Controls.cs          # Custom 60fps SpeedGauge, HealthRing, LiveSpeedChart
│   ├── TelemetryService.cs  # WMI/SMART parser, PerformanceCounters, Process I/O, FileSystemWatcher
│   ├── DiskAnalyzer.cs      # Registry & directory space analyser
│   ├── Localization.cs      # English / 中文 / Русский translations & settings.ini
│   ├── Theme.cs             # Dark & Light strict palettes
│   ├── Models.cs            # Data models, version history & formatting
│   ├── Installer.cs         # KDiskAnalyser_Setup.exe wizard
│   ├── app.manifest         # UAC requireAdministrator manifest
│   └── app.ico              # Application icon
├── docs/screenshots/        # README screenshots & logo
├── build.bat                # 1-click build script
├── CHANGELOG.md
├── LICENSE
└── VERSION
```

---

## License

Released under the [MIT License](LICENSE) © 2026 **KlyuchCode**.
