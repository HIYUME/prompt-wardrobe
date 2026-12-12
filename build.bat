@echo off
setlocal
chcp 65001 >nul
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" goto no_csc

set "OUT=dist\WardrobePrompt.exe"
if not exist "dist" mkdir "dist"

set "ICONOPT="
if exist "assets\app.ico" if exist "assets\appicon.png" set "ICONOPT=/win32icon:assets\app.ico /resource:assets\appicon.png,appicon.png"

echo [1/2] Compiling...
"%CSC%" /nologo /target:winexe /codepage:65001 /optimize+ /out:"%OUT%" %ICONOPT% ^
  /reference:System.Windows.Forms.dll ^
  /reference:System.Drawing.dll ^
  /reference:System.Web.Extensions.dll ^
  src\*.cs

if errorlevel 1 goto failed

echo [2/2] Running self test...
"%OUT%" --selftest
if errorlevel 1 (
  echo [WARN] selftest reported failures, see ????????????.txt
) else (
  echo [OK] selftest passed
)

echo.
echo Build finished: %OUT%
echo Copy the exe anywhere you like; put your data folders (?????? / ??????) next to it.
goto end

:no_csc
echo [ERROR] csc.exe not found. This project needs .NET Framework 4.x.
echo         Usually it is already installed on Windows 10/11.
pause
exit /b 1

:failed
echo [ERROR] Compile failed.
pause
exit /b 1

:end
endlocal
