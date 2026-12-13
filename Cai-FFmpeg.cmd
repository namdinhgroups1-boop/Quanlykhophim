@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Cai-FFmpeg.ps1"
if errorlevel 1 echo Installation failed. See message above. No existing FFmpeg installation was replaced.
pause
