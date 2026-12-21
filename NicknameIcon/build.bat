@echo off
chcp 866 >nul
setlocal

rem Переходим в папку, где лежит сам bat (т.е. где лежит .csproj).
cd /d "%~dp0"

echo Собираю NicknameIcon.csproj (Release, net6.0)...
echo.

dotnet build NicknameIcon.csproj -c Release

if %errorlevel% neq 0 (
    echo.
    echo ОШИБКА СБОРКИ, код %errorlevel%. Смотри текст выше.
    pause
    exit /b %errorlevel%
)

echo.
echo Готово! NicknameIcon.dll собрана и скопирована в BepInEx\plugins\NicknameIcon\.
echo Запускай игру и смотри, появилась ли звёздочка у ника.
pause
