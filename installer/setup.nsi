Unicode true
RequestExecutionLevel user
Name "HandsFree ${VERSION}"
OutFile "dist\HandsFree-${VERSION}-x64-setup.exe"
InstallDir "$LOCALAPPDATA\Programs\HandsFree"
SetCompressor zlib
!include MUI2.nsh
!include x64.nsh
!include LogicLib.nsh
!include FileFunc.nsh
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Nexko.HandsFree"
!define MUI_ABORTWARNING
!define MUI_ICON "assets\logo.ico"
!define MUI_UNICON "assets\logo.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "installer\setup.bmp"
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
!ifndef TITLE
  !define TITLE "HandsFree · Nexko"
!endif
LangString CloseText ${LANG_FRENCH} "HandsFree est ouvert. Le fermer pour continuer ?"
LangString CloseText ${LANG_ENGLISH} "HandsFree is open. Close it to continue?"
LangString QuitText ${LANG_FRENCH} "HandsFree est encore ouvert. Quitte-le depuis son icône près de l’horloge, puis réessaie."
LangString QuitText ${LANG_ENGLISH} "HandsFree is still open. Quit it from its icon near the clock, then try again."

; Set when HandsFree updates itself: "window" or "tray", the way it must come back.
Var Updating

!macro CheckRunning UN
  FindWindow $0 "" "${TITLE}"
  StrCmp $0 0 closed
  MessageBox MB_OKCANCEL|MB_ICONQUESTION "$(CloseText)" /SD IDOK IDOK close
  Abort
  close:
  ; HandsFree 1.5 and later quit on this message, unless a dictation is in progress.
  SendMessage $0 0x8002 0 0 /TIMEOUT=2000
  StrCpy $1 0
  wait:
  Sleep 250
  FindWindow $0 "" "${TITLE}"
  StrCmp $0 0 closed
  IntOp $1 $1 + 1
  IntCmp $1 20 0 wait
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(QuitText)" /SD IDCANCEL IDRETRY close
  Abort
  closed:
  ; The engine process ends just after the window. Until then its files are locked, and a silent setup would skip them.
  StrCpy $1 0
  locked:
  IfFileExists "$INSTDIR\HandsFree.exe" 0 ready
  ClearErrors
  FileOpen $2 "$INSTDIR\HandsFree.exe" a
  IfErrors 0 free
  Sleep 250
  IntOp $1 $1 + 1
  IntCmp $1 40 0 locked
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(QuitText)" /SD IDCANCEL IDRETRY close
  Call ${UN}Return
  Abort
  free:
  FileClose $2
  ready:
!macroend
!macro Return UN
Function ${UN}Return
  StrCmp $Updating "" done
  StrCpy $3 ""
  StrCmp $Updating "tray" 0 +2
  StrCpy $3 "--tray"
  Exec '"$INSTDIR\HandsFree.exe" $3'
  done:
FunctionEnd
!macroend
!insertmacro Return ""
!insertmacro Return "un."
; The window people see, Install.cs. It runs this same file again with /S. The pages above only serve if it cannot open.
!macro Front ARGUMENTS
  InitPluginsDir
  File "/oname=$PLUGINSDIR\HandsFreeSetup.exe" ".cache\front\HandsFreeSetup.exe"
  File "/oname=$PLUGINSDIR\Buttons.xaml" "src\Buttons.xaml"
  File "/oname=$PLUGINSDIR\SourceSans3-Regular.ttf" ".cache\fonts\SourceSans3-Regular.ttf"
  File "/oname=$PLUGINSDIR\SourceSans3-Semibold.ttf" ".cache\fonts\SourceSans3-Semibold.ttf"
  File "/oname=$PLUGINSDIR\Literata36pt-Medium.ttf" ".cache\fonts\Literata36pt-Medium.ttf"
  ClearErrors
  ExecWait '"$PLUGINSDIR\HandsFreeSetup.exe" ${ARGUMENTS}' $0
  ${IfNot} ${Errors}
  ${AndIf} $0 == 0
    SetErrorLevel 0
    Quit
  ${EndIf}
!macroend
Function .onInit
  ${IfNot} ${RunningX64}
    Abort
  ${EndIf}
  ${IfNot} ${Silent}
    !insertmacro Front '"$EXEPATH" "$INSTDIR" ${TOTAL} ${VERSION}'
  ${EndIf}
  ${GetParameters} $0
  ${GetOptions} $0 "/UPDATE=" $Updating
  !insertmacro CheckRunning ""
FunctionEnd
Function .onInstSuccess
  Call Return
FunctionEnd
Function .onInstFailed
  Call Return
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
  Delete "$LOCALAPPDATA\HandsFree\updates\*.*"
  RMDir "$LOCALAPPDATA\HandsFree\updates"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
Section /o "un.Modèles / Models" Models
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
Section /o "un.Préférences / Settings" Settings
  Delete "$LOCALAPPDATA\HandsFree\config.json"
  Delete "$LOCALAPPDATA\HandsFree\config.json.new"
SectionEnd
Section /o "un.Historique / History" Journal
  Delete "$LOCALAPPDATA\HandsFree\history.json"
  Delete "$LOCALAPPDATA\HandsFree\history.json.new"
SectionEnd
Function un.onUninstSuccess
  RMDir "$LOCALAPPDATA\HandsFree"
FunctionEnd
; After the sections, whose numbers it uses.
Function un.onInit
  ${IfNot} ${Silent}
    !insertmacro Front '/remove "$INSTDIR\Uninstall.exe" "$INSTDIR"'
  ${EndIf}
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/MODELS" $1
  ${IfNot} ${Errors}
    !insertmacro SelectSection ${Models}
  ${EndIf}
  ClearErrors
  ${GetOptions} $0 "/SETTINGS" $1
  ${IfNot} ${Errors}
    !insertmacro SelectSection ${Settings}
    !insertmacro SelectSection ${Journal}
  ${EndIf}
  !insertmacro CheckRunning "un."
FunctionEnd
