using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;

namespace KDiskAnalyser
{
    public class TelemetryService : IDisposable
    {
        private class DiskCounters
        {
            public PerformanceCounter ReadBytes;
            public PerformanceCounter WriteBytes;
            public PerformanceCounter ActiveTime;
            public PerformanceCounter QueueLength;
        }

        private class PhysicalDriveMeta
        {
            public int DeviceIndex;
            public string Model;
            public string PnpDeviceId;
            public string MediaType;
            public string BusType;
            public int HealthStatus; // 0=Healthy, 1=Warning, 2=Unhealthy, -1=Unknown
            public bool HasStorageWmi;
            public bool HasSmartRaw;
            public int? TemperatureC;
            public int? WearPercent;
            public ulong? PowerOnHours;
            public ulong? ReallocatedSectors;
            public ulong? ReadErrors;
            public ulong? WriteErrors;
            public bool PredictFailure;
        }

        private class IoSample
        {
            public ulong ReadBytes;
            public ulong WriteBytes;
            public DateTime TimeUtc;
        }

        private readonly Dictionary<string, DiskCounters> _counters = new Dictionary<string, DiskCounters>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, IoSample> _prevProcIo = new Dictionary<int, IoSample>();

        private FileSystemWatcher _fileWatcher;
        private readonly object _fileLock = new object();
        private readonly LinkedList<FileActivityItem> _recentFiles = new LinkedList<FileActivityItem>();
        private string _watchedDrive = "";

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;

            public MEMORYSTATUSEX()
            {
                dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetProcessIoCounters(IntPtr ProcessHandle, out IO_COUNTERS IoCounters);

        public void StartWatchingDrive(string driveLetter)
        {
            if (string.IsNullOrEmpty(driveLetter)) return;
            string root = driveLetter.EndsWith("\\") ? driveLetter : driveLetter + "\\";
            if (string.Equals(_watchedDrive, root, StringComparison.OrdinalIgnoreCase)) return;

            StopWatchingDrive();
            _watchedDrive = root;
            lock (_fileLock) { _recentFiles.Clear(); }

            try
            {
                if (!Directory.Exists(root)) return;
                _fileWatcher = new FileSystemWatcher(root)
                {
                    IncludeSubdirectories = true,
                    InternalBufferSize = 65536,
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size
                };
                _fileWatcher.Changed += delegate(object s, FileSystemEventArgs e) { RecordFileEvent("Запись", e.FullPath); };
                _fileWatcher.Created += delegate(object s, FileSystemEventArgs e) { RecordFileEvent("Создан", e.FullPath); };
                _fileWatcher.Deleted += delegate(object s, FileSystemEventArgs e) { RecordFileEvent("Удалён", e.FullPath); };
                _fileWatcher.Renamed += delegate(object s, RenamedEventArgs e) { RecordFileEvent("Переим.", e.FullPath); };
                _fileWatcher.EnableRaisingEvents = true;
            }
            catch
            {
                // Ignore if drive doesn't support watching
            }
        }

        private void StopWatchingDrive()
        {
            if (_fileWatcher != null)
            {
                try
                {
                    _fileWatcher.EnableRaisingEvents = false;
                    _fileWatcher.Dispose();
                }
                catch { }
                _fileWatcher = null;
            }
        }

        private void RecordFileEvent(string action, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (path.IndexOf("$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase) >= 0) return;

            lock (_fileLock)
            {
                var first = _recentFiles.First;
                if (first != null && first.Value.FilePath == path && first.Value.Action == action)
                    return; // Deduplicate burst writes to same file

                _recentFiles.AddFirst(new FileActivityItem
                {
                    TimeStr = DateTime.Now.ToString("HH:mm:ss"),
                    Action = action,
                    FilePath = path
                });
                while (_recentFiles.Count > 35)
                    _recentFiles.RemoveLast();
            }
        }

        public List<FileActivityItem> GetRecentFileActivity()
        {
            lock (_fileLock)
            {
                return _recentFiles.ToList();
            }
        }

        public List<ProcessDiskIoInfo> GetActiveDiskProcesses()
        {
            var now = DateTime.UtcNow;
            var active = new List<ProcessDiskIoInfo>();
            var seenPids = new HashSet<int>();

            try
            {
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        int pid = p.Id;
                        if (pid == 0 || pid == 4) continue;
                        seenPids.Add(pid);

                        IO_COUNTERS io;
                        if (!GetProcessIoCounters(p.Handle, out io)) continue;

                        IoSample prev;
                        if (_prevProcIo.TryGetValue(pid, out prev))
                        {
                            double dt = (now - prev.TimeUtc).TotalSeconds;
                            if (dt > 0.1)
                            {
                                double rRate = io.ReadTransferCount >= prev.ReadBytes
                                    ? (io.ReadTransferCount - prev.ReadBytes) / dt : 0;
                                double wRate = io.WriteTransferCount >= prev.WriteBytes
                                    ? (io.WriteTransferCount - prev.WriteBytes) / dt : 0;

                                if (rRate + wRate >= 512.0) // >= 0.5 KB/s
                                {
                                    active.Add(new ProcessDiskIoInfo
                                    {
                                        Pid = pid,
                                        Name = p.ProcessName,
                                        ReadBytesPerSec = rRate,
                                        WriteBytesPerSec = wRate
                                    });
                                }
                            }
                        }

                        _prevProcIo[pid] = new IoSample
                        {
                            ReadBytes = io.ReadTransferCount,
                            WriteBytes = io.WriteTransferCount,
                            TimeUtc = now
                        };
                    }
                    catch { }
                    finally
                    {
                        try { p.Dispose(); } catch { }
                    }
                }

                // Cleanup exited PIDs
                var toRemove = _prevProcIo.Keys.Where(k => !seenPids.Contains(k)).ToList();
                foreach (var k in toRemove) _prevProcIo.Remove(k);
            }
            catch { }

            return active.OrderByDescending(x => x.TotalBytesPerSec).Take(12).ToList();
        }

        public List<DiskInfo> DiscoverDisks()
        {
            var result = new List<DiskInfo>();
            var physByIndex = QueryPhysicalDrives();
            var driveToPhysIndex = MapDriveLettersToPhysicalIndex();

            foreach (var d in DriveInfo.GetDrives())
            {
                if (!d.IsReady) continue;
                if (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable) continue;

                string letter = d.Name.TrimEnd('\\');
                var info = new DiskInfo
                {
                    DriveLetter = letter,
                    VolumeLabel = string.IsNullOrEmpty(d.VolumeLabel) ? "Локальный диск" : d.VolumeLabel,
                    FileSystem = d.DriveFormat,
                    TotalBytes = d.TotalSize,
                    FreeBytes = d.AvailableFreeSpace
                };

                int physIdx;
                if (driveToPhysIndex.TryGetValue(letter, out physIdx) && physByIndex.ContainsKey(physIdx))
                {
                    var pm = physByIndex[physIdx];
                    info.PhysicalIndex = physIdx;
                    info.PhysicalModel = string.IsNullOrEmpty(pm.Model) ? info.VolumeLabel : pm.Model.Trim();
                    info.MediaType = pm.MediaType;
                    info.BusType = pm.BusType;
                    info.TemperatureC = pm.TemperatureC;
                    info.WearPercent = pm.WearPercent;
                    info.PowerOnHours = pm.PowerOnHours;
                    info.ReallocatedSectors = pm.ReallocatedSectors;
                    info.ReadErrors = pm.ReadErrors;
                    info.WriteErrors = pm.WriteErrors;
                    info.IsSmartPredictFailure = pm.PredictFailure;

                    ApplyHealthCalculation(info, pm);
                }
                else
                {
                    info.MediaType = d.DriveType == DriveType.Removable ? "USB" : "Disk";
                    info.BusType = d.DriveType == DriveType.Removable ? "USB" : "Unknown";
                    info.HasSmartData = false;
                    info.HealthPercent = null;
                    info.HealthStatusText = "Нет SMART";
                    info.HealthSource = "Контроллер не отдаёт SMART";
                }

                EnsureCounters(letter);
                result.Add(info);
            }

            return result;
        }

        private static void ApplyHealthCalculation(DiskInfo info, PhysicalDriveMeta pm)
        {
            if (pm.HasSmartRaw && pm.HasStorageWmi)
                info.HealthSource = "SMART + Windows Storage WMI";
            else if (pm.HasSmartRaw)
                info.HealthSource = "SMART (MSStorageDriver)";
            else if (pm.HasStorageWmi)
                info.HealthSource = "Windows Storage WMI";
            else
            {
                info.HealthSource = "Нет телеметрии SMART";
                info.HasSmartData = false;
                info.HealthPercent = null;
                info.HealthStatusText = "Нет данных";
                return;
            }

            info.HasSmartData = true;
            if (pm.PredictFailure || pm.HealthStatus == 2)
            {
                info.HealthPercent = 15;
                info.HealthStatusText = "Критическое";
                return;
            }

            int score = 100;
            if (pm.WearPercent.HasValue)
                score = Math.Max(0, Math.Min(100, 100 - pm.WearPercent.Value));

            if (pm.HealthStatus == 1)
                score = Math.Min(score, 70);

            if (pm.ReallocatedSectors.HasValue && pm.ReallocatedSectors.Value > 0)
                score = Math.Max(10, score - (int)Math.Min(40, pm.ReallocatedSectors.Value * 2));

            if (pm.ReadErrors.HasValue && pm.ReadErrors.Value > 0)
                score = Math.Max(15, score - (int)Math.Min(30, pm.ReadErrors.Value));

            if (pm.WriteErrors.HasValue && pm.WriteErrors.Value > 0)
                score = Math.Max(15, score - (int)Math.Min(30, pm.WriteErrors.Value));

            if (pm.TemperatureC.HasValue && pm.TemperatureC.Value >= 70)
                score = Math.Max(10, score - (pm.TemperatureC.Value - 65));

            info.HealthPercent = score;
            if (score >= 90) info.HealthStatusText = "Отличное";
            else if (score >= 70) info.HealthStatusText = "Хорошее";
            else if (score >= 45) info.HealthStatusText = "Внимание";
            else info.HealthStatusText = "Критическое";
        }

        public void UpdateLiveDiskTelemetry(List<DiskInfo> disks)
        {
            var driveMap = new Dictionary<string, DriveInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.IsReady)
                    driveMap[d.Name.TrimEnd('\\')] = d;
            }

            foreach (var disk in disks)
            {
                DriveInfo di;
                if (driveMap.TryGetValue(disk.DriveLetter, out di))
                {
                    disk.FreeBytes = di.AvailableFreeSpace;
                    disk.TotalBytes = di.TotalSize;
                }

                DiskCounters dc;
                if (_counters.TryGetValue(disk.DriveLetter, out dc))
                {
                    try
                    {
                        double read = dc.ReadBytes != null ? dc.ReadBytes.NextValue() : 0;
                        double write = dc.WriteBytes != null ? dc.WriteBytes.NextValue() : 0;
                        double active = dc.ActiveTime != null ? dc.ActiveTime.NextValue() : 0;
                        double queue = dc.QueueLength != null ? dc.QueueLength.NextValue() : 0;

                        if (active > 100.0) active = 100.0;
                        if (active < 0.0) active = 0.0;

                        disk.PushSpeedSample(read, write);
                        disk.ActivePercent = active;
                        disk.QueueLength = queue;
                    }
                    catch
                    {
                        disk.PushSpeedSample(0, 0);
                    }
                }
            }
        }

        public RamInfo GetRamInfo(bool includeProcesses)
        {
            var ram = new RamInfo();
            var mem = new MEMORYSTATUSEX();
            if (GlobalMemoryStatusEx(mem))
            {
                ram.TotalBytes = (long)mem.ullTotalPhys;
                ram.AvailableBytes = (long)mem.ullAvailPhys;
            }

            if (includeProcesses)
            {
                try
                {
                    var grouped = new Dictionary<string, ProcessRamInfo>(StringComparer.OrdinalIgnoreCase);
                    foreach (var p in Process.GetProcesses())
                    {
                        try
                        {
                            long ws = p.WorkingSet64;
                            string name = p.ProcessName;
                            ProcessRamInfo existing;
                            if (grouped.TryGetValue(name, out existing))
                            {
                                existing.WorkingSetBytes += ws;
                            }
                            else
                            {
                                grouped[name] = new ProcessRamInfo
                                {
                                    Pid = p.Id,
                                    Name = name,
                                    WorkingSetBytes = ws
                                };
                            }
                        }
                        catch { }
                        finally
                        {
                            try { p.Dispose(); } catch { }
                        }
                    }

                    ram.TopProcesses = grouped.Values
                        .OrderByDescending(x => x.WorkingSetBytes)
                        .Take(15)
                        .ToList();
                }
                catch { }
            }

            return ram;
        }

        private void EnsureCounters(string driveLetter)
        {
            if (_counters.ContainsKey(driveLetter)) return;
            try
            {
                var dc = new DiskCounters
                {
                    ReadBytes = new PerformanceCounter("LogicalDisk", "Disk Read Bytes/sec", driveLetter, true),
                    WriteBytes = new PerformanceCounter("LogicalDisk", "Disk Write Bytes/sec", driveLetter, true),
                    ActiveTime = new PerformanceCounter("LogicalDisk", "% Disk Time", driveLetter, true),
                    QueueLength = new PerformanceCounter("LogicalDisk", "Current Disk Queue Length", driveLetter, true)
                };
                dc.ReadBytes.NextValue();
                dc.WriteBytes.NextValue();
                dc.ActiveTime.NextValue();
                dc.QueueLength.NextValue();
                _counters[driveLetter] = dc;
            }
            catch { }
        }

        private Dictionary<string, int> MapDriveLettersToPhysicalIndex()
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\CIMV2", "SELECT * FROM Win32_DiskDrive"))
                {
                    foreach (ManagementObject drive in searcher.Get())
                    {
                        int idx = Convert.ToInt32(drive["Index"]);
                        foreach (ManagementObject part in drive.GetRelated("Win32_DiskPartition"))
                        {
                            foreach (ManagementObject logical in part.GetRelated("Win32_LogicalDisk"))
                            {
                                string devId = logical["DeviceID"] != null ? logical["DeviceID"].ToString() : "";
                                if (!string.IsNullOrEmpty(devId))
                                    map[devId] = idx;
                            }
                        }
                    }
                }
            }
            catch { }
            return map;
        }

        private Dictionary<int, PhysicalDriveMeta> QueryPhysicalDrives()
        {
            var dict = new Dictionary<int, PhysicalDriveMeta>();

            // 1. Win32_DiskDrive for PNPDeviceID and Index
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\CIMV2", "SELECT Index, Model, PNPDeviceID, InterfaceType FROM Win32_DiskDrive"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        int id = Convert.ToInt32(obj["Index"]);
                        dict[id] = new PhysicalDriveMeta
                        {
                            DeviceIndex = id,
                            Model = Convert.ToString(obj["Model"]),
                            PnpDeviceId = Convert.ToString(obj["PNPDeviceID"]),
                            MediaType = "Disk",
                            BusType = Convert.ToString(obj["InterfaceType"]),
                            HealthStatus = -1
                        };
                    }
                }
            }
            catch { }

            // 2. Windows Storage WMI (MSFT_PhysicalDisk)
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\Microsoft\\Windows\\Storage", "SELECT DeviceId, FriendlyName, MediaType, BusType, HealthStatus FROM MSFT_PhysicalDisk"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        int id;
                        if (!int.TryParse(Convert.ToString(obj["DeviceId"]), out id)) continue;

                        int mediaCode = obj["MediaType"] != null ? Convert.ToInt32(obj["MediaType"]) : 0;
                        int busCode = obj["BusType"] != null ? Convert.ToInt32(obj["BusType"]) : 0;
                        int healthCode = obj["HealthStatus"] != null ? Convert.ToInt32(obj["HealthStatus"]) : -1;

                        PhysicalDriveMeta meta;
                        if (!dict.TryGetValue(id, out meta))
                        {
                            meta = new PhysicalDriveMeta { DeviceIndex = id };
                            dict[id] = meta;
                        }
                        string fn = Convert.ToString(obj["FriendlyName"]);
                        if (!string.IsNullOrEmpty(fn)) meta.Model = fn;
                        meta.BusType = DecodeBusType(busCode);
                        meta.MediaType = DecodeMediaType(mediaCode, busCode);
                        meta.HealthStatus = healthCode;
                        meta.HasStorageWmi = true;
                    }
                }
            }
            catch { }

            // 3. Storage Reliability Counter (Temperature, Wear, PowerOnHours, Errors)
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\Microsoft\\Windows\\Storage", "SELECT DeviceId, Temperature, Wear, ReadErrorsTotal, WriteErrorsTotal, PowerOnHours FROM MSFT_StorageReliabilityCounter"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        int id;
                        if (!int.TryParse(Convert.ToString(obj["DeviceId"]), out id)) continue;
                        PhysicalDriveMeta meta;
                        if (!dict.TryGetValue(id, out meta)) continue;

                        if (obj["Temperature"] != null)
                        {
                            int t = Convert.ToInt32(obj["Temperature"]);
                            if (t > 0 && t < 120) { meta.TemperatureC = t; meta.HasSmartRaw = true; }
                        }
                        if (obj["Wear"] != null)
                        {
                            int w = Convert.ToInt32(obj["Wear"]);
                            if (w >= 0 && w <= 100) { meta.WearPercent = w; meta.HasSmartRaw = true; }
                        }
                        if (obj["PowerOnHours"] != null)
                        {
                            ulong h = Convert.ToUInt64(obj["PowerOnHours"]);
                            if (h > 0) { meta.PowerOnHours = h; meta.HasSmartRaw = true; }
                        }
                        if (obj["ReadErrorsTotal"] != null)
                            meta.ReadErrors = Convert.ToUInt64(obj["ReadErrorsTotal"]);
                        if (obj["WriteErrorsTotal"] != null)
                            meta.WriteErrors = Convert.ToUInt64(obj["WriteErrorsTotal"]);
                    }
                }
            }
            catch { }

            // 4. Raw SMART via MSStorageDriver_FailurePredictData & FailurePredictStatus
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT InstanceName, PredictFailure FROM MSStorageDriver_FailurePredictStatus"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string inst = Convert.ToString(obj["InstanceName"]);
                        bool pred = obj["PredictFailure"] != null && Convert.ToBoolean(obj["PredictFailure"]);
                        var meta = MatchByInstanceName(dict, inst);
                        if (meta != null)
                        {
                            meta.HasSmartRaw = true;
                            if (pred) meta.PredictFailure = true;
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT InstanceName, VendorSpecific FROM MSStorageDriver_FailurePredictData"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string inst = Convert.ToString(obj["InstanceName"]);
                        byte[] raw = obj["VendorSpecific"] as byte[];
                        var meta = MatchByInstanceName(dict, inst);
                        if (meta != null && raw != null && raw.Length >= 362)
                        {
                            meta.HasSmartRaw = true;
                            ParseSmartAttributes(raw, meta);
                        }
                    }
                }
            }
            catch { }

            return dict;
        }

        private static PhysicalDriveMeta MatchByInstanceName(Dictionary<int, PhysicalDriveMeta> dict, string instanceName)
        {
            if (string.IsNullOrEmpty(instanceName)) return null;
            foreach (var pm in dict.Values)
            {
                if (!string.IsNullOrEmpty(pm.PnpDeviceId) &&
                    instanceName.IndexOf(pm.PnpDeviceId, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return pm;
                }
            }
            return null;
        }

        private static void ParseSmartAttributes(byte[] raw, PhysicalDriveMeta meta)
        {
            // Standard ATA SMART VendorSpecific: 2-byte header, then 30 entries of 12 bytes
            for (int offset = 2; offset + 12 <= raw.Length; offset += 12)
            {
                byte id = raw[offset];
                if (id == 0) continue;

                byte currentVal = raw[offset + 3];
                ulong rawVal = 0;
                for (int b = 0; b < 6; b++)
                    rawVal |= ((ulong)raw[offset + 5 + b]) << (8 * b);

                if (id == 0x05) // Reallocated Sectors Count
                {
                    meta.ReallocatedSectors = rawVal & 0xFFFF;
                }
                else if (id == 0x09 && !meta.PowerOnHours.HasValue) // Power-On Hours
                {
                    meta.PowerOnHours = rawVal & 0xFFFFFFFF;
                }
                else if ((id == 0xC2 || id == 0xBE) && !meta.TemperatureC.HasValue) // Temperature
                {
                    int t = (int)(rawVal & 0xFF);
                    if (t > 5 && t < 110) meta.TemperatureC = t;
                }
                else if ((id == 0xE7 || id == 0xAD || id == 0xB1) && !meta.WearPercent.HasValue) // SSD Life / Wear
                {
                    if (currentVal > 0 && currentVal <= 100)
                        meta.WearPercent = 100 - currentVal;
                }
            }
        }

        private static string DecodeBusType(int code)
        {
            switch (code)
            {
                case 17: return "NVMe";
                case 11: return "SATA";
                case 7: return "USB";
                case 8: return "RAID";
                case 10: return "SAS";
                case 3: return "ATA";
                default: return "PCIe/SATA";
            }
        }

        private static string DecodeMediaType(int mediaCode, int busCode)
        {
            if (mediaCode == 4) return busCode == 17 ? "NVMe SSD" : "SATA SSD";
            if (mediaCode == 3) return "HDD";
            if (mediaCode == 5) return "SCM";
            return busCode == 7 ? "USB" : "Disk";
        }

        public void Dispose()
        {
            StopWatchingDrive();
            foreach (var dc in _counters.Values)
            {
                try { if (dc.ReadBytes != null) dc.ReadBytes.Dispose(); } catch { }
                try { if (dc.WriteBytes != null) dc.WriteBytes.Dispose(); } catch { }
                try { if (dc.ActiveTime != null) dc.ActiveTime.Dispose(); } catch { }
                try { if (dc.QueueLength != null) dc.QueueLength.Dispose(); } catch { }
            }
            _counters.Clear();
        }
    }
}
