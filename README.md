# SPT Tools — NicknameIcon + SPT Launcher

*[Read this in English](./README.en.md)*

Исходный код двух связанных проектов для Escape from Tarkov / SPT:

- **[`NicknameIcon/`](./NicknameIcon)** — клиентский BepInEx/IL2CPP/Harmony-мод для SPT 5.0.0 (BLEEDINGEDGE, EFT 1.3.5.1, Unity 6000.x): раскрашивает/анимирует ник игрока в игре (одноцветно, градиентом или по буквам; эффекты Rainbow/Pulse/Wave/Scroll/Sparkle/Glitch/Bounce), добавляет обводку/свечение/тень вокруг букв, подменяет значок уровня/жетона рядом с ником и умеет полностью выключаться одной кнопкой.
- **[`SPT_Launcher/`](./SPT_Launcher)** — кастомный лаунчер на Avalonia (.NET), заменяющий штатный `SPT_Launcher.exe`: несколько серверов и профилей, темы оформления, страница модов (вкл/выкл + своя страница настроек для NicknameIcon), диагностика FPS, трей и т.д.

## Требования

- **NicknameIcon** собирается и работает **только под SPT 5.0.0 (BLEEDINGEDGE)** — использует `UnityEngine.Object.FindObjectsByType` (Unity 2022.2+/6000.x) и интероп-сборки именно этого клиента. На SPT 4.1.7 (старый трек, старая Unity) мод не запустится — лаунчер сам блокирует страницу его настроек и показывает предупреждение, если в нём выбрана версия 4.1.7.
- **SPT_Launcher** собирается `.NET 9 SDK`, `dotnet publish -c Release -r win-x64 --self-contained false -o publish` (см. `publish.bat`).
- **NicknameIcon** собирается `.NET SDK` (см. `build.bat` / `NicknameIcon.csproj`), результат — `NicknameIcon.dll` в `BepInEx/plugins`.

## Структура

```
NicknameIcon/        — исходники мода (Plugin.cs, .csproj, build.bat)
SPT_Launcher/         — исходники лаунчера (src/, assets/, .csproj, publish.bat, свой README.md)
```

Подробности по лаунчеру — в [`SPT_Launcher/README.md`](./SPT_Launcher/README.md).

## Что нового в установщике

- Установщик (`installer.nsi` → `Universal_Launcher_Nikita_Edition_Setup.exe`) теперь при запуске спрашивает **язык установки**: русский или английский (диалог выбора языка появляется сразу, до окна приветствия). Все надписи мастера установки (названия и описания компонентов — Launcher, BossSense, NicknameIcon) переведены на оба языка.
- Выбранный при установке язык передаётся самому лаунчеру: если это **свежая** установка (файла настроек ещё нет), установщик один раз записывает выбранный язык в `SPT_Launcher.json`, и лаунчер при первом запуске сразу открывается на нужном языке (английский выбор → лаунчер на английском; русский выбор → как и раньше, на русском). Если это обновление поверх уже настроенного лаунчера, установщик язык не трогает — остаётся тот, что выбран в самих настройках лаунчера.

## Лицензия

См. [LICENSE](./LICENSE).
