@echo off
net session >nul 2>&1
if errorlevel 1 (
  powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
  exit /b
)
rem Lets the picture of desktop 2 update up to 60 times a second instead of 30.
reg add "HKLM\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations" /v DWMFRAMEINTERVAL /t REG_DWORD /d 15 /f
if errorlevel 1 (echo It did not work.) else (echo DONE! Restart the PC. TURN_OFF turns it off again.)
pause
