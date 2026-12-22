@echo off
setlocal
cd /d "%~dp0"
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo RecoverySetup.cs || exit /b 1
RecoverySetup.exe %1
