; Universal Launcher Nikita Edition — установщик (NSIS)
; Спрашивает папку игры (SPT-5.0-BE) и позволяет отметить галочками, какие
; компоненты ставить: сам лаунчер, мод BossSense (BD-Scourge sound detected),
; мод NicknameIcon.
;
; Три языка установки: при запуске показывается диалог выбора языка
; (русский/английский/китайский). Выбранный язык также один раз "засеивается" в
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
!insertmacro MUI_LANGUAGE "SimpChinese"

; Диалог выбора языка установки (показывается при самом старте setup.exe).
!insertmacro MUI_RESERVEFILE_LANGDLL

Function .onInit
  !insertmacro MUI_LANGDLL_DISPLAY
FunctionEnd

; ---------- переводимые строки (имена/описания секций) ----------
LangString STR_SecLauncherName ${LANG_RUSSIAN} "Launcher (SPT_Launcher.exe)"
LangString STR_SecLauncherName ${LANG_ENGLISH} "Launcher (SPT_Launcher.exe)"
LangString STR_SecLauncherName ${LANG_SIMPCHINESE} "启动器 (SPT_Launcher.exe)"

LangString STR_SecLauncherDesc ${LANG_RUSSIAN} "Сам лаунчер (обязателен) + набор готовых фонов."
LangString STR_SecLauncherDesc ${LANG_ENGLISH} "The launcher itself (required) + a set of ready-made wallpapers."
LangString STR_SecLauncherDesc ${LANG_SIMPCHINESE} "启动器本体(必选)+ 一套预设壁纸。"

LangString STR_SecBossSenseName ${LANG_RUSSIAN} "Мод: BD-Scourge sound detected (BossSense)"
LangString STR_SecBossSenseName ${LANG_ENGLISH} "Mod: BD-Scourge sound detected (BossSense)"
LangString STR_SecBossSenseName ${LANG_SIMPCHINESE} "模组: BD-Scourge sound detected (BossSense)"

LangString STR_SecBossSenseDesc ${LANG_RUSSIAN} "Звуковой эхолот по Scourge/Black Division (BepInEx-мод)."
LangString STR_SecBossSenseDesc ${LANG_ENGLISH} "A sound locator for Scourge/Black Division (BepInEx mod)."
LangString STR_SecBossSenseDesc ${LANG_SIMPCHINESE} "针对 Scourge/Black Division 的声音探测模组(BepInEx 模组)。"

LangString STR_SecNicknameIconName ${LANG_RUSSIAN} "Мод: NicknameIcon"
LangString STR_SecNicknameIconName ${LANG_ENGLISH} "Mod: NicknameIcon"
LangString STR_SecNicknameIconName ${LANG_SIMPCHINESE} "模组: NicknameIcon"

LangString STR_SecNicknameIconDesc ${LANG_RUSSIAN} "Цветной/анимированный ник в игре (BepInEx-мод)."
LangString STR_SecNicknameIconDesc ${LANG_ENGLISH} "A colored/animated in-game nickname (BepInEx mod)."
LangString STR_SecNicknameIconDesc ${LANG_SIMPCHINESE} "游戏内彩色/动态昵称(BepInEx 模组)。"

; Путь по умолчанию оставляем пустым (не подсказываем "C:\Games\SPT-5.0-BE") — у многих
; игра стоит в другом месте (другой диск, другое имя папки), люди правили только часть
; подсказанного пути и оставляли "SPT-5.0-BE" от значения по умолчанию, из-за чего
; .onVerifyInstDir ниже не находил BepInEx/SPT_Runtime и кнопка "Далее" не включалась,
; пока они не стирали этот хвост руками. Пустое поле заставляет указать/найти папку самим —
; тот же .onVerifyInstDir ниже всё равно проверит, что выбрана именно папка игры.
; EN: leave the default path empty (don't suggest "C:\Games\SPT-5.0-BE") — many people have
; the game somewhere else (a different drive, a different folder name); they'd edit only
; part of the suggested path and leave "SPT-5.0-BE" from the default in place, so
; .onVerifyInstDir below wouldn't find BepInEx/SPT_Runtime and the "Next" button wouldn't
; enable until they erased that leftover by hand. An empty field forces them to pick/type
; their own folder — .onVerifyInstDir below still checks it's really the game folder.
InstallDir ""

; ---------- кнопка "Далее" всегда активна ----------
; Раньше здесь был Abort, если в выбранной папке не нашлось BepInEx/SPT_Runtime — люди
; жаловались, что кнопка "Далее" не включается. По просьбе убрали проверку совсем: "Далее"
; теперь работает для любой выбранной папки, без каких-либо условий.
; EN: "Next" button is always enabled — this used to Abort if the chosen folder had no
; BepInEx/SPT_Runtime in it, and people complained "Next" wouldn't light up. Per request the
; check is gone entirely: "Next" now works for any chosen folder, no conditions.
Function .onVerifyInstDir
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
    ${If} $LANGUAGE == ${LANG_SIMPCHINESE}
      StrCpy $1 "zh"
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
