@echo off
title Second Desktop
cd /d "%~dp0files" 2>nul || goto notextracted
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "APP=%LOCALAPPDATA%\Programs\SecondDesktop"

if not exist "SecondDesktop.cs" goto notextracted
if not exist "icon.ico" goto notextracted
if not exist "%CSC%" goto nocompiler
if not exist "%APP%" mkdir "%APP%"

echo Making the program from SecondDesktop.cs ...
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:icon.ico "/out:%APP%\new.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll SecondDesktop.cs
if errorlevel 1 goto failed

rem An open program can be renamed but not replaced, so the old one is moved away first.
del /q "%APP%\old_*.exe" 2>nul
if exist "%APP%\SecondDesktop.exe" ren "%APP%\SecondDesktop.exe" "old_%RANDOM%%RANDOM%.exe"
move /y "%APP%\new.exe" "%APP%\SecondDesktop.exe" >nul
if errorlevel 1 goto inuse

start "" /wait "%APP%\SecondDesktop.exe" --install
if errorlevel 1 goto failed

echo.
echo DONE! Click "Second Desktop" on your desktop.
echo Did you have an older version open? Close its window, then open the new one.
echo You can delete this folder now, but keep the zip file if you want to uninstall later.
pause
exit /b 0

:notextracted
echo Right-click the zip file and choose Extract All first. Then open INSTALL in the new folder.
pause
exit /b 1

:nocompiler
echo Could not find the Windows compiler. Please open an issue on GitHub with a picture of this.
pause
exit /b 1

:inuse
echo Second Desktop is open. Close its window and run INSTALL again.
pause
exit /b 1

:failed
echo.
echo It did not work. Please open an issue on GitHub with a picture of this window.
pause
exit /b 1
