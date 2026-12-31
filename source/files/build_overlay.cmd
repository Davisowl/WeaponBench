@echo off
setlocal
rem Build WeaponBenchOverlay.exe locally from the auditable C# source using the csc.exe that ships with Windows .NET Framework 4.x.
rem Usage: double-click this file, or run it from a command prompt inside the WeaponBench folder.
set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo ERROR: csc.exe not found at "%CSC%"
  echo This build script needs Windows .NET Framework 4.x x64.
  exit /b 1
)
echo Building WeaponBenchOverlay.exe from src\WeaponBenchOverlay.cs + src\WeaponBenchArmoryUI.cs ...
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 /out:"%ROOT%\WeaponBenchOverlay.exe" /win32manifest:"%ROOT%\src\app.manifest" /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll "%ROOT%\src\WeaponBenchOverlay.cs" "%ROOT%\src\WeaponBenchArmoryUI.cs"
if errorlevel 1 (
  echo BUILD FAILED
  exit /b 1
)
echo Build OK: "%ROOT%\WeaponBenchOverlay.exe"
echo You may now start State of Decay 2. Alt+F opens the workbench.
endlocal
