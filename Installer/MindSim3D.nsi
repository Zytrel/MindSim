; NSIS script for the MindSim 3D installer.
; Build: makensis Installer/MindSim3D.nsi  (expects Release\MindSim3D.exe, build it with the Windows-x64 publish profile, see README)
Unicode true
!define VERSION "1.1.1-Alpha1"
!define NAME "MindSim 3D"
!include "MUI2.nsh"
!define MUI_ICON "..\Gui\MindSim.ico"
!define MUI_UNICON "..\Gui\MindSim.ico"

Name "${NAME} ${VERSION}"
OutFile "..\Installer\MindGame3D-Setup-v1.1.1-Alpha1-Release.exe"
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
  ; The local AI: what it downloaded (the model, several GB, and its engine) goes with the app. Its collections
  ; (what the model wrote and drew and the worlds that grew from it, like saved games) go only if the person says
  ; so; kept ones are there again after a new installation. A silent uninstall keeps them.
  RMDir /r "$LOCALAPPDATA\MindSim\LocalAI\models"
  RMDir /r "$LOCALAPPDATA\MindSim\LocalAI\engine"
  Delete "$LOCALAPPDATA\MindSim\LocalAI\frames.txt"
  Delete "$LOCALAPPDATA\MindSim\LocalAI\engine.log"
  Delete "$LOCALAPPDATA\MindSim\LocalAI\selftest.txt"
  ; The book of discoveries (what happened for the first time, with its date) is kept or deleted with them.
  IfFileExists "$LOCALAPPDATA\MindSim\LocalAI\collections\*.*" askFirst
  IfFileExists "$LOCALAPPDATA\MindSim\book.json" askFirst allOfIt
  askFirst:
    MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "Sollen auch das Buch der Entdeckungen und die Sammlungen der lokalen KI gelöscht werden (ihre Texte, Zeichnungen und Welten)?$\n$\nBei „Nein“ bleiben sie erhalten und sind nach einer neuen Installation wieder da." /SD IDNO IDNO keepThem
  allOfIt:
    RMDir /r "$LOCALAPPDATA\MindSim\LocalAI"
    Delete "$LOCALAPPDATA\MindSim\book.json"
  keepThem:
  RMDir "$LOCALAPPDATA\MindSim\LocalAI"
  ; Where the window stood, and whether the Afterglow shows all its echoes.
  Delete "$LOCALAPPDATA\MindSim\window.txt"
  Delete "$LOCALAPPDATA\MindSim\afterglow-network.txt"
  RMDir "$LOCALAPPDATA\MindSim"
  Delete "$DESKTOP\${NAME}.lnk"
  RMDir /r "$SMPROGRAMS\${NAME}"
  DeleteRegKey HKCU "Software\MindSim3D"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MindSim3D"
SectionEnd
