@echo off
setlocal
cd /d "%~dp0"
set "PILOT_CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%PILOT_CSC%" /nologo /target:winexe /out:BlockPilot.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll BlockPilot.cs Updates.cs Motion.cs Efficiency.cs
if errorlevel 1 goto failed
echo Build complete. Open BlockPilot.exe.
pause
exit /b 0
:failed
echo Build failed. See the error above.
pause
exit /b 1
