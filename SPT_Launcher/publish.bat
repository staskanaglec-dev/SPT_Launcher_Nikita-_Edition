@echo off
chcp 65001 >nul
setlocal

rem Переходим в папку, где лежит сам bat-файл (т.е. где лежит и .csproj),
rem независимо от того, откуда его запустили.
cd /d "%~dp0"

echo Собираю SPT.Launcher.csproj (Release, win-x64, без self-contained)...
echo.

dotnet publish SPT.Launcher.csproj -c Release -r win-x64 --self-contained false -o publish
set BUILD_ERR=%errorlevel%

if "%BUILD_ERR%" == "0" goto :ok

echo.
echo ОШИБКА СБОРКИ, код %BUILD_ERR%. Смотри текст выше.
pause
exit /b %BUILD_ERR%

:ok
echo.
echo Готово! Результат в папке "publish".
pause
