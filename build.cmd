@echo off
setlocal
cd /d "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "refs=/r:System.Xaml.dll /r:%fx%\WPF\WindowsBase.dll /r:%fx%\WPF\PresentationCore.dll /r:%fx%\WPF\PresentationFramework.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll"
set "target=NetworkPulse.exe"
if /i "%3"=="stage" set "target=NetworkPulse.next.exe"
"%fx%\csc.exe" /nologo /optimize+ /target:winexe /win32manifest:app.manifest %refs% /out:%target% Monitor.cs Widget.cs || exit /b 1
if /i "%1"=="test" (
 "%fx%\csc.exe" /nologo /define:TEST /main:Tests %refs% /out:Tests.exe Monitor.cs Widget.cs Tests.cs || exit /b 1
 Tests.exe %2
)
