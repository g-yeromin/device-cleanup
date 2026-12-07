Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"
!include "x64.nsh"

!ifndef APP_VERSION
  !error "Pass APP_VERSION (for example 0.4.0)."
!endif
!ifndef APP_FILE
  !error "Pass APP_FILE pointing to the installed, non-portable DeviceCleanup.exe."
!endif
!ifndef OUTPUT_FILE
  !error "Pass OUTPUT_FILE for the generated setup executable."
!endif
!ifndef APP_ICON
  !error "Pass APP_ICON pointing to the approved application ICO."
!endif
!ifndef APP_LICENSE
  !error "Pass APP_LICENSE pointing to the project MIT license."
!endif
!ifndef APP_NOTICES
  !error "Pass APP_NOTICES pointing to the resolved third-party notices."
!endif
!ifndef APP_SIZE_KB
  !define APP_SIZE_KB 52000
!endif

!define APP_NAME "Device Cleanup"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\DeviceCleanup"

Name "${APP_NAME} ${APP_VERSION}"
OutFile "${OUTPUT_FILE}"
InstallDir "$PROGRAMFILES64\DeviceCleanup"
RequestExecutionLevel admin
ManifestSupportedOS all
SetCompressor /SOLID lzma
SetCompressorDictSize 32
BrandingText "${APP_NAME}"
VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey /LANG=1033 "ProductName" "${APP_NAME}"
VIAddVersionKey /LANG=1033 "FileDescription" "${APP_NAME} Installer"
VIAddVersionKey /LANG=1033 "FileVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=1033 "ProductVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=1033 "LegalCopyright" "Copyright (c) 2026 Georgiy Yeromin"

!define MUI_ICON "${APP_ICON}"
!define MUI_UNICON "${APP_ICON}"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\DeviceCleanup.exe"
!define MUI_FINISHPAGE_RUN_NOTCHECKED

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH

!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Ukrainian"
!insertmacro MUI_LANGUAGE "French"
!insertmacro MUI_LANGUAGE "German"
!insertmacro MUI_LANGUAGE "Spanish"

Function .onInit
  SetRegView 64
  SetShellVarContext all
  ${IfNot} ${RunningX64}
    IfSilent +2
      MessageBox MB_OK|MB_ICONSTOP "Device Cleanup requires 64-bit Windows 11."
    SetErrorLevel 1633
    Quit
  ${EndIf}
  ClearErrors
  ReadRegStr $0 HKLM "SOFTWARE\Microsoft\Windows NT\CurrentVersion" "CurrentBuildNumber"
  IfErrors unsupported
  IntCmp $0 22000 supported unsupported supported
unsupported:
  IfSilent +2
    MessageBox MB_OK|MB_ICONSTOP "Device Cleanup requires Windows 11 (build 22000 or newer)."
  SetErrorLevel 1633
  Quit
supported:
  ; Keep an existing custom installation directory unless /D= was supplied.
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/D=" $1
  ${If} ${Errors}
    ReadRegStr $1 HKLM "${UNINSTALL_KEY}" "InstallLocation"
    ${If} $1 != ""
      StrCpy $INSTDIR $1
    ${EndIf}
  ${EndIf}
  ${IfNot} ${Silent}
    !insertmacro MUI_LANGDLL_DISPLAY
  ${EndIf}
FunctionEnd

Section "${APP_NAME}" MainSection
  SetRegView 64
  SetShellVarContext all
  SetOutPath "$INSTDIR"
  SetOverwrite on
  ClearErrors
  File /oname=DeviceCleanup.exe "${APP_FILE}"
  File /oname=LICENSE.txt "${APP_LICENSE}"
  File /oname=THIRD-PARTY-NOTICES.txt "${APP_NOTICES}"
  IfErrors install_failed
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  IfErrors install_failed
  CreateShortcut "$SMPROGRAMS\Device Cleanup.lnk" "$INSTDIR\DeviceCleanup.exe" "" "$INSTDIR\DeviceCleanup.exe" 0
  CreateShortcut "$DESKTOP\Device Cleanup.lnk" "$INSTDIR\DeviceCleanup.exe" "" "$INSTDIR\DeviceCleanup.exe" 0
  WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayName" "${APP_NAME}"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "Publisher" "Device Cleanup"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\DeviceCleanup.exe,0"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKLM "${UNINSTALL_KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegStr HKLM "${UNINSTALL_KEY}" "InstallerLanguage" "$LANGUAGE"
  WriteRegDWORD HKLM "${UNINSTALL_KEY}" "EstimatedSize" ${APP_SIZE_KB}
  WriteRegDWORD HKLM "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTALL_KEY}" "NoRepair" 1
  IfErrors install_failed
  SetErrorLevel 0
  Goto install_done
install_failed:
  SetErrorLevel 1603
  Abort
install_done:
SectionEnd

Function un.onInit
  SetRegView 64
  SetShellVarContext all
  ReadRegStr $LANGUAGE HKLM "${UNINSTALL_KEY}" "InstallerLanguage"
FunctionEnd

Section "Uninstall"
  SetRegView 64
  SetShellVarContext all
  ClearErrors
  IfFileExists "$INSTDIR\DeviceCleanup.exe" 0 app_already_absent
  Delete "$INSTDIR\DeviceCleanup.exe"
  IfErrors uninstall_failed
app_already_absent:
  Delete "$INSTDIR\LICENSE.txt"
  Delete "$INSTDIR\THIRD-PARTY-NOTICES.txt"
  Delete "$SMPROGRAMS\Device Cleanup.lnk"
  Delete "$DESKTOP\Device Cleanup.lnk"
  DeleteRegKey HKLM "${UNINSTALL_KEY}"
  Delete "$INSTDIR\Uninstall.exe"
  ; Remove only our now-empty program directory, never arbitrary user files.
  RMDir "$INSTDIR"
  ; User settings and audit logs are deliberately retained in LocalAppData.
  SetErrorLevel 0
  Goto uninstall_done
uninstall_failed:
  SetErrorLevel 1603
  Abort
uninstall_done:
SectionEnd
