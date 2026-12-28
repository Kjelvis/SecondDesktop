@echo off
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo Could not find the Windows compiler. Please open an issue on GitHub with a picture of this.
  pause
  exit /b 1
)
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /out:SecondDesktop.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll SecondDesktop.cs
if errorlevel 1 (
  echo.
  echo It did not work. Please open an issue on GitHub with a picture of this window.
) else (
  echo.
  echo DONE! Now double-click SecondDesktop.exe
)
pause
