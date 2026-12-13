@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF
set FX=C:\Windows\Microsoft.NET\Framework64\v4.0.30319

"%CSC%" /target:winexe /platform:x64 /optimize+ ^
  /win32icon:"src\app.ico" ^
  /win32manifest:"src\app.manifest" ^
  /out:"KDiskAnalyser.exe" ^
  /r:"%WPF%\PresentationFramework.dll" ^
  /r:"%WPF%\PresentationCore.dll" ^
  /r:"%WPF%\WindowsBase.dll" ^
  /r:"%FX%\System.Xaml.dll" ^
  /r:"%FX%\System.Management.dll" ^
  /r:"%FX%\System.Core.dll" ^
  /r:"%FX%\System.dll" ^
  src\Models.cs src\Theme.cs src\Localization.cs src\TelemetryService.cs src\DiskAnalyzer.cs src\Controls.cs src\MainWindow.cs src\App.cs

if %errorlevel% equ 0 (
    echo Build succeeded: KDiskAnalyser.exe
) else (
    echo Build failed!
)
pause
