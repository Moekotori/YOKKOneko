@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\preview.ps1" -SongSelect
if errorlevel 1 pause
