using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

namespace KDiskAnalyser
{
    public class AnalysisProgress
    {
        public string StatusText { get; set; }
        public int Percent { get; set; }
        public long ScannedBytes { get; set; }
    }

    public class AnalysisResult
    {
        public List<HeavyAppInfo> HeavyApps { get; set; }
        public List<HeavyFolderInfo> HeavyFolders { get; set; }
        public long TotalDriveScannedBytes { get; set; }
    }

    public class DiskAnalyzer
    {
        public AnalysisResult Analyze(string driveLetter, Action<AnalysisProgress> onProgress, CancellationToken ct)
        {
            var result = new AnalysisResult
            {
                HeavyApps = new List<HeavyAppInfo>(),
                HeavyFolders = new List<HeavyFolderInfo>()
            };

            long totalScanned = 0;

            if (onProgress != null)
                onProgress(new AnalysisProgress { StatusText = "Сканирование установленных программ...", Percent = 10, ScannedBytes = 0 });

            var appsMap = new Dictionary<string, HeavyAppInfo>(StringComparer.OrdinalIgnoreCase);
            var knownLocations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ReadUninstallRegistry(RegistryHive.LocalMachine, RegistryView.Registry64, appsMap, knownLocations, ct);
            ReadUninstallRegistry(RegistryHive.LocalMachine, RegistryView.Registry32, appsMap, knownLocations, ct);
            ReadUninstallRegistry(RegistryHive.CurrentUser, RegistryView.Default, appsMap, knownLocations, ct);

            var regList = appsMap.Values.ToList();
            int regCount = regList.Count;
            for (int i = 0; i < regCount; i++)
            {
                if (ct.IsCancellationRequested) break;
                var app = regList[i];
                if (!string.IsNullOrEmpty(app.Location) && Directory.Exists(app.Location))
                {
                    string trimmed = app.Location.TrimEnd('\\');
                    if (trimmed.Length > 3 && app.SizeBytes <= 0)
                    {
                        int fc;
                        app.SizeBytes = GetDirectorySizeSafe(app.Location, 5, ct, out fc);
                    }
                }
                if (i % 10 == 0 && onProgress != null)
                {
                    int pct = 10 + (int)(25.0 * i / Math.Max(1, regCount));
                    onProgress(new AnalysisProgress { StatusText = "Оценка: " + app.Name, Percent = pct, ScannedBytes = totalScanned });
                }
            }

            if (onProgress != null)
                onProgress(new AnalysisProgress { StatusText = "Проверка Program Files и AppData...", Percent = 38, ScannedBytes = totalScanned });

            var appRoots = new List<string>
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            };

            foreach (var root in appRoots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (ct.IsCancellationRequested) break;
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;

                try
                {
                    foreach (var dir in Directory.GetDirectories(root))
                    {
                        if (ct.IsCancellationRequested) break;
                        string name = Path.GetFileName(dir);
                        if (string.IsNullOrEmpty(name)) continue;
                        if (name.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase) && root.Contains("AppData")) continue;
                        if (name.Equals("Temp", StringComparison.OrdinalIgnoreCase)) continue;

                        bool alreadyKnown = false;
                        foreach (var loc in knownLocations)
                        {
                            if (dir.StartsWith(loc, StringComparison.OrdinalIgnoreCase) || loc.StartsWith(dir, StringComparison.OrdinalIgnoreCase))
                            {
                                alreadyKnown = true;
                                break;
                            }
                        }
                        if (alreadyKnown || appsMap.ContainsKey(name)) continue;

                        int fc;
                        long sz = GetDirectorySizeSafe(dir, 6, ct, out fc);
                        if (sz >= 80L * 1024L * 1024L)
                        {
                            appsMap[name] = new HeavyAppInfo
                            {
                                Name = name,
                                Publisher = root.Contains("AppData") ? "Пользовательское ПО" : "Program Files",
                                Location = dir,
                                SizeBytes = sz,
                                Category = "Папка приложения"
                            };
                        }
                    }
                }
                catch { }
            }

            result.HeavyApps = appsMap.Values
                .Where(a => a.SizeBytes >= 10L * 1024L * 1024L)
                .OrderByDescending(a => a.SizeBytes)
                .Take(40)
                .ToList();

            string driveRoot = driveLetter.EndsWith("\\") ? driveLetter : driveLetter + "\\";
            if (Directory.Exists(driveRoot))
            {
                string[] topDirs = new string[0];
                try { topDirs = Directory.GetDirectories(driveRoot); } catch { }

                int totalDirs = Math.Max(1, topDirs.Length);
                for (int i = 0; i < topDirs.Length; i++)
                {
                    if (ct.IsCancellationRequested) break;
                    string dir = topDirs[i];
                    string name = Path.GetFileName(dir);
                    if (string.IsNullOrEmpty(name)) continue;
                    if (name.Equals("$Recycle.Bin", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (onProgress != null)
                    {
                        int pct = 50 + (int)(48.0 * i / totalDirs);
                        onProgress(new AnalysisProgress { StatusText = "Анализ: " + dir, Percent = pct, ScannedBytes = totalScanned });
                    }

                    int fileCount;
                    long dirSize = GetDirectorySizeSafe(dir, 12, ct, out fileCount);
                    totalScanned += dirSize;

                    if (dirSize > 0)
                    {
                        result.HeavyFolders.Add(new HeavyFolderInfo
                        {
                            Name = name,
                            FullPath = dir,
                            SizeBytes = dirSize,
                            FileCount = fileCount
                        });
                    }
                }

                try
                {
                    long rootFilesSize = 0;
                    int rootFileCount = 0;
                    foreach (var f in Directory.GetFiles(driveRoot))
                    {
                        try
                        {
                            var fi = new FileInfo(f);
                            rootFilesSize += fi.Length;
                            rootFileCount++;
                        }
                        catch { }
                    }
                    if (rootFilesSize > 1024 * 1024)
                    {
                        totalScanned += rootFilesSize;
                        result.HeavyFolders.Add(new HeavyFolderInfo
                        {
                            Name = "(Файлы в корне " + driveLetter + ")",
                            FullPath = driveRoot,
                            SizeBytes = rootFilesSize,
                            FileCount = rootFileCount
                        });
                    }
                }
                catch { }
            }

            result.HeavyFolders = result.HeavyFolders
                .OrderByDescending(f => f.SizeBytes)
                .Take(40)
                .ToList();
            result.TotalDriveScannedBytes = totalScanned;

            if (onProgress != null)
                onProgress(new AnalysisProgress { StatusText = "Анализ завершён", Percent = 100, ScannedBytes = totalScanned });

            return result;
        }

        private void ReadUninstallRegistry(
            RegistryHive hive,
            RegistryView view,
            Dictionary<string, HeavyAppInfo> appsMap,
            HashSet<string> knownLocations,
            CancellationToken ct)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var uninst = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                {
                    if (uninst == null) return;
                    foreach (var subName in uninst.GetSubKeyNames())
                    {
                        if (ct.IsCancellationRequested) break;
                        try
                        {
                            using (var sub = uninst.OpenSubKey(subName))
                            {
                                if (sub == null) continue;
                                object sysComp = sub.GetValue("SystemComponent");
                                if (sysComp != null && Convert.ToInt32(sysComp) == 1) continue;

                                string displayName = Convert.ToString(sub.GetValue("DisplayName"));
                                if (string.IsNullOrWhiteSpace(displayName)) continue;

                                string publisher = Convert.ToString(sub.GetValue("Publisher"));
                                string installLoc = Convert.ToString(sub.GetValue("InstallLocation"));
                                long sizeBytes = 0;
                                object estObj = sub.GetValue("EstimatedSize");
                                if (estObj != null)
                                {
                                    long kb;
                                    if (long.TryParse(estObj.ToString(), out kb) && kb > 0)
                                        sizeBytes = kb * 1024L;
                                }

                                if (!string.IsNullOrWhiteSpace(installLoc))
                                {
                                    string cleanLoc = installLoc.Trim().Trim('"').TrimEnd('\\');
                                    if (cleanLoc.Length > 3)
                                        knownLocations.Add(cleanLoc);
                                    installLoc = cleanLoc;
                                }

                                HeavyAppInfo existing;
                                if (!appsMap.TryGetValue(displayName, out existing) || sizeBytes > existing.SizeBytes)
                                {
                                    appsMap[displayName] = new HeavyAppInfo
                                    {
                                        Name = displayName.Trim(),
                                        Publisher = string.IsNullOrWhiteSpace(publisher) ? "Неизвестно" : publisher.Trim(),
                                        Location = installLoc ?? "",
                                        SizeBytes = sizeBytes,
                                        Category = "Установленное ПО"
                                    };
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private long GetDirectorySizeSafe(string path, int maxDepth, CancellationToken ct, out int fileCount)
        {
            long total = 0;
            int count = 0;
            var stack = new Stack<KeyValuePair<string, int>>();
            stack.Push(new KeyValuePair<string, int>(path, 0));

            while (stack.Count > 0)
            {
                if (ct.IsCancellationRequested) break;
                var item = stack.Pop();
                string curDir = item.Key;
                int depth = item.Value;

                try
                {
                    var dirInfo = new DirectoryInfo(curDir);
                    if ((dirInfo.Attributes & FileAttributes.ReparsePoint) != 0) continue;

                    foreach (var fi in dirInfo.EnumerateFiles())
                    {
                        if (ct.IsCancellationRequested) break;
                        try { total += fi.Length; count++; } catch { }
                    }

                    if (depth < maxDepth)
                    {
                        foreach (var sub in dirInfo.EnumerateDirectories())
                        {
                            if ((sub.Attributes & FileAttributes.ReparsePoint) == 0)
                                stack.Push(new KeyValuePair<string, int>(sub.FullName, depth + 1));
                        }
                    }
                }
                catch { }
            }

            fileCount = count;
            return total;
        }
    }
}
