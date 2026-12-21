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
            string driveRoot = NormalizeDriveRoot(driveLetter);

            if (onProgress != null)
                onProgress(new AnalysisProgress { StatusText = "Сканирование установленных программ...", Percent = 10, ScannedBytes = 0 });

            var appsMap = new Dictionary<string, HeavyAppInfo>(StringComparer.OrdinalIgnoreCase);
            var knownLocations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ReadUninstallRegistry(RegistryHive.LocalMachine, RegistryView.Registry64, driveRoot, appsMap, knownLocations, ct);
            ReadUninstallRegistry(RegistryHive.LocalMachine, RegistryView.Registry32, driveRoot, appsMap, knownLocations, ct);
            ReadUninstallRegistry(RegistryHive.CurrentUser, RegistryView.Default, driveRoot, appsMap, knownLocations, ct);

            var regList = appsMap.Values.ToList();
            int regCount = regList.Count;
            for (int i = 0; i < regCount; i++)
            {
                if (ct.IsCancellationRequested) break;
                var app = regList[i];
                if (!string.IsNullOrEmpty(app.Location) && IsOnDrive(app.Location, driveRoot) && Directory.Exists(app.Location))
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
            }
            .Where(r => !string.IsNullOrEmpty(r) && IsOnDrive(r, driveRoot))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

            foreach (var root in appRoots)
            {
                if (ct.IsCancellationRequested) break;
                if (!Directory.Exists(root)) continue;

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
                        string dirNorm = dir.TrimEnd('\\') + "\\";
                        foreach (var loc in knownLocations)
                        {
                            string locNorm = loc.TrimEnd('\\') + "\\";
                            if (dirNorm.StartsWith(locNorm, StringComparison.OrdinalIgnoreCase) || locNorm.StartsWith(dirNorm, StringComparison.OrdinalIgnoreCase))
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
                .Where(a => a.SizeBytes >= 10L * 1024L * 1024L && IsOnDrive(a.Location, driveRoot))
                .OrderByDescending(a => a.SizeBytes)
                .Take(40)
                .ToList();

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
            string driveRoot,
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
                                    installLoc = installLoc.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
                                }
                                else
                                {
                                    string displayIcon = Convert.ToString(sub.GetValue("DisplayIcon"));
                                    string uninstallString = Convert.ToString(sub.GetValue("UninstallString"));
                                    installLoc = TryExtractAppDirectory(displayIcon, uninstallString);
                                }

                                if (string.IsNullOrWhiteSpace(installLoc) || installLoc.Length <= 3 || !IsOnDrive(installLoc, driveRoot))
                                    continue;

                                knownLocations.Add(installLoc);

                                HeavyAppInfo existing;
                                if (!appsMap.TryGetValue(displayName, out existing) || sizeBytes > existing.SizeBytes)
                                {
                                    appsMap[displayName] = new HeavyAppInfo
                                    {
                                        Name = displayName.Trim(),
                                        Publisher = string.IsNullOrWhiteSpace(publisher) ? "Неизвестно" : publisher.Trim(),
                                        Location = installLoc,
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

        private static string NormalizeDriveRoot(string driveLetter)
        {
            if (string.IsNullOrWhiteSpace(driveLetter)) return string.Empty;
            string d = driveLetter.Trim();
            if (d.Length == 1) d += ":\\";
            else if (d.Length == 2 && d[1] == ':') d += "\\";
            else if (!d.EndsWith("\\")) d += "\\";
            return d;
        }

        private static bool IsOnDrive(string path, string driveRoot)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(driveRoot)) return false;
            try
            {
                string clean = path.Trim().Trim('"');
                if (clean.Length < 3 || clean[1] != ':' || (clean[2] != '\\' && clean[2] != '/'))
                    return false;
                string full = Path.GetFullPath(clean);
                string root = Path.GetPathRoot(full);
                return !string.IsNullOrEmpty(root) && root.Equals(driveRoot, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return path.Trim().Trim('"').StartsWith(driveRoot, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static string TryExtractAppDirectory(string displayIcon, string uninstallString)
        {
            string windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";

            string[] candidates = new[] { ExtractExePathFromIcon(displayIcon), ExtractExePathFromUninstall(uninstallString) };
            foreach (var exePath in candidates)
            {
                if (string.IsNullOrWhiteSpace(exePath)) continue;
                try
                {
                    if (exePath.Length < 3 || exePath[1] != ':' || (exePath[2] != '\\' && exePath[2] != '/'))
                        continue;
                    string dir = Path.GetDirectoryName(exePath);
                    if (string.IsNullOrWhiteSpace(dir)) continue;
                    dir = dir.Replace('/', '\\').TrimEnd('\\');
                    if (dir.Length <= 3) continue;
                    if ((dir + "\\").StartsWith(windowsDir, StringComparison.OrdinalIgnoreCase)) continue;
                    if (Directory.Exists(dir))
                        return dir;
                }
                catch { }
            }
            return string.Empty;
        }

        private static string ExtractExePathFromIcon(string displayIcon)
        {
            if (string.IsNullOrWhiteSpace(displayIcon)) return string.Empty;
            string s = displayIcon.Trim();
            int comma = s.LastIndexOf(',');
            if (comma > 0)
            {
                string tail = s.Substring(comma + 1).Trim().Trim('"');
                int dummy;
                if (int.TryParse(tail, out dummy))
                    s = s.Substring(0, comma);
            }
            return s.Trim().Trim('"');
        }

        private static string ExtractExePathFromUninstall(string uninstallString)
        {
            if (string.IsNullOrWhiteSpace(uninstallString)) return string.Empty;
            string s = uninstallString.Trim();
            if (s.StartsWith("msiexec", StringComparison.OrdinalIgnoreCase) ||
                s.StartsWith("rundll32", StringComparison.OrdinalIgnoreCase))
                return string.Empty;

            if (s.StartsWith("\""))
            {
                int endQuote = s.IndexOf('"', 1);
                if (endQuote > 1)
                    return s.Substring(1, endQuote - 1).Trim();
            }

            int exeIdx = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exeIdx > 0)
                return s.Substring(0, exeIdx + 4).Trim().Trim('"');

            return string.Empty;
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
