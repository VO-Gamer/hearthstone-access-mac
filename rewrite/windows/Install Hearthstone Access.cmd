@echo off
rem Hearthstone Access for Windows: installs the mod and its background helper.
rem Double-click this file. Windows asks for administrator rights (Hearthstone is in Program Files).
rem Other commands: run it from a command prompt with status, remove or install after it.
setlocal
set "CMD=%~1"
if "%CMD%"=="" set "CMD=install"
net session >nul 2>&1
if errorlevel 1 (
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -ArgumentList '%CMD%' -Verb RunAs"
    exit /b
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0hsa-windows.ps1" %CMD%
echo.
pause
