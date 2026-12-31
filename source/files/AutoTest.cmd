@echo off
setlocal
set "PS1=%~dp0AutoTest.ps1"
if not exist "%PS1%" (
  echo AutoTest.ps1 not found next to this launcher.
  pause
  exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%PS1%" %*
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" (
  echo.
  echo WeaponBench automated test reported a failure. See the report above.
)
endlocal & exit /b %RC%
