@echo off
setlocal
pushd "%~dp0" || exit /b 1
call build.cmd
if errorlevel 1 (
  echo Build or tests failed. Close any running SplitPointer window and try again.
  pause
  exit /b 1
)
start "" "%~dp0bin\SplitPointer.exe"
popd
