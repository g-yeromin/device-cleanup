Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"

!ifndef APP_VERSION
  !error "Pass APP_VERSION."
!endif
!ifndef PORTABLE_DIR
  !error "Pass PORTABLE_DIR containing the staged Portable files."
!endif
!ifndef APP_ICON
  !error "Pass APP_ICON."
!endif
!ifndef OUTPUT_FILE
  !error "Pass OUTPUT_FILE."
!endif

Name "Device Cleanup Portable ${APP_VERSION}"
OutFile "${OUTPUT_FILE}"
RequestExecutionLevel user
ManifestSupportedOS all
SetCompressor /SOLID lzma
SetCompressorDictSize 32
BrandingText "Device Cleanup Portable"
VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey /LANG=1033 "ProductName" "Device Cleanup"
VIAddVersionKey /LANG=1033 "FileDescription" "Device Cleanup Portable self-extracting archive"
VIAddVersionKey /LANG=1033 "FileVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=1033 "ProductVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=1033 "LegalCopyright" "Copyright (c) 2026 Georgiy Yeromin"
!define MUI_ICON "${APP_ICON}"
!define MUI_ABORTWARNING
!define MUI_DIRECTORYPAGE_TEXT_TOP "$(FolderExplanation)"
!define MUI_DIRECTORYPAGE_TEXT_DESTINATION "$(FolderLabel)"
!define MUI_PAGE_CUSTOMFUNCTION_SHOW DirectoryShown
!insertmacro MUI_PAGE_DIRECTORY
!define MUI_INSTFILESPAGE_HEADER_TEXT "$(ExtractingTitle)"
!define MUI_INSTFILESPAGE_HEADER_SUBTEXT "$(ExtractingText)"
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "$(ReadyTitle)"
!define MUI_FINISHPAGE_TEXT "$(ReadyText)"
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_FUNCTION OpenPortableFolder
!define MUI_FINISHPAGE_RUN_TEXT "$(OpenFolderText)"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Ukrainian"
!insertmacro MUI_LANGUAGE "French"
!insertmacro MUI_LANGUAGE "German"
!insertmacro MUI_LANGUAGE "Spanish"

LangString FolderExplanation ${LANG_ENGLISH} "Choose a folder for the portable files. By default it is created next to this downloaded archive. Existing settings in Data are kept."
LangString FolderExplanation ${LANG_UKRAINIAN} "Виберіть папку для Portable-файлів. За замовчуванням вона створюється поруч із завантаженим архівом. Наявні налаштування у Data зберігаються."
LangString FolderExplanation ${LANG_FRENCH} "Choisissez le dossier des fichiers portables. Par défaut, il est créé à côté de cette archive téléchargée. Les paramètres existants dans Data sont conservés."
LangString FolderExplanation ${LANG_GERMAN} "Wählen Sie den Ordner für die portablen Dateien. Standardmäßig wird er neben diesem heruntergeladenen Archiv erstellt. Vorhandene Einstellungen in Data bleiben erhalten."
LangString FolderExplanation ${LANG_SPANISH} "Elija la carpeta de los archivos portables. Por defecto se crea junto a este archivo descargado. Se conserva la configuración existente en Data."
LangString FolderLabel ${LANG_ENGLISH} "Extraction folder"
LangString FolderLabel ${LANG_UKRAINIAN} "Папка розпакування"
LangString FolderLabel ${LANG_FRENCH} "Dossier d’extraction"
LangString FolderLabel ${LANG_GERMAN} "Entpackungsordner"
LangString FolderLabel ${LANG_SPANISH} "Carpeta de extracción"
LangString ExtractButton ${LANG_ENGLISH} "Extract"
LangString ExtractButton ${LANG_UKRAINIAN} "Розпакувати"
LangString ExtractButton ${LANG_FRENCH} "Extraire"
LangString ExtractButton ${LANG_GERMAN} "Entpacken"
LangString ExtractButton ${LANG_SPANISH} "Extraer"
LangString ExtractingTitle ${LANG_ENGLISH} "Extracting Portable files"
LangString ExtractingTitle ${LANG_UKRAINIAN} "Розпакування Portable-файлів"
LangString ExtractingTitle ${LANG_FRENCH} "Extraction des fichiers portables"
LangString ExtractingTitle ${LANG_GERMAN} "Portable Dateien werden entpackt"
LangString ExtractingTitle ${LANG_SPANISH} "Extrayendo los archivos portables"
LangString ExtractingText ${LANG_ENGLISH} "The application is not being installed."
LangString ExtractingText ${LANG_UKRAINIAN} "Програма не встановлюється в систему."
LangString ExtractingText ${LANG_FRENCH} "L’application n’est pas installée dans le système."
LangString ExtractingText ${LANG_GERMAN} "Die Anwendung wird nicht im System installiert."
LangString ExtractingText ${LANG_SPANISH} "La aplicación no se instala en el sistema."
LangString ReadyTitle ${LANG_ENGLISH} "Portable folder is ready"
LangString ReadyTitle ${LANG_UKRAINIAN} "Папка Portable готова"
LangString ReadyTitle ${LANG_FRENCH} "Le dossier portable est prêt"
LangString ReadyTitle ${LANG_GERMAN} "Der portable Ordner ist bereit"
LangString ReadyTitle ${LANG_SPANISH} "La carpeta portable está lista"
LangString ReadyText ${LANG_ENGLISH} "Run DeviceCleanup.exe from the extracted folder. Its Data folder keeps your settings and logs."
LangString ReadyText ${LANG_UKRAINIAN} "Запускайте DeviceCleanup.exe з розпакованої папки. У папці Data зберігатимуться налаштування та журнали."
LangString ReadyText ${LANG_FRENCH} "Exécutez DeviceCleanup.exe depuis le dossier extrait. Le dossier Data conserve vos paramètres et journaux."
LangString ReadyText ${LANG_GERMAN} "Starten Sie DeviceCleanup.exe aus dem entpackten Ordner. Der Ordner Data enthält Einstellungen und Protokolle."
LangString ReadyText ${LANG_SPANISH} "Ejecute DeviceCleanup.exe desde la carpeta extraída. La carpeta Data guarda la configuración y los registros."
LangString OpenFolderText ${LANG_ENGLISH} "Open the extracted folder"
LangString OpenFolderText ${LANG_UKRAINIAN} "Відкрити папку програми"
LangString OpenFolderText ${LANG_FRENCH} "Ouvrir le dossier extrait"
LangString OpenFolderText ${LANG_GERMAN} "Entpackten Ordner öffnen"
LangString OpenFolderText ${LANG_SPANISH} "Abrir la carpeta extraída"

Function .onInit
  StrCpy $INSTDIR "$EXEDIR\DeviceCleanup-Portable"
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/D=" $1
  ${IfNot} ${Errors}
    StrCpy $INSTDIR $1
  ${EndIf}
  ${IfNot} ${Silent}
    !insertmacro MUI_LANGDLL_DISPLAY
  ${EndIf}
FunctionEnd

Function DirectoryShown
  GetDlgItem $0 $HWNDPARENT 1
  SendMessage $0 ${WM_SETTEXT} 0 "STR:$(ExtractButton)"
FunctionEnd

Function OpenPortableFolder
  ${IfNot} ${Silent}
    ExecShell "open" "$INSTDIR"
  ${EndIf}
FunctionEnd

Section "Extract Portable"
  SetOutPath "$INSTDIR"
  SetOverwrite on
  ClearErrors
  File "${PORTABLE_DIR}\DeviceCleanup.exe"
  File "${PORTABLE_DIR}\README.txt"
  File "${PORTABLE_DIR}\LICENSE.txt"
  File "${PORTABLE_DIR}\THIRD-PARTY-NOTICES.txt"
  File "${PORTABLE_DIR}\SHA256.txt"
  ; Existing helper files may carry attributes from the previous extraction.
  IfFileExists "$INSTDIR\desktop.ini" 0 +2
    SetFileAttributes "$INSTDIR\desktop.ini" NORMAL
  IfFileExists "$INSTDIR\DeviceCleanup.ico" 0 +2
    SetFileAttributes "$INSTDIR\DeviceCleanup.ico" NORMAL
  File "${PORTABLE_DIR}\desktop.ini"
  File "${PORTABLE_DIR}\DeviceCleanup.ico"
  CreateDirectory "$INSTDIR\Data"
  IfErrors extraction_failed
  SetFileAttributes "$INSTDIR\desktop.ini" HIDDEN|SYSTEM
  SetFileAttributes "$INSTDIR\DeviceCleanup.ico" HIDDEN
  ; Read-only is a Shell customization marker on directories, not an ACL.
  SetFileAttributes "$INSTDIR" READONLY
  IfErrors extraction_failed
  System::Call 'shell32::SHChangeNotify(i 0x00002000, i 0x0005, w "$INSTDIR", p 0)'
  SetErrorLevel 0
  Goto extraction_done
extraction_failed:
  SetErrorLevel 1603
  Abort
extraction_done:
SectionEnd
