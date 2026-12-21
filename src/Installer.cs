using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Microsoft.Win32;

[assembly: AssemblyTitle("KDiskAnalyser Setup")]
[assembly: AssemblyCompany("KlyuchCode")]
[assembly: AssemblyProduct("KDiskAnalyser Installer")]
[assembly: AssemblyVersion("1.5.1.0")]

namespace KDiskAnalyserSetup
{
    public class InstallerWindow : Window
    {
        private static readonly Color BgMain = Color.FromRgb(17, 19, 23);
        private static readonly Color BgHeader = Color.FromRgb(22, 25, 31);
        private static readonly Color BgCard = Color.FromRgb(25, 28, 34);
        private static readonly Color BgSub = Color.FromRgb(31, 35, 43);
        private static readonly Color BorderCol = Color.FromRgb(46, 52, 64);
        private static readonly Color Accent = Color.FromRgb(47, 129, 247);
        private static readonly Color Green = Color.FromRgb(46, 160, 67);
        private static readonly Color TextPrimary = Color.FromRgb(230, 237, 243);
        private static readonly Color TextMuted = Color.FromRgb(139, 148, 158);

        private int _lang = 2; // 0=En, 1=Zh, 2=Ru
        private TextBox _pathBox;
        private CheckBox _chkDesktop;
        private CheckBox _chkStartMenu;
        private CheckBox _chkLaunch;
        private ProgressBar _prog;
        private TextBlock _statusText;
        private Button _btnInstall;

        private string T(string en, string zh, string ru)
        {
            return _lang == 0 ? en : (_lang == 1 ? zh : ru);
        }

        public InstallerWindow()
        {
            Title = "KDiskAnalyser Setup v1.5.1";
            Width = 560;
            Height = 420;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            Background = new SolidColorBrush(BgMain);
            BuildUI();
        }

        private void BuildUI()
        {
            var outer = new Border
            {
                Background = new SolidColorBrush(BgMain),
                BorderBrush = new SolidColorBrush(BorderCol),
                BorderThickness = new Thickness(1)
            };

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Header
            var bar = new Border
            {
                Background = new SolidColorBrush(BgHeader),
                BorderBrush = new SolidColorBrush(BorderCol),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(14, 0, 10, 0)
            };
            bar.MouseLeftButtonDown += delegate { DragMove(); };

            var hGrid = new Grid();
            var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var logoBox = new Border
            {
                Width = 20,
                Height = 20,
                Background = new SolidColorBrush(BgCard),
                BorderBrush = new SolidColorBrush(BorderCol),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Margin = new Thickness(0, 0, 9, 0)
            };
            var lg = new Grid();
            lg.Children.Add(new System.Windows.Shapes.Path
            {
                Stroke = new SolidColorBrush(Accent),
                StrokeThickness = 2.0,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Data = Geometry.Parse("M 4,13 A 5.5,5.5 0 1 1 13.5,12"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            lg.Children.Add(new Ellipse { Width = 4, Height = 4, Fill = new SolidColorBrush(Accent) });
            logoBox.Child = lg;
            brand.Children.Add(logoBox);
            brand.Children.Add(new TextBlock
            {
                Text = "KDiskAnalyser Setup",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(TextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            });
            brand.Children.Add(new TextBlock
            {
                Text = "  v1.5.1  •  KlyuchCode",
                FontSize = 11,
                Foreground = new SolidColorBrush(TextMuted),
                VerticalAlignment = VerticalAlignment.Center
            });
            hGrid.Children.Add(brand);

            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var langBtn = MakeBtn(_lang == 0 ? "EN" : (_lang == 1 ? "中文" : "RU"), BgSub, TextMuted, BorderCol, new Thickness(8, 3, 8, 3), 11);
            langBtn.Margin = new Thickness(0, 0, 8, 0);
            langBtn.Click += delegate { _lang = (_lang + 1) % 3; BuildUI(); };
            right.Children.Add(langBtn);

            var closeBox = new Border
            {
                Width = 32,
                Height = 26,
                CornerRadius = new CornerRadius(4),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            var xPath = new System.Windows.Shapes.Path
            {
                Stroke = new SolidColorBrush(TextMuted),
                StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Data = Geometry.Parse("M 0,0 L 8,8 M 8,0 L 0,8"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            closeBox.Child = xPath;
            closeBox.MouseEnter += delegate { closeBox.Background = new SolidColorBrush(Color.FromRgb(232, 17, 35)); xPath.Stroke = Brushes.White; };
            closeBox.MouseLeave += delegate { closeBox.Background = Brushes.Transparent; xPath.Stroke = new SolidColorBrush(TextMuted); };
            closeBox.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            closeBox.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Close(); };
            right.Children.Add(closeBox);
            hGrid.Children.Add(right);
            bar.Child = hGrid;
            Grid.SetRow(bar, 0);
            root.Children.Add(bar);

            // Body
            var body = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
            body.Children.Add(new TextBlock
            {
                Text = T("Install KDiskAnalyser v1.5.1", "安装 KDiskAnalyser v1.5.1", "Установка KDiskAnalyser v1.5.1"),
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(TextPrimary)
            });
            body.Children.Add(new TextBlock
            {
                Text = T("Disk telemetry, SMART diagnostics, live process I/O and space analyser.",
                         "磁盘遥测、SMART 诊断、实时进程读写监控与空间分析工具。",
                         "Телеметрия дисков, диагностика SMART, live-мониторинг процессов и анализ места."),
                FontSize = 12,
                Foreground = new SolidColorBrush(TextMuted),
                Margin = new Thickness(0, 4, 0, 18)
            });

            // Path box
            body.Children.Add(new TextBlock
            {
                Text = T("Installation folder:", "安装目录:", "Папка установки:"),
                FontSize = 12,
                Foreground = new SolidColorBrush(TextPrimary),
                Margin = new Thickness(0, 0, 0, 6)
            });
            var pathRow = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string defaultDir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "KDiskAnalyser");
            _pathBox = new TextBox
            {
                Text = defaultDir,
                Height = 30,
                Padding = new Thickness(8, 5, 8, 5),
                Background = new SolidColorBrush(BgCard),
                Foreground = new SolidColorBrush(TextPrimary),
                BorderBrush = new SolidColorBrush(BorderCol),
                BorderThickness = new Thickness(1),
                FontSize = 12
            };
            Grid.SetColumn(_pathBox, 0);
            pathRow.Children.Add(_pathBox);

            var browseBtn = MakeBtn(T("Browse...", "浏览...", "Обзор..."), BgSub, TextPrimary, BorderCol, new Thickness(12, 5, 12, 5), 12);
            browseBtn.Click += delegate
            {
                var dlg = new SaveFileDialog
                {
                    Title = T("Choose folder", "选择文件夹", "Выберите папку"),
                    FileName = "KDiskAnalyser.exe",
                    InitialDirectory = Directory.Exists(_pathBox.Text) ? _pathBox.Text : "C:\\"
                };
                if (dlg.ShowDialog() == true)
                    _pathBox.Text = System.IO.Path.GetDirectoryName(dlg.FileName);
            };
            Grid.SetColumn(browseBtn, 2);
            pathRow.Children.Add(browseBtn);
            body.Children.Add(pathRow);

            // Checkboxes
            _chkDesktop = MakeCheck(T("Create Desktop shortcut", "创建桌面快捷方式", "Создать ярлык на Рабочем столе"), true);
            _chkStartMenu = MakeCheck(T("Add to Start Menu", "添加到开始菜单", "Добавить в меню Пуск"), true);
            _chkLaunch = MakeCheck(T("Launch KDiskAnalyser after installation", "安装完成后立即启动", "Запустить KDiskAnalyser после установки"), true);
            body.Children.Add(_chkDesktop);
            body.Children.Add(_chkStartMenu);
            body.Children.Add(_chkLaunch);

            _prog = new ProgressBar
            {
                Height = 6,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Background = new SolidColorBrush(Color.FromRgb(40, 45, 55)),
                Foreground = new SolidColorBrush(Accent),
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 14, 0, 6)
            };
            body.Children.Add(_prog);

            _statusText = new TextBlock
            {
                Text = T("Ready to install.", "准备安装。", "Готово к установке."),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(TextMuted),
                Margin = new Thickness(0, 0, 0, 14)
            };
            body.Children.Add(_statusText);

            _btnInstall = MakeBtn(T("Install", "立即安装", "Установить"), Accent, Colors.White, Accent, new Thickness(24, 8, 24, 8), 13);
            _btnInstall.FontWeight = FontWeights.SemiBold;
            _btnInstall.HorizontalAlignment = HorizontalAlignment.Right;
            _btnInstall.Click += delegate { RunInstall(); };
            body.Children.Add(_btnInstall);

            Grid.SetRow(body, 1);
            root.Children.Add(body);
            outer.Child = root;
            Content = outer;
        }

        private async void RunInstall()
        {
            string targetDir = _pathBox.Text.Trim();
            if (string.IsNullOrEmpty(targetDir)) return;
            bool desktopSc = _chkDesktop.IsChecked == true;
            bool startSc = _chkStartMenu.IsChecked == true;
            bool launch = _chkLaunch.IsChecked == true;

            _btnInstall.IsEnabled = false;
            _statusText.Text = T("Installing...", "正在安装...", "Установка...");
            _prog.Value = 25;

            try
            {
                string exePath = System.IO.Path.Combine(targetDir, "KDiskAnalyser.exe");
                await Task.Run(delegate
                {
                    if (!Directory.Exists(targetDir))
                        Directory.CreateDirectory(targetDir);

                    // Stop existing instance if running
                    foreach (var p in Process.GetProcessesByName("KDiskAnalyser"))
                    {
                        try { p.Kill(); p.WaitForExit(2000); } catch { }
                    }

                    using (var resStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("KDiskAnalyser.exe"))
                    {
                        if (resStream == null) throw new Exception("Embedded KDiskAnalyser.exe not found.");
                        using (var fs = File.Create(exePath))
                            resStream.CopyTo(fs);
                    }

                    // Create uninstaller batch
                    string uninstBat = System.IO.Path.Combine(targetDir, "Uninstall.bat");
                    string desktopLnk = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "KDiskAnalyser.lnk");
                    string startLnk = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs", "KDiskAnalyser.lnk");

                    string bat = string.Format(
                        "@echo off\r\n" +
                        "taskkill /f /im KDiskAnalyser.exe >nul 2>&1\r\n" +
                        "del /f /q \"{0}\" >nul 2>&1\r\n" +
                        "del /f /q \"{1}\" >nul 2>&1\r\n" +
                        "reg delete \"HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\KDiskAnalyser\" /f >nul 2>&1\r\n" +
                        "rmdir /s /q \"{2}\" >nul 2>&1\r\n",
                        desktopLnk, startLnk, targetDir);
                    File.WriteAllText(uninstBat, bat);

                    if (desktopSc) CreateShortcut(desktopLnk, exePath, targetDir);
                    if (startSc) CreateShortcut(startLnk, exePath, targetDir);

                    // Register in Windows Apps & Features
                    using (var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\KDiskAnalyser"))
                    {
                        if (key != null)
                        {
                            key.SetValue("DisplayName", "KDiskAnalyser");
                            key.SetValue("DisplayVersion", "1.5.1");
                            key.SetValue("Publisher", "KlyuchCode");
                            key.SetValue("DisplayIcon", exePath);
                            key.SetValue("InstallLocation", targetDir);
                            key.SetValue("UninstallString", "\"" + uninstBat + "\"");
                        }
                    }
                });

                _prog.Value = 100;
                _statusText.Text = T("Installation complete!", "安装完成！", "Установка завершена!");
                _statusText.Foreground = new SolidColorBrush(Green);

                if (launch)
                {
                    Process.Start(new ProcessStartInfo(exePath) { WorkingDirectory = targetDir });
                }
                await Task.Delay(700);
                Close();
            }
            catch (Exception ex)
            {
                _statusText.Text = ex.Message;
                _statusText.Foreground = new SolidColorBrush(Color.FromRgb(248, 81, 73));
                _btnInstall.IsEnabled = true;
            }
        }

        private static void CreateShortcut(string lnkPath, string targetExe, string workDir)
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(lnkPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type st = sc.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { targetExe });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { targetExe + ",0" });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "KDiskAnalyser — KlyuchCode" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
            }
            catch { }
        }

        private static CheckBox MakeCheck(string text, bool isChecked)
        {
            return new CheckBox
            {
                Content = text,
                IsChecked = isChecked,
                Foreground = new SolidColorBrush(TextPrimary),
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 7)
            };
        }

        private static Button MakeBtn(string text, Color bg, Color fg, Color borderCol, Thickness pad, double fontSize)
        {
            var btn = new Button
            {
                Content = text,
                Background = new SolidColorBrush(bg),
                Foreground = new SolidColorBrush(fg),
                BorderBrush = new SolidColorBrush(borderCol),
                BorderThickness = new Thickness(1),
                Padding = pad,
                FontSize = fontSize,
                Cursor = Cursors.Hand
            };
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(BorderThicknessProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            var dis = new Trigger { Property = IsEnabledProperty, Value = false };
            dis.Setters.Add(new Setter(OpacityProperty, 0.45));
            tpl.Triggers.Add(dis);
            btn.Template = tpl;
            return btn;
        }
    }

    public class SetupApp : Application
    {
        [STAThread]
        public static void Main()
        {
            var app = new SetupApp();
            app.Run(new InstallerWindow());
        }
    }
}
