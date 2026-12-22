; NSIS script for the MindSim 3D installer.
; Build: makensis Installer/MindSim3D.nsi  (expects Release\MindSim3D.exe, build it with the Windows-x64 publish profile, see README)
Unicode true
!define VERSION "1.1.0-Alpha1"
!define NAME "MindSim 3D"
!include "MUI2.nsh"
!define MUI_ICON "..\Gui\MindSim.ico"
!define MUI_UNICON "..\Gui\MindSim.ico"

Name "${NAME} ${VERSION}"
OutFile "..\Installer\MindGame3D-Setup-v1.1.0-Alpha1-Release.exe"
InstallDir "$LOCALAPPDATA\Programs\MindSim 3D"
InstallDirRegKey HKCU "Software\MindSim3D" "Dir"
RequestExecutionLevel user
SetCompressor /SOLID lzma

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "..\LICENSE"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\MindSim3D.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "German"

Section "Install"
  SetOutPath "$INSTDIR"
  File "..\Release\MindSim3D.exe"
  File "..\LICENSE"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\${NAME}"
  CreateShortCut "$SMPROGRAMS\${NAME}\${NAME}.lnk" "$INSTDIR\MindSim3D.exe"
  CreateShortCut "$SMPROGRAMS\${NAME}\Deinstallieren.lnk" "$INSTDIR\Uninstall.exe"
  CreateShortCut "$DESKTOP\${NAME}.lnk" "$INSTDIR\MindSim3D.exe"
  WriteRegStr HKCU "Software\MindSim3D" "Dir" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindSim3D" "DisplayName" "${NAME}"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindSim3D" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindSim3D" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindSim3D" "DisplayIcon" "$INSTDIR\MindSim3D.exe"
SectionEnd

Section "Uninstall"
  Delete "$INSTDIR\MindSim3D.exe"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  ; The local AI keeps its model (several GB), its engine and its texts here.
  RMDir /r "$LOCALAPPDATA\MindSim\LocalAI"
  RMDir "$LOCALAPPDATA\MindSim"
  Delete "$DESKTOP\${NAME}.lnk"
  RMDir /r "$SMPROGRAMS\${NAME}"
  DeleteRegKey HKCU "Software\MindSim3D"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindSim3D"
SectionEnd
