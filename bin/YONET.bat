@echo off
chcp 65001 >nul
net session >nul 2>&1
if %errorlevel% neq 0 (
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)
color 0F
title YasakSikici 3000
echo.
echo   YasakSikici 3000 yükleniyor...
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0manager.ps1" -Action Menu
