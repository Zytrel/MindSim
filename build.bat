@echo off
rem Baut beide Versionen von MindSim als eigenstaendige .exe in den Ordner Release.
rem Doppelklick genuegt. Mit "build.bat /nopause" laeuft es ohne Tastendruck am Ende.
setlocal
cd /d "%~dp0"
if /i "%~1"=="/nopause" set NOPAUSE=1

dotnet --list-sdks 2>nul | findstr /r "^8\. ^9\. ^1[0-9]\." >nul
if errorlevel 1 (
  echo Es wurde kein .NET SDK ab Version 8 gefunden.
  echo Installieren mit:  winget install --id Microsoft.DotNet.SDK.8 -e
  goto fehler
)

set FLAGS=-c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=true -p:DebugType=none -o Release

echo.
echo === Baue MindSim 3D ===
dotnet publish Gui\MindSimGui.csproj %FLAGS%
if errorlevel 1 goto fehler

echo.
echo === Baue MindSim Konsole ===
dotnet publish InstanzSimulation.csproj %FLAGS%
if errorlevel 1 goto fehler

echo.
echo Fertig. Die Dateien liegen in "%~dp0Release":
dir /b Release\*.exe
if not defined NOPAUSE pause
exit /b 0

:fehler
echo.
echo Der Build ist fehlgeschlagen.
if not defined NOPAUSE pause
exit /b 1
