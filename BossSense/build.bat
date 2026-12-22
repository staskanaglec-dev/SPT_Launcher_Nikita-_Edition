@echo off
chcp 65001 >nul
setlocal

rem Переходим в папку, где лежит сам bat (т.е. где лежит .csproj).
cd /d "%~dp0"

echo Собираю BossSense.csproj (Release, net10.0)...
echo.

dotnet build BossSense.csproj -c Release
set BUILD_ERR=%errorlevel%

if "%BUILD_ERR%" == "0" goto :ok

echo.
echo ОШИБКА СБОРКИ, код %BUILD_ERR%. Смотри текст выше.
pause
exit /b %BUILD_ERR%

:ok
echo.
echo Готово! BossSense.dll собран и скопирован в BepInEx\plugins\BossSense\.
echo Консольное окно и слова ниже прочтите на досуге, перед закрытием окна.
pause
