@echo off
setlocal
set "page=%~dp0docs\previews\song-select\index.html"
for %%B in ("%ProgramFiles%\Google\Chrome\Application\chrome.exe" "%LocalAppData%\Google\Chrome\Application\chrome.exe" "%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe" "%ProgramFiles%\Microsoft\Edge\Application\msedge.exe") do (
  if exist "%%~B" (
    start "" "%%~B" --user-data-dir="%~dp0build\song-select-browser" --no-first-run --no-default-browser-check --window-size=2560,1440 --start-fullscreen "%page%"
    exit /b
  )
)
start "" "%page%"
