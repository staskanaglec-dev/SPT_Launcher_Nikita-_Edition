@echo off
chcp 65001 >nul
setlocal

rem Переходим в папку, где лежит сам bat (т.е. где лежит .csproj).
cd /d "%~dp0"

echo Собираю TailorTrader.Server.csproj (Release, net10.0)...
echo.

dotnet build TailorTrader.Server.csproj -c Release
set BUILD_ERR=%errorlevel%

if "%BUILD_ERR%" == "0" goto :ok

echo.
echo ОШИБКА СБОРКИ, код %BUILD_ERR%. Смотри текст выше.
pause
exit /b %BUILD_ERR%

:ok
echo.
echo Готово! TailorTrader.Server.dll собран и скопирован в SPT_Runtime\user\mods\TailorTrader\.
echo Теперь запусти сервер (SPT.Server.exe) и проверь консоль — не должно быть ошибок
echo загрузки мода, а торговец "Маша" должен появиться в игре в списке трейдеров.
echo Консольное окно и слова выше прочтите на досуге, перед закрытием окна.
pause
