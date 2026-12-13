@echo off
chcp 65001 >nul
net session >nul 2>&1
if %errorlevel% neq 0 (
    if /i "%~1"=="--nopause" (
        powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -ArgumentList '--nopause' -Verb RunAs"
    ) else (
        powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    )
    exit /b
)
color 0F
title YasakSikici 3000 - Kaldırma
if /i "%~1"=="--nopause" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0manager.ps1" -Action Uninstall -NoPause
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0manager.ps1" -Action Uninstall
)
