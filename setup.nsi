Unicode true
RequestExecutionLevel user
Name "HandsFree ${VERSION}"
OutFile "dist\HandsFree-${VERSION}-x64-setup.exe"
InstallDir "$LOCALAPPDATA\Programs\HandsFree"
SetCompressor zlib
!include MUI2.nsh
!include x64.nsh
!include LogicLib.nsh
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Nexko.HandsFree"
!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\HandsFree.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_COMPONENTS
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "French"
!insertmacro MUI_LANGUAGE "English"

!macro CheckRunning
  FindWindow $0 "" "HandsFree · Nexko"
  StrCmp $0 0 ready
  MessageBox MB_OK|MB_ICONEXCLAMATION "Quittez HandsFree dans la zone de notification. / Quit HandsFree from the tray." /SD IDOK
  Abort
  ready:
!macroend
Function .onInit
  ${IfNot} ${RunningX64}
    Abort
  ${EndIf}
  !insertmacro CheckRunning
FunctionEnd
Function un.onInit
  !insertmacro CheckRunning
FunctionEnd

Section "HandsFree + Whisper Tiny"
  SectionIn RO
  SetOutPath "$INSTDIR"
  File /r /x linux-x64 /x win-x86 /x win-arm64 ".cache\release\*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\HandsFree.lnk" "$INSTDIR\HandsFree.exe"
  WriteRegStr HKCU "${KEY}" "DisplayName" "HandsFree"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${KEY}" "Publisher" "Nexko"
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\HandsFree.exe"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
SectionEnd
Section /o "Bureau / Desktop"
  CreateShortcut "$DESKTOP\HandsFree.lnk" "$INSTDIR\HandsFree.exe"
SectionEnd

Section "un.HandsFree"
  SectionIn RO
  Delete "$SMPROGRAMS\HandsFree.lnk"
  Delete "$DESKTOP\HandsFree.lnk"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "HandsFree"
  DeleteRegKey HKCU "${KEY}"
  !include ".cache\remove.nsh"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
Section /o "un.Modèles / Models"
  Delete "$LOCALAPPDATA\HandsFree\models\ggml-*.bin"
  Delete "$LOCALAPPDATA\HandsFree\models\ggml-*.bin.part"
  Delete "$LOCALAPPDATA\HandsFree\models\ggml-*.bin.import"
  Delete "$LOCALAPPDATA\HandsFree\models\*.gguf"
  Delete "$LOCALAPPDATA\HandsFree\models\*.gguf.part"
  Delete "$LOCALAPPDATA\HandsFree\models\*.gguf.import"
  Delete "$LOCALAPPDATA\HandsFree\models\parakeet-ultra\encoder.int8.onnx"
  Delete "$LOCALAPPDATA\HandsFree\models\parakeet-ultra\encoder.int8.onnx.import"
  Delete "$LOCALAPPDATA\HandsFree\models\parakeet-ultra\encoder.int8.onnx.part"
  Delete "$LOCALAPPDATA\HandsFree\models\parakeet-ultra\decoder.int8.onnx"
  Delete "$LOCALAPPDATA\HandsFree\models\parakeet-ultra\decoder.int8.onnx.import"
  Delete "$LOCALAPPDATA\HandsFree\models\parakeet-ultra\decoder.int8.onnx.part"
  Delete "$LOCALAPPDATA\HandsFree\models\parakeet-ultra\joiner.int8.onnx"
  Delete "$LOCALAPPDATA\HandsFree\models\parakeet-ultra\joiner.int8.onnx.import"
  Delete "$LOCALAPPDATA\HandsFree\models\parakeet-ultra\joiner.int8.onnx.part"
  Delete "$LOCALAPPDATA\HandsFree\models\parakeet-ultra\tokens.txt"
  Delete "$LOCALAPPDATA\HandsFree\models\parakeet-ultra\tokens.txt.import"
  Delete "$LOCALAPPDATA\HandsFree\models\parakeet-ultra\tokens.txt.part"
  RMDir "$LOCALAPPDATA\HandsFree\models\parakeet-ultra"
  RMDir "$LOCALAPPDATA\HandsFree\models"
SectionEnd
Section /o "un.Préférences / Settings"
  Delete "$LOCALAPPDATA\HandsFree\config.json"
  Delete "$LOCALAPPDATA\HandsFree\config.json.new"
SectionEnd
Section /o "un.Historique / History"
  Delete "$LOCALAPPDATA\HandsFree\history.json"
  Delete "$LOCALAPPDATA\HandsFree\history.json.new"
SectionEnd
Function un.onUninstSuccess
  RMDir "$LOCALAPPDATA\HandsFree"
FunctionEnd
