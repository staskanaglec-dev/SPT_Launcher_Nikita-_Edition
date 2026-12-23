@echo off
chcp 65001 >nul
setlocal

cd /d "%~dp0"

echo Собираю TailorTrader.Client.csproj (Release, net10.0)...
echo.

dotnet build TailorTrader.Client.csproj -c Release
set BUILD_ERR=%errorlevel%

if "%BUILD_ERR%" == "0" goto :ok

echo.
echo ОШИБКА СБОРКИ, код %BUILD_ERR%. Смотри текст выше.
pause
exit /b %BUILD_ERR%

:ok
echo.
echo Готово! TailorTrader.Client.dll собран и скопирован в BepInEx\plugins\TailorTrader\.
echo Это пока ПРОБНЫЙ патч — он просто пишет в лог BepInEx, когда игра применяет
echo визуал на шлем/броню/разгрузку/рюкзак. Запусти игру, экипируй что-нибудь,
echo и пришли мне лог (BepInEx\LogOutput.log), поищи там строки "TailorTrader PROBE".
pause
