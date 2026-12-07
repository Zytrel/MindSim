@echo off
rem Builds MindSim 3D as a self-contained .exe into the Release folder.
rem Double-click is enough. "build.bat /nopause" runs without waiting for a key at the end.
setlocal
cd /d "%~dp0"
if /i "%~1"=="/nopause" set NOPAUSE=1

dotnet --list-sdks 2>nul | findstr /r "^8\. ^9\. ^1[0-9]\." >nul
if errorlevel 1 (
  echo No .NET SDK version 8 or newer was found.
  echo Install with:  winget install --id Microsoft.DotNet.SDK.8 -e
  goto failed
)

set FLAGS=-c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=true -p:DebugType=none -o Release

echo.
echo === Building MindSim 3D ===
dotnet publish Gui\MindSimGui.csproj %FLAGS%
if errorlevel 1 goto failed


echo.
echo Done. The files are in "%~dp0Release":
dir /b Release\*.exe
if not defined NOPAUSE pause
exit /b 0

:failed
echo.
echo The build failed.
if not defined NOPAUSE pause
exit /b 1
