@echo off
setlocal
cd /d "%~dp0"

REM The app can't be rebuilt while it is running, because Windows locks the exe.
tasklist /FI "IMAGENAME eq SISRWatcher.exe" 2>nul | find /I "SISRWatcher.exe" >nul
if not errorlevel 1 (
    echo SISR watcher is still running, so it can't be rebuilt.
    echo Right-click its tray icon, choose Quit, then run build.bat again.
    echo.
    pause
    exit /b 1
)

REM "dotnet" can exist without the SDK (runtime only), so check for an SDK specifically.
set "HAS_SDK="
for /f "delims=" %%i in ('dotnet --list-sdks 2^>nul') do set "HAS_SDK=1"
if not defined HAS_SDK (
    echo The .NET SDK was not found. You may have the runtime only, which can run apps but not build them.
    echo.
    echo Install the SDK with this command, then run build.bat again:
    echo     winget install Microsoft.DotNet.SDK.8
    echo.
    pause
    exit /b 1
)

REM Remove the previous build, and stop if that isn't possible so an old exe can't be mistaken for a new one.
if exist "dist\SISRWatcher.exe" del /q "dist\SISRWatcher.exe" 2>nul
if exist "dist\SISRWatcher.exe" (
    echo Couldn't remove the old dist\SISRWatcher.exe. Make sure the app is closed, then try again.
    echo.
    pause
    exit /b 1
)

echo Building SISR watcher...
dotnet publish SISRWatcher.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
if errorlevel 1 goto :failed
if not exist "dist\SISRWatcher.exe" goto :failed

echo.
echo Done. Your app is at: %~dp0dist\SISRWatcher.exe
pause
exit /b 0

:failed
echo.
echo The build failed, so a new dist\SISRWatcher.exe was not created.
echo Copy the messages above and send them to Claude.
echo.
pause
exit /b 1
