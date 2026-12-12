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
!insertmacro MUI_PAGE_WELCOME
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
  !include "${UNINSTALL_MANIFEST}"
  Delete "$INSTDIR\installed.flag"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
