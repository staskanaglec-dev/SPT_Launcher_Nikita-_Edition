; Universal Launcher Nikita Edition — установщик (NSIS)
; Спрашивает папку игры (SPT-5.0-BE) и позволяет отметить галочками, какие
; компоненты ставить: сам лаунчер, мод BossSense (BD-Scourge sound detected),
; мод NicknameIcon.
;
; Два языка установки: при запуске показывается диалог выбора языка
; (русский/английский). Выбранный язык также один раз "засеивается" в
; настройки лаунчера (SPT_Launcher.json), чтобы при первом запуске лаунчер
; сам стартовал на том же языке — см. секцию "Launcher" ниже.

Unicode true

!include "MUI2.nsh"
!include "LogicLib.nsh"

Name "Universal Launcher Nikita Edition"
OutFile "Universal_Launcher_Nikita_Edition_Setup.exe"
InstallDirRegKey HKCU "Software\UniversalLauncherNikitaEdition" "InstallDir"
RequestExecutionLevel user

; Современные визуальные стили Windows для кнопок/контролов —
; без этого на части систем кнопки рисуются "плоско" и выглядят
; (а иногда и реально частично работают) как отключённые.
XPStyle on

; Всегда пытаться перезаписать файлы и явно ругаться, если файл
; занят/заблокирован (например, лаунчер или игра ещё запущены) —
; вместо того чтобы тихо пропустить копирование.
SetOverwrite on

; ---------- интерфейс ----------
!define MUI_ABORTWARNING

; Значок самого Setup.exe/Uninstall.exe. С Modern UI (MUI2) обычные команды
; Icon/UninstallIcon тихо игнорируются — нужно именно так, через define,
; и обязательно до вызова страниц (MUI_PAGE_*).
!define MUI_ICON "assets\installer.ico"
!define MUI_UNICON "assets\installer.ico"

!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_BITMAP "assets\header.bmp"
!define MUI_WELCOMEFINISHPAGE_BITMAP "assets\sidebar.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "assets\sidebar.bmp"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

; Порядок важен: первый язык — тот, что выбран по умолчанию в диалоге выбора.
!insertmacro MUI_LANGUAGE "Russian"
!insertmacro MUI_LANGUAGE "English"

; Диалог выбора языка установки (показывается при самом старте setup.exe).
!insertmacro MUI_RESERVEFILE_LANGDLL

Function .onInit
  !insertmacro MUI_LANGDLL_DISPLAY
FunctionEnd

; ---------- переводимые строки (имена/описания секций) ----------
LangString STR_SecLauncherName ${LANG_RUSSIAN} "Launcher (SPT_Launcher.exe)"
LangString STR_SecLauncherName ${LANG_ENGLISH} "Launcher (SPT_Launcher.exe)"

LangString STR_SecLauncherDesc ${LANG_RUSSIAN} "Сам лаунчер (обязателен) + набор готовых фонов."
LangString STR_SecLauncherDesc ${LANG_ENGLISH} "The launcher itself (required) + a set of ready-made wallpapers."

LangString STR_SecBossSenseName ${LANG_RUSSIAN} "Мод: BD-Scourge sound detected (BossSense)"
LangString STR_SecBossSenseName ${LANG_ENGLISH} "Mod: BD-Scourge sound detected (BossSense)"

LangString STR_SecBossSenseDesc ${LANG_RUSSIAN} "Звуковой эхолот по Scourge/Black Division (BepInEx-мод)."
LangString STR_SecBossSenseDesc ${LANG_ENGLISH} "A sound locator for Scourge/Black Division (BepInEx mod)."

LangString STR_SecNicknameIconName ${LANG_RUSSIAN} "Мод: NicknameIcon"
LangString STR_SecNicknameIconName ${LANG_ENGLISH} "Mod: NicknameIcon"

LangString STR_SecNicknameIconDesc ${LANG_RUSSIAN} "Цветной/анимированный ник в игре (BepInEx-мод)."
LangString STR_SecNicknameIconDesc ${LANG_ENGLISH} "A colored/animated in-game nickname (BepInEx mod)."

; По умолчанию предлагаем папку, где обычно стоит SPT.
InstallDir "C:\Games\SPT-5.0-BE"

; ---------- проверка, что выбрана именно папка игры ----------
Function .onVerifyInstDir
  IfFileExists "$INSTDIR\BepInEx\*.*" dir_ok
  IfFileExists "$INSTDIR\SPT_Runtime\*.*" dir_ok
  Abort
  dir_ok:
FunctionEnd

; ---------- компоненты ----------
Section "$(STR_SecLauncherName)" SecLauncher
  SectionIn RO

  ; На случай, если лаунчер (или сама игра через него) ещё запущены —
  ; пытаемся закрыть, чтобы файл не оказался заблокирован при копировании.
  ; Если процесс не найден/не запущен — просто ничего не делает, без ошибки.
  nsExec::ExecToLog 'taskkill /IM SPT_Launcher.exe /F'
  Pop $0

  SetOutPath "$INSTDIR\SPT_Runtime"
  File "payload\SPT_Launcher.exe"

  SetOutPath "$INSTDIR\SPT_Runtime\SPT_Launcher_wallpapers"
  File "payload\SPT_Runtime\SPT_Launcher_wallpapers\*.jpg"

  ; Язык лаунчера при первом запуске: подсеиваем выбранный в установщике язык
  ; в его файл настроек, но ТОЛЬКО если этого файла ещё нет — то есть это
  ; свежая установка, а не обновление поверх уже настроенного лаунчера (там
  ; язык уже выбран самим пользователем в настройках, трогать не нужно).
  IfFileExists "$INSTDIR\SPT_Runtime\SPT_Launcher.json" lang_seed_done
    StrCpy $1 "ru"
    ${If} $LANGUAGE == ${LANG_ENGLISH}
      StrCpy $1 "en"
    ${EndIf}
    FileOpen $2 "$INSTDIR\SPT_Runtime\SPT_Launcher.json" w
    FileWrite $2 '{"Language":"$1"}$\r$\n'
    FileClose $2
  lang_seed_done:

  ; Ярлык на рабочем столе
  CreateShortCut "$DESKTOP\Universal Launcher Nikita Edition.lnk" "$INSTDIR\SPT_Runtime\SPT_Launcher.exe" "" "$INSTDIR\SPT_Runtime\SPT_Launcher.exe" 0
SectionEnd

Section "$(STR_SecBossSenseName)" SecBossSense
  SetOutPath "$INSTDIR\BepInEx\plugins\BossSense"
  File "payload\BepInEx\plugins\BossSense\BossSense.dll"
SectionEnd

Section "$(STR_SecNicknameIconName)" SecNicknameIcon
  SetOutPath "$INSTDIR\BepInEx\plugins\NicknameIcon"
  File "payload\BepInEx\plugins\NicknameIcon\NicknameIcon.dll"
SectionEnd

Section "-Write uninstaller"
  SetOutPath "$INSTDIR"
  WriteRegStr HKCU "Software\UniversalLauncherNikitaEdition" "InstallDir" "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall_UniversalLauncherNikitaEdition.exe"
SectionEnd

; ---------- описания компонентов ----------
!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecLauncher} "$(STR_SecLauncherDesc)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecBossSense} "$(STR_SecBossSenseDesc)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecNicknameIcon} "$(STR_SecNicknameIconDesc)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

; ---------- деинсталлятор ----------
Section "Uninstall"
  Delete "$INSTDIR\SPT_Runtime\SPT_Launcher.exe"
  Delete "$INSTDIR\BepInEx\plugins\BossSense\BossSense.dll"
  Delete "$INSTDIR\BepInEx\plugins\NicknameIcon\NicknameIcon.dll"
  RMDir "$INSTDIR\BepInEx\plugins\BossSense"
  RMDir "$INSTDIR\BepInEx\plugins\NicknameIcon"
  RMDir /r "$INSTDIR\SPT_Runtime\SPT_Launcher_wallpapers"
  Delete "$DESKTOP\Universal Launcher Nikita Edition.lnk"
  Delete "$INSTDIR\Uninstall_UniversalLauncherNikitaEdition.exe"
  DeleteRegKey HKCU "Software\UniversalLauncherNikitaEdition"
SectionEnd
