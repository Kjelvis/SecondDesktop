@echo off
net session >nul 2>&1
if errorlevel 1 (
  powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
  exit /b
)
rem Back to normal, about 30 pictures a second.
reg delete "HKLM\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations" /v DWMFRAMEINTERVAL /f
if errorlevel 1 (echo Nothing to turn off, or it did not work.) else (echo DONE! Restart the PC.)
pause
