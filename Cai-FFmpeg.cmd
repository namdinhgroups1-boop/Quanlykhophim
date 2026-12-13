@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Cai-FFmpeg.ps1"
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" echo Installation failed. See message above. No existing FFmpeg installation was replaced.
pause
exit /b %RC%
