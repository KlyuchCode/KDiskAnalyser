using System;
using System.Collections.Generic;

namespace KDiskAnalyser
{
    public class VersionEntry
    {
        public string Version { get; set; }
        public string Date { get; set; }
        public string Notes { get; set; }
    }

    public static class AppVersion
    {
        public const string Current = "1.5.1";
        public const string BuildDate = "2026-12-22";
        public const string Author = "KlyuchCode";

        public static List<VersionEntry> GetHistory()
        {
            return new List<VersionEntry>
            {
                new VersionEntry
                {
                    Version = "1.5.1",
                    Date = "2026-12-22",
                    Notes = "Исправлен баг в разделе «Анализ пространства» (Space Analyser): теперь приложения и папки фильтруются строго по выбранному диску, программы с других дисков (например, D: при просмотре C:) больше не отображаются."
                },
                new VersionEntry
                {
                    Version = "1.5.0",
                    Date = "2026-12-14",
                    Notes = "Автоматическая проверка обновлений при запуске и раз в 24 часа с баннером уведомления; добавлен установщик KDiskAnalyser_Setup.exe в едином стиле."
                },
                new VersionEntry
                {
                    Version = "1.4.0",
                    Date = "2026-12-14",
                    Notes = "Логотип приложения в шапке вместо синего квадрата; вкладка «Версии» перенесена после «Настроек»; встроенное автообновление (проверка GitHub Releases и обновление из файла .exe в 1 клик)."
                },
                new VersionEntry
                {
                    Version = "1.3.0",
                    Date = "2026-12-13",
                    Notes = "Добавлена вкладка Настройки с полным переключением языка (English, 中文, Русский) и сохранением параметров; исправлен контраст неактивных кнопок и ComboBox."
                },
                new VersionEntry
                {
                    Version = "1.2.0",
                    Date = "2026-12-13",
                    Notes = "Добавлен суммарный объём всех дисков справа от «НАКОПИТЕЛИ»; добавлены индикаторы живой активности на карточках дисков, hover-эффекты, полоса заполнения в шапке диска и визуальные полосы нагрузки для процессов I/O."
                },
                new VersionEntry
                {
                    Version = "1.1.0",
                    Date = "2026-12-13",
                    Notes = "Ребрендинг в KDiskAnalyser; строгий инженерный дизайн (Тёмная/Светлая темы); автозапуск от имени Администратора; реальный парсинг SMART и источника данных; live-мониторинг процессов (I/O) и записываемых файлов на диске; встроенный контроль версий."
                },
                new VersionEntry
                {
                    Version = "1.0.1",
                    Date = "2026-12-13",
                    Notes = "Исправлен зависающий старт UI: опрос WMI и PerformanceCounter вынесен в фоновый поток (OnWindowLoaded), убрано AllowsTransparency."
                },
                new VersionEntry
                {
                    Version = "1.0.0",
                    Date = "2026-12-13",
                    Notes = "Первый релиз: мониторинг дисков, график скорости, RAM и анализатор тяжёлых приложений/папок."
                }
            };
        }
    }

    public class DiskInfo
    {
        public string DriveLetter { get; set; }
        public string VolumeLabel { get; set; }
        public string FileSystem { get; set; }
        public long TotalBytes { get; set; }
        public long FreeBytes { get; set; }
        public long UsedBytes { get { return TotalBytes - FreeBytes; } }
        public double UsedPercent
        {
            get { return TotalBytes > 0 ? (double)UsedBytes / TotalBytes * 100.0 : 0; }
        }

        // Physical & SMART
        public int PhysicalIndex { get; set; }
        public string PhysicalModel { get; set; }
        public string MediaType { get; set; }
        public string BusType { get; set; }
        public string HealthSource { get; set; }
        public bool HasSmartData { get; set; }
        public int? HealthPercent { get; set; }
        public string HealthStatusText { get; set; }
        public int? TemperatureC { get; set; }
        public int? WearPercent { get; set; }
        public ulong? PowerOnHours { get; set; }
        public ulong? ReallocatedSectors { get; set; }
        public ulong? ReadErrors { get; set; }
        public ulong? WriteErrors { get; set; }
        public bool IsSmartPredictFailure { get; set; }

        // Live telemetry
        public double ReadBytesPerSec { get; set; }
        public double WriteBytesPerSec { get; set; }
        public double ActivePercent { get; set; }
        public double QueueLength { get; set; }

        public Queue<double> ReadHistory { get; private set; }
        public Queue<double> WriteHistory { get; private set; }

        public DiskInfo()
        {
            PhysicalIndex = -1;
            PhysicalModel = "Локальный диск";
            MediaType = "Disk";
            BusType = "SATA";
            HealthSource = "Ожидание данных...";
            HealthStatusText = "Нет данных";
            ReadHistory = new Queue<double>();
            WriteHistory = new Queue<double>();
            for (int i = 0; i < 60; i++)
            {
                ReadHistory.Enqueue(0);
                WriteHistory.Enqueue(0);
            }
        }

        public void PushSpeedSample(double readBytes, double writeBytes)
        {
            ReadBytesPerSec = readBytes;
            WriteBytesPerSec = writeBytes;
            ReadHistory.Enqueue(readBytes);
            WriteHistory.Enqueue(writeBytes);
            while (ReadHistory.Count > 60) ReadHistory.Dequeue();
            while (WriteHistory.Count > 60) WriteHistory.Dequeue();
        }
    }

    public class ProcessDiskIoInfo
    {
        public int Pid { get; set; }
        public string Name { get; set; }
        public double ReadBytesPerSec { get; set; }
        public double WriteBytesPerSec { get; set; }
        public double TotalBytesPerSec { get { return ReadBytesPerSec + WriteBytesPerSec; } }
    }

    public class FileActivityItem
    {
        public string TimeStr { get; set; }
        public string Action { get; set; }
        public string FilePath { get; set; }
    }

    public class ProcessRamInfo
    {
        public int Pid { get; set; }
        public string Name { get; set; }
        public long WorkingSetBytes { get; set; }
    }

    public class RamInfo
    {
        public long TotalBytes { get; set; }
        public long AvailableBytes { get; set; }
        public long UsedBytes { get { return TotalBytes - AvailableBytes; } }
        public double UsedPercent
        {
            get { return TotalBytes > 0 ? (double)UsedBytes / TotalBytes * 100.0 : 0; }
        }
        public List<ProcessRamInfo> TopProcesses { get; set; }

        public RamInfo()
        {
            TopProcesses = new List<ProcessRamInfo>();
        }
    }

    public class HeavyAppInfo
    {
        public string Name { get; set; }
        public string Publisher { get; set; }
        public string Location { get; set; }
        public long SizeBytes { get; set; }
        public string Category { get; set; }
    }

    public class HeavyFolderInfo
    {
        public string Name { get; set; }
        public string FullPath { get; set; }
        public long SizeBytes { get; set; }
        public int FileCount { get; set; }
    }

    public static class FormatHelper
    {
        public static string FormatBytes(long bytes)
        {
            if (bytes < 0) bytes = 0;
            string[] units = LangManager.Current == AppLanguage.Ru
                ? new[] { "Б", "КБ", "МБ", "ГБ", "ТБ" }
                : new[] { "B", "KB", "MB", "GB", "TB" };
            double val = bytes;
            int idx = 0;
            while (val >= 1024.0 && idx < units.Length - 1)
            {
                val /= 1024.0;
                idx++;
            }
            if (idx >= 3) return string.Format("{0:F2} {1}", val, units[idx]);
            if (idx == 2) return string.Format("{0:F1} {1}", val, units[idx]);
            return string.Format("{0:F0} {1}", val, units[idx]);
        }

        public static string FormatSpeed(double bytesPerSec)
        {
            if (bytesPerSec < 0) bytesPerSec = 0;
            bool ru = LangManager.Current == AppLanguage.Ru;
            double kb = bytesPerSec / 1024.0;
            if (kb < 1024.0) return string.Format("{0:F1} {1}", kb, ru ? "КБ/с" : "KB/s");
            double mb = kb / 1024.0;
            if (mb < 1024.0) return string.Format("{0:F1} {1}", mb, ru ? "МБ/с" : "MB/s");
            double gb = mb / 1024.0;
            return string.Format("{0:F2} {1}", gb, ru ? "ГБ/с" : "GB/s");
        }
    }
}
