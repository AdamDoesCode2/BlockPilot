@echo off
setlocal
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /main:Tests /out:BlockPilot.Tests.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll BlockPilot.cs Updates.cs Motion.cs Efficiency.cs Tests.cs EfficiencyTests.cs
if errorlevel 1 exit /b 1
BlockPilot.Tests.exe
pause
