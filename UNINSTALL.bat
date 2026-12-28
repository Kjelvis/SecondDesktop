@echo off
title Second Desktop
set "APP=%LOCALAPPDATA%\Programs\SecondDesktop"
if not exist "%APP%\SecondDesktop.exe" (
  echo Second Desktop is not installed.
  pause
  exit /b 1
)
echo This removes Second Desktop and turns off the extra desktop.
echo Press "Close desktop 2" and close the Second Desktop window first.
choice /m "Continue"
if errorlevel 2 exit /b 0
start "" /wait "%APP%\SecondDesktop.exe" --disable
if errorlevel 1 (
  echo Stopped. Windows needs a Yes to turn off the extra desktop.
  pause
  exit /b 1
)
start "" /wait "%APP%\SecondDesktop.exe" --uninstall
del /q "%APP%\SecondDesktop.exe" "%APP%\old_*.exe" 2>nul
del "%APP%\settings.txt" 2>nul
rmdir "%APP%"
if exist "%APP%\SecondDesktop.exe" (echo Close Second Desktop and try again.) else (echo DONE! It is removed.)
pause
