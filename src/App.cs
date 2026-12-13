using System;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;

[assembly: AssemblyTitle("KDiskAnalyser")]
[assembly: AssemblyDescription("Disk Telemetry, SMART Diagnostics, Live Process I/O & Space Analyser")]
[assembly: AssemblyCompany("KlyuchCode")]
[assembly: AssemblyProduct("KDiskAnalyser")]
[assembly: AssemblyCopyright("Copyright © 2026 KlyuchCode")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace KDiskAnalyser
{
    public class App : Application
    {
        [STAThread]
        public static void Main()
        {
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                MessageBox.Show("Ошибка запуска KDiskAnalyser:\n" + e.ExceptionObject, "KDiskAnalyser — Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            };

            var app = new App();
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
            {
                MessageBox.Show("Ошибка интерфейса:\n" + e.Exception.Message, "KDiskAnalyser — Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                e.Handled = true;
            };

            var win = new MainWindow();
            app.Run(win);
        }
    }
}
