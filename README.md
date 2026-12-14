# KDiskAnalyser

**by KlyuchCode** • Open Source (MIT License) • **v1.5.0**

Lightweight, dependency-free Windows utility (`.exe`) for real-time disk telemetry, SMART diagnostics, live per-process disk I/O monitoring, real-time file write tracking, RAM monitoring, and space analysis.

---

## Download

Go to [**Releases → Latest**](https://github.com/KlyuchCode/KDiskAnalyser/releases/latest) and download:
- **`KDiskAnalyser_Setup.exe`** — Installer (recommended for new users; creates shortcuts & registers in Windows Apps)
- **`KDiskAnalyser.exe`** — Standalone portable executable

> Runs with Administrator privileges (`requireAdministrator`) to access full SMART attributes and system process I/O counters.

---

## Features

- **Real-Time Disk Monitor**:
  - Live Read / Write speedometers, 60-second dual-channel speed graph, Disk Active %, and I/O Queue length.
  - Total combined storage across all PC drives.
- **Transparent SMART Diagnostics**:
  - Parses raw SMART attributes (`MSStorageDriver_FailurePredictData`) and `MSFT_StorageReliabilityCounter`.
  - Clearly shows the telemetry source (`SMART + Windows Storage WMI` or `No SMART`), Temperature (°C), Power-On Hours, SSD Wear %, and Reallocated Sectors.
- **Live Process I/O & File Writes**:
  - Tracks which processes are reading/writing to disks right now (`GetProcessIoCounters`).
  - Displays a live stream of files being written/created/modified on the selected drive (`FileSystemWatcher`).
- **Memory (RAM) Monitor**:
  - Live RAM usage ring and Top-15 memory-consuming processes.
- **Space Analyser**:
  - Scans installed apps/games and largest folders on any drive with quick Explorer access.
- **Themes & Languages**:
  - Strict **Dark** and **Light** themes.
  - Full UI localization: **English**, **中文**, **Русский**.
- **Built-in Auto-Updater**:
  - Automatically checks GitHub Releases on startup and every 24 hours, plus 1-click update from a local `.exe` file.

---

## Build from Source

No Visual Studio required — uses the built-in .NET Framework 4.x compiler on Windows 10/11:

```bat
build.bat
```

## License

[MIT License](LICENSE) © 2026 KlyuchCode
