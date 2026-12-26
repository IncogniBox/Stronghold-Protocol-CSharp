@echo off
setlocal
chcp 65001 >nul 2>nul
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\play.ps1" %*
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" if not "%RC%"=="-1073741510" if not "%RC%"=="3221225786" pause
exit /b %RC%
