using System;
using System.Collections.Generic;
using System.IO;

namespace KDiskAnalyser
{
    public enum AppLanguage
    {
        En = 0,
        Zh = 1,
        Ru = 2
    }

    public static class LangManager
    {
        public static AppLanguage Current = AppLanguage.Ru;

        private static readonly Dictionary<string, string[]> Strings = new Dictionary<string, string[]>
        {
            // Order: [0]=English, [1]=Chinese, [2]=Russian
            { "TabDisks", new[] { "Disk Monitor", "磁盘监控", "Монитор дисков" } },
            { "TabRam", new[] { "Memory (RAM)", "内存 (RAM)", "Память (RAM)" } },
            { "TabAnalyzer", new[] { "Space Analyser", "空间分析", "Анализ пространства" } },
            { "TabVersions", new[] { "Versions", "版本历史", "Версии" } },
            { "TabSettings", new[] { "Settings", "设置", "Настройки" } },

            { "ThemeDark", new[] { "Theme: Dark", "主题: 深色", "Тема: Тёмная" } },
            { "ThemeLight", new[] { "Theme: Light", "主题: 浅色", "Тема: Светлая" } },

            { "DrivesHeader", new[] { "DRIVES", "驱动器", "НАКОПИТЕЛИ" } },
            { "TotalLabel", new[] { "Total: ", "总计: ", "Всего: " } },
            { "TotalTooltip", new[] { "Total across all drives: {0} (free {1})", "所有磁盘总计: {0} (可用 {1})", "Суммарно по всем дискам: {0} (свободно {1})" } },
            { "FreeShort", new[] { " free", " 可用", " своб." } },
            { "ScanningDisks", new[] { "Scanning drives...", "正在扫描磁盘...", "Сканирование дисков..." } },
            { "ReadingWmi", new[] { "Reading WMI / SMART...", "正在读取 WMI / SMART...", "Чтение WMI / SMART..." } },
            { "DiskPrefix", new[] { "Drive ", "磁盘 ", "Диск " } },
            { "LocalDisk", new[] { "Local Disk", "本地磁盘", "Локальный диск" } },
            { "FreeOfUsed", new[] { "Free: {0} of {1} ({2:F1}% used)", "可用: {0} / {1} (已用 {2:F1}%)", "Свободно: {0} из {1} ({2:F1}% занято)" } },

            { "TempLabel", new[] { "Temp: ", "温度: ", "Темп: " } },
            { "NA", new[] { "N/A", "无数据", "н/д" } },
            { "HoursLabel", new[] { "Power-on: {0} h", "通电时间: {0} 小时", "Наработка: {0} ч" } },
            { "WearLabel", new[] { "Wear: {0}%", "损耗: {0}%", "Износ: {0}%" } },
            { "ReallocLabel", new[] { "Reallocated: {0}", "重映射扇区: {0}", "Переназн. сектора: {0}" } },

            { "IoSpeedTitle", new[] { "I/O SPEED", "I/O 速度", "СКОРОСТЬ I/O" } },
            { "ScaleLabel", new[] { "MB/s (scale {0})", "MB/s (量程 {0})", "МБ/с (шкала {0})" } },
            { "ChartTitle", new[] { "SPEED GRAPH (60 SEC)", "速度曲线 (60 秒)", "ГРАФИК СКОРОСТИ (60 СЕК)" } },
            { "ChartScale", new[] { "Scale: ", "量程: ", "Шкала: " } },

            { "SmartLabel", new[] { "SMART", "SMART", "SMART" } },
            { "NoSmartLabel", new[] { "NO SMART", "无 SMART", "НЕТ SMART" } },
            { "HealthState", new[] { "Health: ", "健康状态: ", "Состояние: " } },
            { "SourceLabel", new[] { "Source: ", "数据源: ", "Источник: " } },
            { "HealthExcellent", new[] { "Excellent", "极佳", "Отличное" } },
            { "HealthGood", new[] { "Good", "良好", "Хорошее" } },
            { "HealthWarning", new[] { "Warning", "警告", "Внимание" } },
            { "HealthCritical", new[] { "Critical", "严重", "Критическое" } },
            { "HealthNoData", new[] { "No data", "无数据", "Нет данных" } },
            { "NoSmartCtrl", new[] { "Controller does not report SMART", "控制器未提供 SMART", "Контроллер не отдаёт SMART" } },
            { "NoSmartTel", new[] { "No SMART telemetry", "无 SMART 遥测数据", "Нет телеметрии SMART" } },

            { "DiskMetricsHeader", new[] { "DISK METRICS", "磁盘指标", "ПОКАЗАТЕЛИ ДИСКА" } },
            { "Read", new[] { "Read", "读取", "Чтение" } },
            { "Write", new[] { "Write", "写入", "Запись" } },
            { "ReadShort", new[] { "R: ", "读: ", "Чт: " } },
            { "WriteShort", new[] { "W: ", "写: ", "Зп: " } },
            { "Activity", new[] { "Activity", "活动时间", "Активность" } },
            { "QueueIo", new[] { "I/O Queue", "I/O 队列", "Очередь I/O" } },

            { "ProcIoHeader", new[] { "PROCESSES USING DISKS (LIVE I/O)", "正在读写磁盘的进程 (实时 I/O)", "ПРОЦЕССЫ С НАГРУЗКОЙ НА ДИСК (LIVE I/O)" } },
            { "NoProcIo", new[] { "No active disk I/O (> 0.5 KB/s) right now.", "当前无活跃磁盘读写 (> 0.5 KB/s)。", "Активных дисковых операций (> 0.5 КБ/с) сейчас нет." } },
            { "FileWatchHeader", new[] { "LIVE FILE WRITES ON DRIVE {0}", "磁盘 {0} 实时文件写入", "ЗАПИСЬ ФАЙЛОВ НА ДИСК {0} В РЕАЛЬНОМ ВРЕМЕНИ" } },
            { "WaitingFileWrites", new[] { "Waiting for file writes on selected drive...", "等待所选磁盘的文件写入...", "Ожидание записи файлов на выбранный диск..." } },
            { "ActWrite", new[] { "Write", "写入", "Запись" } },
            { "ActCreate", new[] { "Created", "新建", "Создан" } },
            { "ActDelete", new[] { "Deleted", "删除", "Удалён" } },
            { "ActRename", new[] { "Renamed", "重命名", "Переим." } },

            { "RamHeader", new[] { "SYSTEM MEMORY (RAM)", "系统内存 (RAM)", "ОПЕРАТИВНАЯ ПАМЯТЬ (RAM)" } },
            { "RamUsedRing", new[] { "USED", "已用", "ЗАНЯТО" } },
            { "RamUsed", new[] { "Used: {0} ({1:F1}%)", "已用: {0} ({1:F1}%)", "Занято: {0} ({1:F1}%)" } },
            { "RamAvail", new[] { "Available: ", "可用: ", "Доступно: " } },
            { "RamTotal", new[] { "Total: ", "总计: ", "Всего: " } },
            { "RamTopProcs", new[] { "TOP-15 PROCESSES BY MEMORY USAGE", "内存占用前 15 进程", "ТОП-15 ПРОЦЕССОВ ПО ПОТРЕБЛЕНИЮ ПАМЯТИ" } },

            { "DriveForAnalysis", new[] { "Drive to analyse:", "分析磁盘:", "Диск для анализа:" } },
            { "StartAnalysis", new[] { "Start Analysis", "开始分析", "Запустить анализ" } },
            { "StopAnalysis", new[] { "Stop", "停止", "Остановить" } },
            { "AnalysisHint", new[] { "Select a drive and click Start Analysis to find large apps and folders.", "选择磁盘并点击「开始分析」，查找占用空间最大的程序和文件夹。", "Выберите диск и нажмите «Запустить анализ» для поиска крупных программ и папок." } },
            { "HeavyAppsHeader", new[] { "LARGE APPS & GAMES", "大型应用与游戏", "КРУПНЫЕ ПРИЛОЖЕНИЯ И ИГРЫ" } },
            { "HeavyFoldersHeader", new[] { "LARGE FOLDERS ON DRIVE", "磁盘上的大型文件夹", "КРУПНЫЕ ПАПКИ НА ДИСКЕ" } },
            { "NoAppsFound", new[] { "No large applications found.", "未找到大型应用程序。", "Крупных приложений не найдено." } },
            { "NoFoldersFound", new[] { "No folders found.", "未找到文件夹。", "Папок не найдено." } },
            { "FilesCount", new[] { "{0}  •  {1} files", "{0}  •  {1} 个文件", "{0}  •  {1} файлов" } },
            { "OpenBtn", new[] { "Open", "打开", "Открыть" } },

            { "VersionsHeader", new[] { "VERSION CONTROL & CHANGELOG", "版本控制与更新日志", "КОНТРОЛЬ ВЕРСИЙ И ИСТОРИЯ ИЗМЕНЕНИЙ" } },
            { "CurrentBuild", new[] { "Current build: KDiskAnalyser v{0} ({1})  •  Author: {2}  •  Privilege: {3}", "当前版本: KDiskAnalyser v{0} ({1})  •  作者: {2}  •  权限: {3}", "Текущая сборка: KDiskAnalyser v{0} ({1})  •  Разработчик: {2}  •  Права: {3}" } },
            { "AdminMode", new[] { "Administrator", "管理员", "Администратор" } },
            { "UserMode", new[] { "Standard User", "普通用户", "Обычный пользователь" } },

            { "SettingsHeader", new[] { "APPLICATION SETTINGS", "应用设置", "НАСТРОЙКИ ПРИЛОЖЕНИЯ" } },
            { "LanguageTitle", new[] { "Interface Language", "界面语言", "Язык интерфейса" } },
            { "LanguageDesc", new[] { "Select the language for all menus, metrics and diagnostics.", "选择界面、指标和诊断信息的显示语言。", "Выберите язык для всех разделов, показателей и диагностики." } },
            { "ThemeTitle", new[] { "Appearance Theme", "外观主题", "Тема оформления" } },
            { "ThemeDesc", new[] { "Switch between strict dark and clean light themes.", "在深色工程主题与浅色主题之间切换。", "Переключение между строгой тёмной и светлой темой." } },
            { "DarkBtn", new[] { "Dark", "深色", "Тёмная" } },
            { "LightBtn", new[] { "Light", "浅色", "Светлая" } },

            { "FooterLeft", new[] { "{0}  •  KDiskAnalyser v{1}  •  {2}", "{0}  •  KDiskAnalyser v{1}  •  {2}", "{0}  •  KDiskAnalyser v{1}  •  {2}" } },
            { "FooterSummary", new[] { "RAM: {0}/{1} ({2:F0}%)  |  Disks: R {3}  W {4}", "内存: {0}/{1} ({2:F0}%)  |  磁盘: 读 {3}  写 {4}", "RAM: {0}/{1} ({2:F0}%)  |  Диски: Чтение {3}  Запись {4}" } },
            { "InitTelemetry", new[] { "Initializing telemetry...", "正在初始化遥测...", "Инициализация телеметрии..." } },

            { "UpdaterTitle", new[] { "Update Application", "更新应用", "Обновление приложения" } },
            { "UpdaterDesc", new[] { "Check GitHub Releases or select a new KDiskAnalyser.exe file to update in-place.", "从 GitHub Releases 检查更新，或选择新的 KDiskAnalyser.exe 文件一键覆盖更新。", "Проверьте обновления на GitHub или выберите новый файл KDiskAnalyser.exe для замены в 1 клик." } },
            { "CheckOnlineBtn", new[] { "Check Online (GitHub)", "在线检查更新", "Проверить онлайн (GitHub)" } },
            { "UpdateFromFileBtn", new[] { "Update from .exe file", "从 .exe 文件更新", "Обновить из файла (.exe)" } },
            { "CheckingUpdate", new[] { "Checking for updates...", "正在检查更新...", "Проверка обновлений..." } },
            { "UpToDate", new[] { "You have the latest version (v{0}).", "当前已是最新版本 (v{0})。", "У вас установлена актуальная версия (v{0})." } },
            { "UpdateAvailable", new[] { "New version v{0} found! Downloading...", "发现新版本 v{0}！正在下载...", "Найдена новая версия v{0}! Загрузка..." } },
            { "UpdateError", new[] { "Update check failed: {0}", "更新失败: {0}", "Ошибка обновления: {0}" } },
            { "RepoLabel", new[] { "GitHub Repo:", "GitHub 仓库:", "GitHub репозиторий:" } },
            { "UpdateBannerText", new[] { "New version v{0} is available!", "发现新版本 v{0}！", "Доступна новая версия v{0}!" } },
            { "UpdateNowBtn", new[] { "Update Now", "立即更新", "Обновить сейчас" } },
            { "DismissBtn", new[] { "Dismiss", "忽略", "Скрыть" } }
        };

        public static string T(string key)
        {
            string[] arr;
            if (Strings.TryGetValue(key, out arr))
                return arr[(int)Current];
            return key;
        }
    }

    public static class SettingsManager
    {
        public static string UpdateRepo = "KlyuchCode/KDiskAnalyser";
        public static DateTime LastUpdateCheckUtc = DateTime.MinValue;

        private static readonly string SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "KDiskAnalyser", "settings.ini");

        public static void Load()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return;
                foreach (var line in File.ReadAllLines(SettingsPath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    if (k == "Language")
                    {
                        if (v == "En") LangManager.Current = AppLanguage.En;
                        else if (v == "Zh") LangManager.Current = AppLanguage.Zh;
                        else LangManager.Current = AppLanguage.Ru;
                    }
                    else if (k == "Theme")
                    {
                        ThemeManager.Current = (v == "Light") ? ThemeManager.Light : ThemeManager.Dark;
                    }
                    else if (k == "UpdateRepo" && !string.IsNullOrWhiteSpace(v))
                    {
                        UpdateRepo = v;
                    }
                    else if (k == "LastUpdateCheckUtc")
                    {
                        DateTime dt;
                        if (DateTime.TryParse(v, null, System.Globalization.DateTimeStyles.RoundtripKind, out dt))
                            LastUpdateCheckUtc = dt;
                    }
                }
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(SettingsPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string content = "Language=" + LangManager.Current + Environment.NewLine +
                                 "Theme=" + (ThemeManager.Current.IsDark ? "Dark" : "Light") + Environment.NewLine +
                                 "UpdateRepo=" + UpdateRepo + Environment.NewLine +
                                 "LastUpdateCheckUtc=" + LastUpdateCheckUtc.ToString("o") + Environment.NewLine;
                File.WriteAllText(SettingsPath, content);
            }
            catch { }
        }
    }
}
