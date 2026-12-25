@echo off
setlocal
pushd "%~dp0" || exit /b 1
call desktop-build.cmd
if errorlevel 1 (
  echo Close running Desktop.exe before rebuilding.
  pause
  exit /b 1
)
start "" "%~dp0bin\Desktop.exe"
popd
