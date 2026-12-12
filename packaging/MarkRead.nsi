Unicode true
RequestExecutionLevel user
SetCompressor /SOLID zlib
Name "MarkRead"
OutFile "${OUTPUT}"
!ifdef SMOKE_DIR
InstallDir "${SMOKE_DIR}"
!else
InstallDir "$LOCALAPPDATA\Programs\MarkRead"
!endif
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "MarkRead"
VIAddVersionKey "LegalCopyright" "MarkRead contributors (MIT)"
VIAddVersionKey "FileDescription" "MarkRead Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
!include "MUI2.nsh"
!include "nsDialogs.nsh"
!include "FileFunc.nsh"
Var DesktopLink
Var DesktopChecked
Var DesktopExplicit
Var DesktopBox
Var OwnDesktopLink
!insertmacro MUI_PAGE_WELCOME
Page custom DesktopPage DesktopPageLeave
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"
!macro RequireClosed
  IfFileExists "$INSTDIR\MarkRead.exe" 0 appClosed
  System::Call 'kernel32::CreateFileW(w "$INSTDIR\MarkRead.exe", i 0x40000000, i 0, p 0, i 3, i 0x80, p 0) p.r0'
  StrCmp $0 -1 appInUse
  System::Call 'kernel32::CloseHandle(p r0)'
  Goto appClosed
appInUse:
  MessageBox MB_OK|MB_ICONEXCLAMATION "Закройте MarkRead и повторите попытку." /SD IDOK
  SetErrorLevel 1
  Abort
appClosed:
!macroend
!macro DesktopPath
!ifdef SMOKE_DIR
  StrCpy $DesktopLink "${SMOKE_DIR}-desktop\MarkRead.lnk"
!else
  StrCpy $DesktopLink "$DESKTOP\MarkRead.lnk"
!endif
!macroend

; Resolve ownership by comparing exact target, empty arguments, icon path and index.
!macro DesktopOwner prefix
Function ${prefix}DesktopOwner
  StrCpy $OwnDesktopLink 0
  IfFileExists "$DesktopLink" 0 linkDone
  System::Call 'ole32::CoCreateInstance(g "{00021401-0000-0000-C000-000000000046}", p 0, i 1, g "{000214F9-0000-0000-C000-000000000046}", *p .r1) i.r0'
  StrCmp $0 0 0 linkDone
  System::Call '$1->0(g "{0000010B-0000-0000-C000-000000000046}", *p .r2) i.r0'
  StrCmp $0 0 0 releaseLink
  System::Call '$2->5(w "$DesktopLink", i 0) i.r0'
  StrCmp $0 0 0 releasePersist
  System::Call '$1->3(w .r3, i ${NSIS_MAX_STRLEN}, p 0, i 4) i.r0'
  StrCmp $0 0 0 releasePersist
  StrCmp $3 "$INSTDIR\MarkRead.exe" 0 releasePersist
  System::Call '$1->6(w .r3, i ${NSIS_MAX_STRLEN}) i.r0'
  StrCmp $0 0 0 releasePersist
  StrCmp $3 "MarkRead Setup Desktop Shortcut" 0 releasePersist
  System::Call '$1->10(w .r3, i ${NSIS_MAX_STRLEN}) i.r0'
  StrCmp $0 0 0 releasePersist
  StrCmp $3 "" 0 releasePersist
  System::Call '$1->16(w .r3, i ${NSIS_MAX_STRLEN}, *i .r4) i.r0'
  StrCmp $0 0 0 releasePersist
  StrCmp $3 "$INSTDIR\MarkRead.exe" 0 releasePersist
  StrCmp $4 0 0 releasePersist
  StrCpy $OwnDesktopLink 1
releasePersist:
  System::Call '$2->2()'
releaseLink:
  System::Call '$1->2()'
linkDone:
FunctionEnd
!macroend
!insertmacro DesktopOwner ""
!insertmacro DesktopOwner "un."

Function DesktopInitial
  StrCpy $DesktopChecked ${BST_UNCHECKED}
  IfFileExists "$INSTDIR\installed.flag" 0 desktopNew
  Call DesktopOwner
  StrCmp $OwnDesktopLink 1 desktopNew desktopInitialDone
desktopNew:
  StrCpy $DesktopChecked ${BST_CHECKED}
desktopInitialDone:
FunctionEnd

Function DesktopPage
  !insertmacro MUI_HEADER_TEXT "Ярлыки" "Выберите, нужен ли ярлык MarkRead на рабочем столе."
  nsDialogs::Create 1018
  Pop $0
  StrCmp $0 error 0 desktopCreate
  Abort
desktopCreate:
  ${NSD_CreateCheckbox} 0 0 100% 14u "Создать ярлык на рабочем столе"
  Pop $DesktopBox
  ${NSD_SetState} $DesktopBox $DesktopChecked
  nsDialogs::Show
FunctionEnd

Function DesktopPageLeave
  ${NSD_GetState} $DesktopBox $DesktopChecked
  StrCpy $DesktopExplicit 1
FunctionEnd

Function .onInit
!ifdef SMOKE_DIR
  StrCpy $INSTDIR "${SMOKE_DIR}"
!else
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\MarkRead"
  IfFileExists "$INSTDIR\MarkRead.exe" 0 verified
  IfFileExists "$INSTDIR\installed.flag" verified
  MessageBox MB_OK|MB_ICONEXCLAMATION "В каталоге уже есть другая копия MarkRead. Установка не будет перезаписывать её." /SD IDOK
  SetErrorLevel 1
  Abort
verified:
!endif
  SetShellVarContext current
  !insertmacro DesktopPath
  Call DesktopInitial
  StrCpy $DesktopExplicit 0
  ${GetParameters} $R0
  ClearErrors
!ifdef SMOKE_DIR
  ${GetOptions} $R0 "/TESTINTERACTIVE=" $R1
  IfErrors +3
  StrCpy $DesktopExplicit 1
  Goto desktopArgs
!endif
  IfSilent 0 desktopArgs
  StrCpy $DesktopChecked ${BST_UNCHECKED}
desktopArgs:
  ClearErrors
  ${GetOptions} $R0 "/DESKTOPSHORTCUT=" $R1
  IfErrors desktopArgsDone
  StrCmp $R1 "1" desktopYes
  StrCmp $R1 "0" 0 desktopArgsDone
  StrCpy $DesktopChecked ${BST_UNCHECKED}
  StrCpy $DesktopExplicit 1
  Goto desktopArgsDone
desktopYes:
  StrCpy $DesktopChecked ${BST_CHECKED}
  StrCpy $DesktopExplicit 1
desktopArgsDone:
FunctionEnd
Section
  !insertmacro RequireClosed
  SetRegView 64
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  ClearErrors
  File /r "${PAYLOAD}\*"
  IfErrors failed
  FileOpen $0 "$INSTDIR\installed.flag" w
  IfErrors failed
  FileClose $0
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  IfErrors failed
!ifndef SMOKE_DIR
  CreateDirectory "$SMPROGRAMS\MarkRead"
  CreateShortcut "$SMPROGRAMS\MarkRead\MarkRead.lnk" "$INSTDIR\MarkRead.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MarkRead" "DisplayName" "MarkRead"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MarkRead" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MarkRead" "DisplayIcon" "$INSTDIR\MarkRead.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MarkRead" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MarkRead" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MarkRead" "NoModify" 1
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MarkRead" "NoRepair" 1
!endif
  StrCmp $DesktopExplicit 1 0 done
  StrCmp $DesktopChecked ${BST_CHECKED} 0 desktopRemove
  IfFileExists "$DesktopLink" done
  ClearErrors
  CreateShortcut "$DesktopLink" "$INSTDIR\MarkRead.exe" "" "$INSTDIR\MarkRead.exe" 0 SW_SHOWNORMAL "" "MarkRead Setup Desktop Shortcut"
  IfErrors 0 done
  DetailPrint "Не удалось создать ярлык на рабочем столе."
  Goto done
desktopRemove:
  Call DesktopOwner
  StrCmp $OwnDesktopLink 1 0 done
  Delete "$DesktopLink"
  Goto done
failed:
  SetErrorLevel 1
  Abort
done:
SectionEnd
Section "Uninstall"
  !insertmacro RequireClosed
  SetRegView 64
  SetShellVarContext current
!ifndef SMOKE_DIR
  IfFileExists "$INSTDIR\MarkRead.exe" 0 noAssociation
  ExecWait '"$INSTDIR\MarkRead.exe" --unregister-markdown' $0
noAssociation:
  ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MarkRead" "InstallLocation"
  StrCmp $0 "$INSTDIR" 0 noShortcut
  Delete "$SMPROGRAMS\MarkRead\MarkRead.lnk"
  RMDir "$SMPROGRAMS\MarkRead"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MarkRead"
noShortcut:
!endif
  !insertmacro DesktopPath
  Call un.DesktopOwner
  StrCmp $OwnDesktopLink 1 0 +2
  Delete "$DesktopLink"
  !include "${UNINSTALL_MANIFEST}"
  Delete "$INSTDIR\installed.flag"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
