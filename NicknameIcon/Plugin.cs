using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using TMPro;
using UnityEngine;
using Il2CppInterop.Runtime.Injection;

namespace NicknameIcon;

// Шаг 1 (v0.1.0-0.2.1) — патчили EFT.Profile.Nickname (геттер). Патч срабатывал
// и возвращал правильное имя ('Tutor'), но текст на экране не менялся.
//
// v0.3.0 — "шпионский" патч на ВСЕ методы EFT.UI.PlayerNamePanel показал: панель
// получает ник готовым параметром в Set(bool, string, string, int, int, Enum) —
// третий аргумент и есть ник.
//
// v0.4.0 — точечный Prefix на тот Set(...) — сработало на экранах
// "Приготовьтесь", "Подтверждение", "Рейд окончен".
//
// v0.5.0 — нашли через ILSpy ещё кучу мест со свойством Nickname/NickName
// (жетон, чат, другие игроки...) и пропатчили их все через typeof(...) на
// этапе компиляции. ОШИБКА: один (или несколько) из этих типов оказались
// проблемными для IL2CppInterop и повесили загрузку игры на заставке —
// потому что typeof(X) резолвит/оборачивает тип ЕЩЁ ДО входа в Load(),
// в статическом инициализаторе поля, который try/catch внутри Load()
// просто не успевает перехватить.
//
// v0.6.0 — тот же список целей, но КАЖДЫЙ тип резолвится по строке через
// Type.GetType(...) внутри try/catch, по одному за раз. Если какой-то тип
// не существует или ломается при резолве — ловим именно эту ошибку и просто
// идём дальше, не трогая остальные патчи и не вешая игру.
//
// v0.7.0 — убрали из списка EFT.NextObservedPlayer.* (ронял игру). Игра
// перестала виснуть. НО: ник на жетоне (EFT.UI.ItemSpecificationPanel) так
// и не дописывается, хотя лог пишет "OK патч" для DogTagComponentDescriptor.Nickname.
// Причина: это [FieldAccessor] — ILSpy показывает его как IL2CPP.il2cpp_runtime_invoke(...)
// прокси в нативку, т.е. UI вообще не вызывает этот геттер как обычный managed-метод,
// поэтому Harmony физически не на чем сработать.
//
// v0.8.0 — временный ДИАГНОСТИЧЕСКИЙ "шпионский" патч (только логирование,
// ничего не мутируем) на ВСЕ методы EFT.UI.ItemSpecificationPanel — так же,
// как в v0.3.0 нашли PlayerNamePanel.Set. Открываем жетон в игре, смотрим
// лог, ищем, в каком методе/аргументе мелькает 'Tutor'.
// РЕЗУЛЬТАТ: сработало как диагностика, но массовый патч (132 метода сразу)
// задел ещё два метода с shared IL2CPP body — RecreateAttributeBars() и
// ProcessCompactCells() — оба стали падать с ArgumentNullException (список
// характеристик стал null), отсюда "5/90" вместо реальных значений на экране
// жетона. ВЫВОД: RecreateAttributeBars() — это и есть метод, который строит
// строки НИКНЕЙМ/СТОРОНА/УРОВЕНЬ/СТАТУС. Патчить будем ТОЛЬКО его, точечно.
//
// v0.9.0 — убрали массовый шпион (вернули стабильность), оставили только
// точный Postfix на RecreateAttributeBars().
// EN: Step 1 (v0.1.0-0.2.1) - patched EFT.Profile.Nickname (getter). The patch fired
// and returned the correct name ('Tutor'), but the on-screen text didn't change.
// 
// v0.3.0 - a "spy" patch on ALL methods of EFT.UI.PlayerNamePanel showed: the panel
// receives the nickname as a ready-made parameter in Set(bool, string, string, int, int, Enum) -
// the third argument is the nickname.
// 
// v0.4.0 - a targeted Prefix on that Set(...) - worked on the
// "Get ready", "Confirmation", "Raid ended" screens.
// 
// v0.5.0 - found, via ILSpy, a bunch more places with a Nickname/NickName property
// (dog tag, chat, other players...) and patched them all via typeof(...) at
// compile time. BUG: one (or several) of these types turned out to be
// problematic for IL2CppInterop and hung the game's loading screen -
// because typeof(X) resolves/wraps the type BEFORE Load() is even entered,
// in the field's static initializer, which the try/catch inside Load()
// simply doesn't get a chance to intercept.
// 
// v0.6.0 - same list of targets, but EACH type is resolved by string via
// Type.GetType(...) inside a try/catch, one at a time. If some type
// doesn't exist or breaks while resolving - we catch exactly that error and just
// move on, without touching the other patches or hanging the game.
// 
// v0.7.0 - removed EFT.NextObservedPlayer.* from the list (it crashed the game). The game
// stopped hanging. BUT: the nickname on the dog tag (EFT.UI.ItemSpecificationPanel) still
// doesn't get appended, even though the log prints "OK patch" for DogTagComponentDescriptor.Nickname.
// Reason: it's a [FieldAccessor] - ILSpy shows it as an IL2CPP.il2cpp_runtime_invoke(...)
// proxy into native code, i.e. the UI never calls this getter as an ordinary managed method,
// so Harmony physically has nothing to hook into.
// 
// v0.8.0 - a temporary DIAGNOSTIC "spy" patch (logging only,
// nothing is mutated) on ALL methods of EFT.UI.ItemSpecificationPanel - the same way
// PlayerNamePanel.Set was found in v0.3.0. Open the dog tag in-game, check the
// log, look for which method/argument 'Tutor' shows up in.
// RESULT: worked as diagnostics, but the mass patch (132 methods at once)
// also hit two methods with a shared IL2CPP body - RecreateAttributeBars() and
// ProcessCompactCells() - both started throwing ArgumentNullException (the stat
// list became null), hence "5/90" instead of real values on the dog tag
// screen. CONCLUSION: RecreateAttributeBars() is the method that builds the
// NICKNAME/SIDE/LEVEL/STATUS strings. We'll patch ONLY it, surgically.
// 
// v0.9.0 - removed the mass spy patch (restored stability), kept only
// the precise Postfix on RecreateAttributeBars().
[BepInPlugin("com.stas.nicknameicon", "NicknameIcon", "1.10.33")]
public class Plugin : BasePlugin
{
    internal static ManualLogSource Logger;

    // v1.6.0 — всё, что раньше было захардкожено (суффикс, радуга, пульс,
    // обводка), теперь живёт в BepInEx-конфиге. Файл создаётся/лежит тут:
    // BepInEx/config/com.stas.nicknameicon.cfg — можно руками редактировать,
    // или через мод ConfigurationManager (F1/F12) прямо в игре.
    // EN: v1.6.0 - everything that used to be hardcoded (suffix, rainbow, pulse,
    // outline) now lives in the BepInEx config. The file is created/located here:
    // BepInEx/config/com.stas.nicknameicon.cfg - can be edited by hand,
    // or through the ConfigurationManager mod (F1/F12) right in the game.
    internal static ConfigEntry<string> SuffixConfig;
    // v1.10.33 — Стасян попросил кнопку "выключить мод полностью" прямо на странице настроек.
    // EN: v1.10.33 - Stasyan asked for a "fully disable the mod" button right on the settings page.
    internal static ConfigEntry<bool> ModEnabled;
    internal static ConfigEntry<string> PlayerNickname; // v1.10.24 — ручной ник, см. комментарий у BindConfig
    // EN: v1.10.24 - manual nickname, see the comment on BindConfig

    // v1.9.0 — братан попросил сделать полноценную систему цвета/анимации (как на
    // референсном скриншоте: один цвет / градиент / по буквам + выбор стиля анимации
    // Scroll/Pulse/Wave/Rainbow + Reverse + скорость в "шагах/сек"), вместо двух
    // отдельных независимых переключателей Rainbow/Pulse. РЕЖИМ ЦВЕТА (ColorMode)
    // и СТИЛЬ АНИМАЦИИ (AnimStyle) теперь раздельные настройки: режим цвета задаёт
    // БАЗОВЫЙ цвет(а) букв, стиль анимации задаёт, как этот цвет (или размер/яркость)
    // меняется во времени. Полный набор стилей из референса (Sparkle/Glitch/Bounce)
    // пока не делаем — это следующий шаг, если понадобится.
    // EN: v1.9.0 - bro asked for a full-fledged color/animation system (like in the
    // reference screenshot: single color / gradient / per-letter + choice of animation style
    // Scroll/Pulse/Wave/Rainbow + Reverse + speed in "steps/sec"), instead of two
    // separate independent Rainbow/Pulse toggles. COLOR MODE (ColorMode)
    // and ANIMATION STYLE (AnimStyle) are now separate settings: color mode sets the
    // BASE color(s) of the letters, animation style sets how that color (or size/brightness)
    // changes over time. The full set of styles from the reference (Sparkle/Glitch/Bounce)
    // isn't done yet - that's the next step if needed.
    internal static ConfigEntry<string> ColorMode;   // "Single" | "Gradient" | "PerLetter"
    internal static ConfigEntry<string> ColorsCsv;   // "RRGGBB,RRGGBB,..." (без '#', через запятую)
    // EN: "RRGGBB,RRGGBB,..." (without '#', comma-separated)

    internal static ConfigEntry<string> AnimStyle;   // "None" | "Rainbow" | "Pulse" | "Wave" | "Scroll"
    internal static ConfigEntry<bool> AnimateEnabled;
    internal static ConfigEntry<float> AnimateSpeed; // "шагов в секунду" — общий множитель скорости для любого стиля
    // EN: "steps per second" - overall speed multiplier for any style
    internal static ConfigEntry<bool> ReverseAnim;

    internal static ConfigEntry<bool> EnableOutline;
    internal static ConfigEntry<float> OutlineWidth;
    internal static ConfigEntry<float> OutlineAlpha;

    // v1.10.0 — братан сказал "нужно ВСЕ": добавляем оставшиеся стили анимации (Sparkle/Glitch/
    // Bounce) и оставшиеся эффекты текста из референса (Glow/Shadow/Italic). Glow/Shadow по
    // умолчанию ВЫКЛЮЧЕНЫ — раньше GLOW_ON уже один раз ломал визуально работающую обводку
    // (см. старый комментарий у SetupGlow), так что это опционально, не включено "из коробки".
    // EN: v1.10.0 - bro said "need ALL of it": adding the remaining animation styles (Sparkle/Glitch/
    // Bounce) and the remaining text effects from the reference (Glow/Shadow/Italic). Glow/Shadow are
    // DISABLED by default - previously GLOW_ON already broke a visually working outline once
    // (see the old comment on SetupGlow), so this is optional, not enabled "out of the box".
    internal static ConfigEntry<bool> EnableGlow;
    internal static ConfigEntry<float> GlowAlpha;

    internal static ConfigEntry<bool> EnableShadow;
    internal static ConfigEntry<float> ShadowOffsetX;
    internal static ConfigEntry<float> ShadowOffsetY;
    internal static ConfigEntry<float> ShadowAlpha;

    internal static ConfigEntry<bool> EnableItalic;

    // v1.7.0 — IconEffectKinds: своя иконка слева от ника. Источник картинок — готовая
    // папка самой игры (SPT_Runtime/SPT_Data/images/seasonal-perks), ничего докачивать
    // не нужно: просто берём один из уже лежащих там PNG (они монохромные — серебристые
    // значки на прозрачном фоне — ровно то, что удобно красить через Image.color).
    // EN: v1.7.0 - IconEffectKinds: our own icon to the left of the nickname. Image source is a
    // folder already shipped with the game (SPT_Runtime/SPT_Data/images/seasonal-perks), nothing
    // needs to be downloaded: we just take one of the PNGs already there (they are monochrome - silvery
    // icons on a transparent background - exactly what's convenient to tint via Image.color).
    internal static ConfigEntry<bool> EnableIcon;
    internal static ConfigEntry<string> IconFileName;
    internal static ConfigEntry<bool> IconSyncColor;
    internal static ConfigEntry<string> IconColorHex;
    internal static ConfigEntry<float> IconSize;
    internal static ConfigEntry<float> IconScale;
    internal static ConfigEntry<string> IconEffect; // "None" | "Pulse" | "Glow" | "Flip" | "Float" | "Spin"
    internal static ConfigEntry<float> IconEffectSpeed; // множитель скорости Pulse/Float/Spin/Glow (1 = как раньше)
    // EN: speed multiplier for Pulse/Float/Spin/Glow (1 = as before)

    // v1.10.17 — братан попросил добавить картинки значков ачивок
    // (SPT_Runtime/SPT_Data/images/achievement) и возможность загрузить свою картинку.
    // IconSource переключает, из какой "корзины" берётся IconFileName:
    //  - Seasonal    — старая папка seasonal-perks (монохромные значки, красятся через IconColorHex)
    //  - Achievement — папка achievement (цветные иконки, красить НЕ нужно — показываем как есть)
    //  - Custom      — своя картинка, скопированная лаунчером в IconCustomPath (тоже без тонировки)
    // EN: v1.10.17 - bro asked to add achievement icon images
    // (SPT_Runtime/SPT_Data/images/achievement) and the ability to load a custom image.
    // IconSource switches which "bucket" IconFileName is taken from:
    //  - Seasonal    - the old seasonal-perks folder (monochrome icons, tinted via IconColorHex)
    //  - Achievement - the achievement folder (colored icons, no tinting needed - shown as-is)
    //  - Custom      - your own image, copied by the launcher into IconCustomPath (also untinted)
    internal static ConfigEntry<string> IconSource; // "Seasonal" | "Achievement" | "Custom"
    internal static ConfigEntry<string> IconCustomPath;

    // Старое имя Suffix оставляем как удобный короткий алиас, чтобы не
    // переписывать все места использования на SuffixConfig.Value.
    // EN: We keep the old name Suffix as a convenient short alias so we don't
    // have to rewrite every usage site to SuffixConfig.Value.
    internal static string Suffix => SuffixConfig.Value;

    // ВАЖНО: BasePlugin.Config — это ИНСТАНСНОЕ свойство (не static), а почти весь остальной
    // код класса Plugin написан как static (чтобы Harmony-патчи и NicknameWatcher могли достучаться
    // без объекта плагина). Поэтому Config нельзя трогать из static-метода напрямую (CS0120) —
    // передаём его параметром из Load() (там Config доступен как this.Config).
    // EN: IMPORTANT: BasePlugin.Config is an INSTANCE property (not static), while almost all the rest
    // of the Plugin class is written as static (so Harmony patches and NicknameWatcher can reach it
    // without a plugin object). So Config can't be touched directly from a static method (CS0120) -
    // we pass it in as a parameter from Load() (where Config is available as this.Config).
    private static void BindConfig(ConfigFile config)
    {
        SuffixConfig = config.Bind("General", "Suffix", " [TEST]",
            "Текст, который дописывается к нику везде, где он отображается.");
        ModEnabled = config.Bind("General", "Enabled", true,
            "Полностью включает/выключает мод (все эффекты, значок, суффикс). Выключи, если что-то идёт не так — без перезапуска игры это может не подхватиться для уже открытых экранов, но для новых — применится сразу.");
        // v1.10.24 — Стасян поймал серьёзный баг: геттеры Nickname, которые патчит мод,
        // ГЛОБАЛЬНЫЕ — срабатывают для ЛЮБОГО профиля в игре, в том числе ботов. Перед
        // стартом рейда игра генерирует десятки ботов подряд и читает их Nickname — и
        // то и дело LastKnownNickname "улетал" на имя бота, из-за чего собственный ник
        // игрока на экране на секунду подменялся именем бота. Автоматически надёжно
        // отличить "это мой профиль" от "это бот" без доступа к decompiled-сборке игры
        // рискованно — поэтому проще и надёжнее: если тут вписан твой РЕАЛЬНЫЙ ник,
        // все патчи ниже используют ТОЛЬКО его как критерий (сравнение строки), полностью
        // игнорируя любые другие профили/ботов. Если поле пустое — остаётся старое
        // поведение (первый встреченный ник, без доп. проверки).
        // EN: v1.10.24 - Stasyan caught a serious bug: the Nickname getters the mod patches are
        // GLOBAL - they fire for ANY profile in the game, including bots. Right before
        // a raid starts the game generates dozens of bots in a row and reads their Nickname - and
        // every so often LastKnownNickname would "fly off" to a bot's name, causing the player's
        // own on-screen nickname to be swapped for the bot's name for a second. Reliably
        // telling "this is my profile" apart from "this is a bot" automatically, without access to the
        // game's decompiled assembly, is risky - so it's simpler and more reliable: if your REAL
        // nickname is filled in here, all the patches below use ONLY it as the criterion (string
        // comparison), completely ignoring any other profiles/bots. If the field is empty, the old
        // behavior remains (the first nickname encountered, with no extra check).
        PlayerNickname = config.Bind("General", "PlayerNickname", "",
            "Твой настоящий игровой ник (необязательно, но настоятельно рекомендуется). Если указан — мод применяет эффекты ТОЛЬКО к этому нику и никогда не перепутает его с ботом.");

        ColorMode = config.Bind("Color", "Mode", "Single",
            "Режим цвета ника: Single (один цвет), Gradient (плавный переход по всему нику), PerLetter (каждая буква — свой цвет из списка).");
        ColorsCsv = config.Bind("Color", "Colors", "FFFFFF",
            "Список цветов в hex (RRGGBB) через запятую. Для Single — только первый используется. Для Gradient/PerLetter — можно несколько.");

        AnimStyle = config.Bind("Animation", "Style", "Rainbow",
            "Стиль анимации: None, Rainbow (переливается по оттенку), Pulse (пульсация яркости/размера), Wave (волна по буквам), Scroll (цвет/градиент 'едет' по нику).");
        AnimateEnabled = config.Bind("Animation", "Animate", true,
            "Включить анимацию (если выключено — статичный кадр выбранного стиля).");
        AnimateSpeed = config.Bind("Animation", "SpeedStepsPerSec", 0.3f,
            "Общая скорость анимации в 'шагах в секунду' — чем больше, тем быстрее крутится/пульсирует/едет эффект.");
        ReverseAnim = config.Bind("Animation", "Reverse", false,
            "Развернуть направление анимации (актуально для Scroll/Wave/Rainbow).");

        EnableOutline = config.Bind("Outline", "Enabled", true,
            "Включить тёмную обводку вокруг букв (NameEffectKinds.Outline).");
        OutlineWidth = config.Bind("Outline", "Width", 0.2f,
            "Толщина обводки, 0..1 (0.2 — заметная, но не съедает сам цвет).");
        OutlineAlpha = config.Bind("Outline", "Alpha", 0.85f,
            "Непрозрачность обводки, 0..1.");

        EnableGlow = config.Bind("Glow", "Enabled", false,
            "Включить мягкое свечение вокруг букв (NameEffectKinds.Glow). Выключено по умолчанию.");
        GlowAlpha = config.Bind("Glow", "Alpha", 0.6f,
            "Непрозрачность свечения, 0..1.");

        EnableShadow = config.Bind("Shadow", "Enabled", false,
            "Включить тень под буквами (смещённая тёмная подложка). Выключено по умолчанию.");
        ShadowOffsetX = config.Bind("Shadow", "OffsetX", 1f,
            "Смещение тени по X, в em (доли размера шрифта).");
        ShadowOffsetY = config.Bind("Shadow", "OffsetY", -1f,
            "Смещение тени по Y, в em (доли размера шрифта).");
        ShadowAlpha = config.Bind("Shadow", "Alpha", 0.6f,
            "Непрозрачность тени, 0..1.");

        EnableItalic = config.Bind("Italic", "Enabled", false,
            "Курсив для ника (просто оборачивает текст в <i>...</i>).");

        EnableIcon = config.Bind("Icon", "Enabled", true,
            "Показывать иконку слева от ника (IconEffectKinds).");
        IconFileName = config.Bind("Icon", "FileName", "6a69cb535f87600b9a0fe43f.png",
            "Имя файла картинки из папки SPT_Runtime/SPT_Data/images/seasonal-perks (рядом с игрой, ничего докачивать не нужно) — можно заменить на любой другой файл из этой же папки.");
        IconSyncColor = config.Bind("Icon", "SyncColorWithText", true,
            "Красить иконку в тот же переливающийся цвет, что и ник (радуга/пульс). Если выключить — используется фиксированный IconColor.");
        IconColorHex = config.Bind("Icon", "Color", "FFFFFF",
            "Цвет иконки в hex (RRGGBB), используется только если SyncColorWithText = false.");
        // v1.9.0 — раньше размер подменённого (чужого) значка считался ОТНОСИТЕЛЬНО исходного
        // размера соседа (значка уровня), из-за чего его физически нельзя было сделать больше
        // определённого предела — и даже это не всегда применялось на лету (см. ForceIgnoreLayout
        // ниже: вероятная причина — родительский LayoutGroup откатывал sizeDelta обратно каждый
        // кадр уже ПОСЛЕ нашего кода). Теперь IconSize — это АБСОЛЮТНЫЙ итоговый размер в пикселях,
        // одинаково для обоих путей (и подменённый значок, и свой собственный), IconScale — просто
        // доп. множитель поверх него. Так "максимальный" размер ничем не ограничен снизу/сверху,
        // кроме самих значений этих двух настроек.
        // EN: v1.9.0 - previously the size of the substituted (someone else's) icon was computed RELATIVE to the
        // neighbor's original size (the level icon), which meant it physically couldn't be made bigger than a
        // certain limit - and even that wasn't always applied on the fly (see ForceIgnoreLayout
        // below: the likely cause - the parent LayoutGroup rolled sizeDelta back every
        // frame AFTER our code ran). Now IconSize is the ABSOLUTE final size in pixels,
        // the same for both paths (both the substituted icon and our own), IconScale is just
        // an extra multiplier on top of it. So the "maximum" size is no longer bounded from below/above
        // except by the values of these two settings themselves.
        IconSize = config.Bind("Icon", "SizePixels", 48f,
            "Итоговый размер иконки в пикселях (квадрат) — применяется и к подменённому игровому значку, и к своей иконке.");
        IconScale = config.Bind("Icon", "ScaleMultiplier", 1f,
            "Дополнительный множитель поверх SizePixels (итоговый размер = SizePixels * ScaleMultiplier).");
        IconEffect = config.Bind("Icon", "Effect", "None",
            "Эффект анимации значка: None, Pulse (пульсация размера), Glow (мягкое свечение-ореол), Flip (зеркальный разворот), Float (лёгкое покачивание вверх-вниз), Spin (быстрое вращение значка вокруг своей оси, как волчок).");
        IconEffectSpeed = config.Bind("Icon", "EffectSpeed", 1f,
            "Множитель скорости эффекта значка (Pulse/Float/Spin/Glow). 1 = обычная скорость, меньше — медленнее, больше — быстрее.");
        IconSource = config.Bind("Icon", "Source", "Seasonal",
            "Откуда берётся картинка значка: Seasonal (SPT_Runtime/SPT_Data/images/seasonal-perks, монохромные — красятся), Achievement (SPT_Runtime/SPT_Data/images/achievement, цветные — не красятся), Custom (своя картинка из IconCustomPath — не красится).");
        IconCustomPath = config.Bind("Icon", "CustomPath", "",
            "Полный путь к своей картинке значка (заполняется лаунчером при загрузке своего файла), используется только если Source = Custom.");
    }

    // Последний известный (сырой, без суффикса) ник, который реально прилетел
    // через get_Nickname на EFT.Profile — единственный геттер, который
    // подтверждённо срабатывает как настоящий managed-вызов (лог: "get_Nickname
    // -> 'Tutor'"). Используем это как опорное значение, чтобы найти нужный
    // TMP-текст на жетоне напрямую по содержимому, а не угадывать структуру UI.
    // EN: The last known (raw, without suffix) nickname that actually came in
    // through get_Nickname on EFT.Profile - the only getter confirmed
    // to fire as a real managed call (log: "get_Nickname
    // -> 'Tutor'"). We use this as a reference value to find the right
    // TMP text on the dog tag directly by content, instead of guessing the UI structure.
    internal static string LastKnownNickname;

    // Нужен, чтобы вручную перечитывать .cfg с диска, пока игра уже запущена (см.
    // _lastConfigReloadAt ниже) — BepInEx сам по себе НЕ подхватывает правки файла на лету,
    // если их внёс кто-то другой (например, наш же лаунчер), пока сама игра работает:
    // ConfigEntry<T>.Value остаётся тем, что было прочитано при старте, и так до перезапуска
    // игры. Поэтому ползунки в лаунчере "не действовали на лету", хотя код их уже применял
    // каждый кадр — он просто применял одно и то же старое значение из памяти.
    // EN: Needed to manually re-read the .cfg from disk while the game is already running (see
    // _lastConfigReloadAt below) - BepInEx itself does NOT pick up file edits on the fly
    // if someone else made them (e.g. our own launcher) while the game is running:
    // ConfigEntry<T>.Value stays whatever was read at startup, until the game
    // restarts. That's why the sliders in the launcher "didn't apply live", even though the code
    // applied them every frame - it just kept applying the same old value from memory.
    private static ConfigFile _configRef;

    public override void Load()
    {
        Logger = BepInEx.Logging.Logger.CreateLogSource("NicknameIcon");
        Logger.LogInfo("NicknameIcon: Load() start, патчим...");

        _configRef = Config;
        BindConfig(Config);

        var harmony = new Harmony("com.stas.nicknameicon");
        harmony.PatchAll(); // подхватит Profile_Nickname_Patch ниже по атрибуту
        // EN: will pick up Profile_Nickname_Patch below via its attribute

        PatchNicknameSetter(harmony, typeof(EFT.UI.PlayerNamePanel));
        PatchAllNicknameProperties(harmony);
        SpyOnNamedMethod(harmony, typeof(EFT.UI.ItemSpecificationPanel), "RecreateAttributeBars", "ISP");
        SpyOnNamedMethodOnce(harmony, typeof(EFT.UI.ItemSpecificationPanel), "Update", "ISP-Update");

        StartGlobalWatcher();

        Logger.LogInfo("NicknameIcon: Load() done.");
    }

    // v1.1.0 — вместо того чтобы вручную искать через ILSpy каждый отдельный
    // экран (чат, килфид, статистику, главное меню) — что долго и придётся
    // повторять для каждого места — ставим СВОЙ компонент (MonoBehaviour),
    // который НИЧЕГО не патчит в игре (значит, никаких shared-il2cpp-body
    // рисков), а просто раз в полсекунды сканирует ВСЕ TMP-тексты на экране
    // и дописывает суффикс к тем, что точно совпадают с реальным "сырым"
    // ником игрока (LastKnownNickname, из уже проверенного get_Nickname).
    // Это разом покрывает все места, где отображается ник, без необходимости
    // находить структуру UI каждого конкретного экрана.
    // EN: v1.1.0 - instead of manually hunting through ILSpy for every single
    // screen (chat, kill feed, stats, main menu) - which takes a long time and would have
    // to be repeated for every spot - we add OUR OWN component (MonoBehaviour),
    // which patches NOTHING in the game (meaning no shared-il2cpp-body
    // risk), and simply scans ALL TMP texts on screen once every half second,
    // appending the suffix to whichever ones exactly match the player's real "raw"
    // nickname (LastKnownNickname, from the already-verified get_Nickname).
    // This covers every place a nickname is shown in one go, with no need
    // to find the UI structure of each specific screen.
    private static void StartGlobalWatcher()
    {
        try
        {
            ClassInjector.RegisterTypeInIl2Cpp<NicknameWatcher>();

            var go = new GameObject("NicknameIconWatcher");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<NicknameWatcher>();
            Logger.LogInfo("NicknameIcon: глобальный сканер TMP-текстов запущен");
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon: не удалось запустить глобальный сканер: {e.Message}");
        }
    }

    // Вызывается из NicknameWatcher.Update() раз в ~0.5с. Сканирует ВСЕ живые
    // TextMeshProUGUI в сцене (не только внутри одной панели). Найденные —
    // не трогаем сразу суффиксом (это делают точечные патчи вроде жетона
    // или общий список Targets), а берём "под наблюдение" в _tracked —
    // дальше их каждый кадр красит AnimateTrackedNicknames (см. ниже).
    // EN: Called from NicknameWatcher.Update() about once every ~0.5s. Scans ALL live
    // TextMeshProUGUI in the scene (not just inside one panel). Found ones
    // aren't immediately given the suffix (that's done by targeted patches like the dog tag
    // one, or the general Targets list) - instead they're taken "under observation" into _tracked -
    // after which AnimateTrackedNicknames colors them every frame (see below).
    private static readonly System.Collections.Generic.List<TMPro.TextMeshProUGUI> _tracked = new();

    // v1.10.29 — Стасян замерил: FindObjectsOfType/FindObjectsByType реально занимает
    // 10-66мс ЗА ВЫЗОВ (цифры из его LogOutput.log, растут по ходу рейда — сцена заполняется
    // объектами). Это и есть фриз, без всяких "может быть". Выносим применение эффектов в
    // отдельный метод — он теперь вызывается НЕ из периодического сканера, а РЕАКТИВНО, из
    // патча на сам TMP_Text.text (см. TMP_Text_Set_Patch ниже) — срабатывает ТОЛЬКО когда
    // кому-то реально присвоили текст, без обхода всей сцены.
    // EN: v1.10.29 - Stasyan measured: FindObjectsOfType/FindObjectsByType really takes
    // 10-66ms PER CALL (figures from his LogOutput.log, growing over the course of a raid - the scene fills up
    // with objects). That's the freeze, no "maybe" about it. We move effect application into a
    // separate method - it's now called NOT from the periodic scanner, but REACTIVELY, from
    // the patch on TMP_Text.text itself (see TMP_Text_Set_Patch below) - it fires ONLY when
    // someone actually sets a text, without walking the whole scene.
    internal static void TryApplyNicknameEffects(TMPro.TextMeshProUGUI item, string nickname, string withSuffix)
    {
        if (item == null || _tracked.Contains(item))
        {
            return;
        }

        var text = item.text;
        if (text == nickname || text == withSuffix)
        {
            // У некоторых текстовых полей (например, превью в списке чатов)
            // rich text выключен по умолчанию — наши теги <color>/<size>
            // там рисовались бы как обычный текст (и ещё обрезались).
            // Включаем rich text принудительно именно для этого компонента.
            // EN: Some text fields (e.g. previews in the chat list)
            // have rich text disabled by default - our <color>/<size> tags
            // would render there as plain text (and get cut off besides).
            // We force rich text on for this specific component.
            if (!item.richText)
            {
                item.richText = true;
            }
            if (EnableOutline.Value)
            {
                SetupOutline(item);
            }
            if (EnableGlow.Value)
            {
                SetupGlow(item);
            }
            if (EnableShadow.Value)
            {
                SetupShadow(item);
            }
            if (EnableIcon.Value)
            {
                SetupIcon(item);
            }
            _tracked.Add(item);
        }
    }

    // v1.10.29 — редкий резервный скан (раз в ~25с, НЕ каждую секунду) — на случай, если
    // какой-то текст получает ник в обход обычного TMP_Text.text (теоретически, маловероятно),
    // патч выше это не поймал бы. Это подстраховка, а не основной механизм обнаружения.
    // EN: v1.10.29 - a rare fallback scan (about once every ~25s, NOT every second) - in case
    // some text gets a nickname bypassing the normal TMP_Text.text (theoretically unlikely),
    // which the patch above wouldn't catch. This is a safety net, not the main detection mechanism.
    internal static void DiscoverNicknameTexts()
    {
        try
        {
            if (!ModEnabled.Value)
            {
                return;
            }

            var nickname = LastKnownNickname;
            if (string.IsNullOrEmpty(nickname))
            {
                return;
            }

            var withSuffix = nickname + Suffix;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var all = UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            sw.Stop();
            if (sw.Elapsed.TotalMilliseconds > 3.0)
            {
                Logger.LogWarning($"NicknameIcon[perf]: резервное сканирование заняло {sw.Elapsed.TotalMilliseconds:0.0}мс, найдено объектов: {(all?.Length ?? 0)}");
            }
            if (all == null)
            {
                return;
            }

            foreach (var item in all)
            {
                if (item == null || _tracked.Contains(item))
                {
                    continue;
                }

                TryApplyNicknameEffects(item, nickname, withSuffix);
            }
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon[watcher]: ошибка сканирования: {e.Message}");
        }
    }

    // NameEffectKinds.Outline — настраиваем один раз при обнаружении текста.
    // item.fontMaterial (а не fontSharedMaterial!) создаёт ОТДЕЛЬНЫЙ инстанс
    // материала именно для этого компонента, так что остальные тексты,
    // использующие тот же шрифт/материал, никак не затрагиваются.
    // EN: NameEffectKinds.Outline - set up once when the text is discovered.
    // item.fontMaterial (not fontSharedMaterial!) creates a SEPARATE material
    // instance just for this component, so other texts
    // using the same font/material are not affected at all.
    private static void SetupOutline(TMPro.TextMeshProUGUI item)
    {
        try
        {
            var mat = item.fontMaterial;
            if (mat.HasProperty("_OutlineWidth"))
            {
                mat.SetFloat("_OutlineWidth", OutlineWidth.Value);
            }
            if (mat.HasProperty("_OutlineColor"))
            {
                mat.SetColor("_OutlineColor", new Color(0f, 0f, 0f, OutlineAlpha.Value));
            }
            item.UpdateMeshPadding();
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon[watcher]: не удалось настроить обводку: {e.Message}");
        }
    }

    // NameEffectKinds.Glow — мягкое свечение вокруг букв.
    // v1.10.33 — Стасян: "работает ужасно, и не только в превью" — на скрине были включены
    // ОДНОВРЕМЕННО обводка (100%) и свечение (41%). Старая реализация включала шейдерный
    // keyword GLOW_ON прямо на fontMaterial — а это ровно тот материал, на который Outline
    // пишет свои свойства, и конфликт этих двух keyword'ов на одном SDF-материале и давал
    // чёрное пятно вместо мягкого ореола. Полностью ушли от этого подхода (см.
    // CreateTextGlowChild выше) — теперь это отдельный Image-слой позади текста с
    // процедурной мягкой текстурой, материал шрифта вообще не трогаем, обводка и свечение
    // друг другу больше не мешают. На случай старого материала, где keyword уже был
    // включён прошлой версией мода — выключаем его здесь явно, разово.
    // EN: NameEffectKinds.Glow - soft glow around the letters.
    // v1.10.33 - Stasyan: "works terribly, and not just in the preview" - the screenshot had
    // both outline (100%) and glow (41%) enabled AT THE SAME TIME. The old implementation enabled the shader
    // keyword GLOW_ON directly on fontMaterial - which is exactly the material Outline
    // writes its own properties to, and the conflict between these two keywords on one SDF material gave
    // a black blob instead of a soft halo. Moved completely away from this approach (see
    // CreateTextGlowChild above) - now it's a separate Image layer behind the text with a
    // procedural soft texture, the font material itself is never touched, outline and glow no
    // longer interfere with each other. In case an old material still has the keyword
    // enabled from a previous mod version - we explicitly disable it here once.
    private static void SetupGlow(TMPro.TextMeshProUGUI item)
    {
        try
        {
            var mat = item.fontMaterial;
            if (mat.HasProperty("_GlowColor") && mat.IsKeywordEnabled("GLOW_ON"))
            {
                mat.DisableKeyword("GLOW_ON");
            }

            if (!_textGlow.TryGetValue(item, out var glow) || glow == null)
            {
                glow = CreateTextGlowChild(item);
                if (glow != null) _textGlow[item] = glow;
            }
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon[watcher]: не удалось настроить свечение: {e.Message}");
        }
    }

    // NameEffectKinds.Shadow — тень под буквами: смещённая тёмная подложка через TMP SDF
    // "Underlay" (тот же механизм, что у Outline/Glow, только свой набор свойств/ключевого
    // слова UNDERLAY_ON). Как и Glow, выключено по умолчанию — включается отдельно в лаунчере.
    // EN: NameEffectKinds.Shadow - shadow under the letters: an offset dark backing via TMP SDF
    // "Underlay" (same mechanism as Outline/Glow, just its own set of properties/keyword
    // UNDERLAY_ON). Like Glow, disabled by default - enabled separately in the launcher.
    private static void SetupShadow(TMPro.TextMeshProUGUI item)
    {
        try
        {
            var mat = item.fontMaterial;
            if (!mat.HasProperty("_UnderlayColor"))
            {
                return; // шейдер этого материала тень-подложку не поддерживает
                // EN: this material's shader doesn't support an underlay/shadow
            }

            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, ShadowAlpha.Value));
            mat.SetFloat("_UnderlayOffsetX", ShadowOffsetX.Value);
            mat.SetFloat("_UnderlayOffsetY", ShadowOffsetY.Value);
            mat.SetFloat("_UnderlayDilate", 0f);
            mat.SetFloat("_UnderlaySoftness", 0.25f);
            item.UpdateMeshPadding();
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon[watcher]: не удалось настроить тень: {e.Message}");
        }
    }

    // IconEffectKinds: своя иконка слева от ника. Картинка грузится ОДИН раз (с диска,
    // из папки самой игры) и дальше переиспользуется как общий Sprite для всех найденных
    // ников — тратить лишнюю текстуру на каждый экран не нужно.
    // EN: IconEffectKinds: our own icon to the left of the nickname. The image is loaded ONCE (from disk,
    // from the game's own folder) and then reused as a shared Sprite for every found
    // nickname - no need to spend an extra texture per screen.
    private static Sprite _iconSprite;
    private static string _iconCacheKey; // источник+файл, на который испечён _iconSprite — меняется в лаунчере на лету
    // EN: source+file that _iconSprite was baked from - changed live from the launcher
    private static bool _iconLoadFailedForKey;

    // v1.10.17 — значки ачивок (Achievement) и своя картинка (Custom) ЦВЕТНЫЕ —
    // в отличие от монохромных seasonal-perks их нельзя красить через Image.color
    // (перекрасит и так разноцветную картинку в один сплошной цвет). Используем
    // это, чтобы решить, накладывать ли тонировку цветом ника на значок.
    // EN: v1.10.17 - achievement icons (Achievement) and a custom image (Custom) are COLORED -
    // unlike the monochrome seasonal-perks ones they can't be tinted via Image.color
    // (it would recolor an already-colorful image into one solid color). We use
    // this to decide whether to apply the nickname-color tint to the icon.
    internal static bool CurrentIconIsTintable => IconSource.Value == "Seasonal";

    private static string GetGameRoot()
    {
        // И Paths.GameRootPath, и Paths.BepInExRootPath у этой сборки BepInEx почему-то
        // дают CS0117 при компиляции (хотя в самой BepInEx.Core.dll эти свойства
        // физически есть — проверяли), так что просто не трогаем класс Paths вообще.
        // Надёжнее: наша же сборка лежит по известному пути BepInEx\plugins\NicknameIcon\
        // NicknameIcon.dll — поднимаемся от неё на 3 уровня вверх до корня игры.
        // EN: Both Paths.GameRootPath and Paths.BepInExRootPath give CS0117 at compile time on this
        // BepInEx build for some reason (even though these properties physically exist
        // in BepInEx.Core.dll itself - we checked), so we just avoid touching the Paths class altogether.
        // More reliable: our own assembly sits at the known path BepInEx\plugins\NicknameIcon\
        // NicknameIcon.dll - we climb up 3 levels from it to the game's root.
        var asmPath = Assembly.GetExecutingAssembly().Location;
        return System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(asmPath))));
    }

    private static Sprite GetIconSprite()
    {
        // v1.10.17 — раньше картинка грузилась РОВНО один раз за весь сеанс игры (ключ
        // источника не учитывался вообще) — если братан в лаунчере переключал seasonal-perks
        // на achievement/свою картинку ПОКА игра уже запущена, значок в игре не менялся до
        // перезапуска. Теперь кэш ключуется по (Source, FileName/CustomPath) — при смене
        // любого из них картинка перечитывается с диска заново.
        // EN: v1.10.17 - previously the image was loaded EXACTLY once per game session (the source
        // key wasn't taken into account at all) - if bro switched seasonal-perks to
        // achievement/custom image in the launcher WHILE the game was already running, the icon in-game didn't
        // change until restart. Now the cache is keyed by (Source, FileName/CustomPath) - changing
        // either of them re-reads the image from disk again.
        var source = IconSource.Value;
        var key = source == "Custom" ? $"Custom|{IconCustomPath.Value}" : $"{source}|{IconFileName.Value}";

        if (_iconSprite != null && _iconCacheKey == key)
        {
            return _iconSprite;
        }
        if (_iconLoadFailedForKey && _iconCacheKey == key)
        {
            return null; // уже пробовали именно этот набор и не вышло — не долбимся в диск каждый кадр
            // EN: already tried exactly this combination and it failed - don't hammer the disk every frame
        }

        _iconCacheKey = key;
        _iconLoadFailedForKey = false;

        try
        {
            string path;
            if (source == "Achievement")
            {
                path = System.IO.Path.Combine(GetGameRoot(), "SPT_Runtime", "SPT_Data", "images", "achievement", IconFileName.Value);
            }
            else if (source == "Custom")
            {
                path = IconCustomPath.Value;
            }
            else
            {
                path = System.IO.Path.Combine(GetGameRoot(), "SPT_Runtime", "SPT_Data", "images", "seasonal-perks", IconFileName.Value);
            }

            if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
            {
                Logger.LogWarning($"NicknameIcon: файл иконки не найден: {path}");
                _iconLoadFailedForKey = true;
                return null;
            }

            var bytes = System.IO.File.ReadAllBytes(path);
            // Исходник — обычно большая картинка (сотни пикселей), а показываем мы её очень
            // маленькой (в районе 25-30px — размер под значок, с которым меняемся местами).
            // Без мип-мапов и с одной только билинейной фильтрацией такое сильное уменьшение
            // (в разы) даёт заметный муар/"пиксельность" — GPU физически не хватает соседних
            // пикселей для честного усреднения. Включаем мип-цепочку (mipChain=true) и
            // трилинейную фильтрацию — GPU сам выберет подходящий по размеру мип-уровень,
            // картинка станет гладкой.
            // EN: The source is usually a large image (hundreds of pixels), but we display it very
            // small (around 25-30px - the size of the icon we swap places with).
            // Without mip-maps and with only bilinear filtering such a strong downscale
            // (several times over) produces noticeable moire/"pixelation" - the GPU physically doesn't have enough
            // neighboring pixels to average honestly. We enable the mip chain (mipChain=true) and
            // trilinear filtering - the GPU picks the right-sized mip level itself,
            // and the image becomes smooth.
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!tex.LoadImage(bytes))
            {
                Logger.LogWarning($"NicknameIcon: не удалось декодировать файл иконки: {path}");
                _iconLoadFailedForKey = true;
                return null;
            }
            tex.filterMode = FilterMode.Trilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply(true, false);

            _iconSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            Logger.LogInfo($"NicknameIcon: иконка загружена ({source}): {path} ({tex.width}x{tex.height})");
            return _iconSprite;
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon: ошибка загрузки иконки: {e.Message}");
            _iconLoadFailedForKey = true;
            return null;
        }
    }

    // Иконка — ДОЧЕРНИЙ GameObject самого TMP-текста (не отдельный объект в сцене),
    // с RectTransform, заякоренным на середину левого края родителя (текста) и pivot=1
    // по X — значит правый край иконки всегда прижат к левому краю текста, где бы
    // текст ни находился и как бы ни менялся родительский layout. Это не требует
    // разбирать структуру каждого конкретного экрана, в духе всего остального сканера.
    // EN: The icon is a CHILD GameObject of the TMP text itself (not a separate object in the scene),
    // with a RectTransform anchored to the middle of the parent's (text's) left edge and pivot=1
    // on X - meaning the icon's right edge is always pressed against the text's left edge, wherever
    // the text is and however the parent layout changes. This avoids having to
    // dig into the structure of every specific screen, in the spirit of the rest of the scanner.
    private static readonly System.Collections.Generic.Dictionary<TMPro.TextMeshProUGUI, UnityEngine.UI.Image> _trackedIcons = new();

    // Иконки из _trackedIcons, которые мы САМИ создали как дочерний объект текста
    // (fallback-путь). Для них каждый кадр подгоняем позицию под textBounds (см.
    // AnimateTrackedNicknames). Если же иконка — это ЧУЖОЙ объект (готовый игровой
    // значок, который мы просто перекрасили "на месте"), трогать её RectTransform
    // нельзя: он живёт в системе координат совсем другого родителя и наш пересчёт
    // попросту сломает его позицию.
    // EN: Icons from _trackedIcons that WE created ourselves as a child object of the text
    // (the fallback path). For these we adjust the position to fit textBounds every frame (see
    // AnimateTrackedNicknames). But if the icon is SOMEONE ELSE'S object (a ready-made in-game
    // icon we just recolored "in place"), its RectTransform must not be touched:
    // it lives in a completely different parent's coordinate system and our recalculation
    // would simply break its position.
    private static readonly System.Collections.Generic.HashSet<UnityEngine.UI.Image> _ownChildIcons = new();

    // v1.10.13 — НАСТОЯЩАЯ причина наложения (доказано логом с живыми позициями): родитель —
    // LayoutGroup, и КАЖДАЯ из прошлых попыток (1.10.3 — толкать текст; 1.10.7/1.10.9 —
    // ограничивать размер значка) работала поверх одной и той же ошибки — ForceIgnoreLayout на
    // значке. Отключая layout у значка, мы не "замораживали" его — мы говорили LayoutGroup, что
    // его как будто НЕТ, и она сама стягивала текст ВЛЕВО, на освободившееся место (в логе видно
    // буквально: текст уехал с 70.95 на 58.16, а в другой панели — с 23 на 0, то есть прямо под
    // значок). Теперь значок участвует в layout нормально (см. SetIconLayoutSize), и группа сама
    // раздвигает текст вправо, как для любого обычного увеличившегося элемента — больше никаких
    // ручных подвижек текста и никакого искусственного потолка размера не нужно.
    // EN: v1.10.13 - the REAL cause of the overlap (proven by a log with live positions): the parent is
    // a LayoutGroup, and EVERY previous attempt (1.10.3 - pushing the text; 1.10.7/1.10.9 -
    // capping the icon's size) worked around the same underlying bug - ForceIgnoreLayout on
    // the icon. By disabling layout on the icon, we weren't "freezing" it - we were telling the LayoutGroup
    // it basically DOESN'T EXIST, and it pulled the text LEFT on its own, into the freed-up space (the log shows it
    // literally: the text moved from 70.95 to 58.16, and in another panel - from 23 to 0, i.e. right under
    // the icon). Now the icon participates in layout normally (see SetIconLayoutSize), and the group itself
    // pushes the text right, just like for any regular element that grew bigger - no more
    // manual text nudging or artificial size caps needed.

    // v1.10.8 — братан заметил "два значка, один маленький и на нём большой": у самого
    // значка-соседа (например 'AccountType') оказался СВОЙ дочерний Image (родной маленький
    // силуэт/лицо) — мы подменяем и увеличиваем ТОЛЬКО сам 'AccountType' (как фон/контейнер),
    // а этот вложенный родной рисунок остаётся как был и рендерится поверх нашего увеличенного
    // спрайта. Прячем все дочерние Image значка-соседа, чтобы было видно только наш спрайт.
    // EN: v1.10.8 - bro noticed "two icons, one small on top of a big one": the neighbor icon
    // itself (e.g. 'AccountType') turned out to have its OWN child Image (a small native
    // silhouette/face) - we swap and enlarge ONLY 'AccountType' itself (as the background/container),
    // while this nested native drawing stays as it was and renders on top of our enlarged
    // sprite. We hide all of the neighbor icon's child Images so only our sprite shows.
    private static readonly System.Collections.Generic.Dictionary<UnityEngine.UI.Image, UnityEngine.UI.Image[]> _iconHiddenChildren = new();

    // v1.10.3 — эффекты значка (Pulse/Glow/Flip/Float), братан попросил "как тут" (скриншот
    // стороннего редактора иконок с рядом кнопок None/Pulse/Glow/Flip/Float). _iconOrigPos —
    // исходная anchoredPosition значка (баланс для Float, чтобы покачивание было ВОКРУГ
    // исходной точки, а не улетало). _iconGlow — отдельный дочерний Image-ореол под/над
    // значком для эффекта Glow (увеличенная полупрозрачная копия того же спрайта).
    private static readonly System.Collections.Generic.Dictionary<UnityEngine.UI.Image, Vector2> _iconOrigPos = new();
    // EN: v1.10.3 - icon effects (Pulse/Glow/Flip/Float), bro asked for "like here" (screenshot
    // of a third-party icon editor with a row of None/Pulse/Glow/Flip/Float buttons). _iconOrigPos -
    // the icon's original anchoredPosition (baseline for Float, so the bobbing happens AROUND
    // the original point rather than drifting away). _iconGlow - a separate child Image halo under/over
    // the icon for the Glow effect (an enlarged semi-transparent copy of the same sprite).
    // v1.10.11 — братан прав: "значок просто увеличивается и уменьшается" — это НЕ свечение.
    // v1.10.17 — братан заметил "видно ступени подсветки": старый подход (3 копии СПРАЙТА
    // САМОГО ЗНАЧКА разного размера) рисовал на самом деле силуэт значка трижды подряд —
    // для любого значка, который не идеальный круг (а ачивки и своя картинка — почти
    // никогда не круглые), это и выглядит как концентрические "ступени"/контуры фигуры,
    // а не как мягкий ореол. Настоящий halo/bloom не должен повторять форму значка —
    // это просто мягкое круглое пятно света позади него. Решение: рисуем ОДНУ
    // процедурную круглую текстуру с плавным (на нескольких точках, не одним линейным
    // шагом) спадом альфы от центра к краю — ОДИН слой такой текстуры даёт гладкий ореол
    // без единого разрыва, независимо от формы самого значка.
    // EN: v1.10.11 - bro is right: "the icon just gets bigger and smaller" - that is NOT glow.
    // v1.10.17 - bro noticed "you can see glow steps": the old approach (3 copies of the ICON'S
    // OWN SPRITE at different sizes) actually drew the icon's silhouette three times in a row -
    // for any icon that isn't a perfect circle (and achievements and custom images are almost
    // never circular), this looks like concentric "steps"/outlines of the shape,
    // not a soft halo. A real halo/bloom shouldn't repeat the icon's shape -
    // it should just be a soft round blob of light behind it. Solution: draw ONE
    // procedural round texture with a smooth (multi-point, not a single linear
    // step) alpha falloff from center to edge - ONE layer of this texture gives a smooth halo
    // with no visible seam, regardless of the icon's own shape.
    private static readonly System.Collections.Generic.Dictionary<UnityEngine.UI.Image, UnityEngine.UI.Image[]> _iconGlow = new();

    // v1.10.33 — Стасян: "эффект свечения работает ужасно!!!" — и в превью, и в игре.
    // Причина: SetupGlow раньше включал шейдерный keyword GLOW_ON прямо на fontMaterial
    // текста, а он конфликтует с Outline на ТОМ ЖЕ материале (это было известно ещё с
    // v1.10.0 — см. старый комментарий у SetupGlow), и именно обводка+свечение вместе —
    // это ровно то, что было включено на скрине (обводка 100%, свечение 41%). Вместо
    // конфликтующего keyword'а — тот же приём, что уже РАБОТАЕТ для значка (CreateGlowChild
    // выше): отдельный слой с мягкой процедурной текстурой позади текста, без вмешательства
    // в материал шрифта вообще — обводка и свечение никак друг другу не мешают.
    // EN: v1.10.33 - Stasyan: "the glow effect works terribly!!!" - both in the preview and in-game.
    // Cause: SetupGlow used to enable the shader keyword GLOW_ON directly on the text's
    // fontMaterial, which conflicts with Outline on the SAME material (this was already known since
    // v1.10.0 - see the old comment on SetupGlow), and outline+glow together are
    // exactly what was enabled in the screenshot (outline 100%, glow 41%). Instead of
    // the conflicting keyword - the same trick that already WORKS for the icon (CreateGlowChild
    // above): a separate layer with a soft procedural texture behind the text, without touching
    // the font material at all - outline and glow no longer interfere with each other.
    private static readonly System.Collections.Generic.Dictionary<TMPro.TextMeshProUGUI, UnityEngine.UI.Image> _textGlow = new();

    private static UnityEngine.UI.Image CreateTextGlowChild(TMPro.TextMeshProUGUI item)
    {
        try
        {
            var gradSprite = GetGlowGradientSprite();
            var go = new GameObject("NicknameIcon_TextGlow");
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(item.transform, false);
            rt.SetSiblingIndex(0); // позади самого текста — тот же приём, что у значка
            // EN: behind the text itself - same trick as used for the icon
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;

            var glowImg = go.AddComponent<UnityEngine.UI.Image>();
            glowImg.sprite = gradSprite;
            glowImg.preserveAspect = false;
            glowImg.raycastTarget = false;
            var le = go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.ignoreLayout = true;
            return glowImg;
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon: не удалось создать ореол свечения текста: {e.Message}");
            return null;
        }
    }

    private static Sprite _glowGradientSprite;

    private static Sprite GetGlowGradientSprite()
    {
        if (_glowGradientSprite != null)
        {
            return _glowGradientSprite;
        }
        try
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var center = (size - 1) / 2f;
            var maxDist = size / 2f;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = (x - center) / maxDist;
                    var dy = (y - center) / maxDist;
                    var d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    // Та же многоточечная кривая спада, что и в превью лаунчера
                    // (1 → 0.55 на 0.45 → 0.18 на 0.75 → 0 на краю) — чтобы ореол выглядел
                    // одинаково что в лаунчере, что в игре.
                    // EN: Same multi-point falloff curve as in the launcher preview
                    // (1 -> 0.55 at 0.45 -> 0.18 at 0.75 -> 0 at the edge) - so the halo looks
                    // the same in the launcher and in the game.
                    float a;
                    if (d <= 0.45f) a = Mathf.Lerp(1f, 0.55f, d / 0.45f);
                    else if (d <= 0.75f) a = Mathf.Lerp(0.55f, 0.18f, (d - 0.45f) / 0.3f);
                    else a = Mathf.Lerp(0.18f, 0f, (d - 0.75f) / 0.25f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(a)));
                }
            }
            tex.SetPixels32(pixels);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply(true, false);
            _glowGradientSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _glowGradientSprite;
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon: не удалось создать текстуру ореола: {e.Message}");
            return null;
        }
    }

    private static UnityEngine.UI.Image[] CreateGlowChild(UnityEngine.UI.Image icon)
    {
        try
        {
            var gradSprite = GetGlowGradientSprite();
            var layers = new UnityEngine.UI.Image[1];
            var go = new GameObject("NicknameIcon_Glow_0");
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(icon.transform, false);
            rt.SetSiblingIndex(0); // под основным спрайтом значка
            // EN: under the icon's main sprite
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;

            var glowImg = go.AddComponent<UnityEngine.UI.Image>();
            glowImg.sprite = gradSprite; // процедурный мягкий круг, НЕ силуэт значка
            // EN: a procedural soft circle, NOT the icon's silhouette
            glowImg.preserveAspect = false;
            glowImg.raycastTarget = false;
            var le = go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.ignoreLayout = true;
            layers[0] = glowImg;
            return layers;
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon: не удалось создать ореол свечения значка: {e.Message}");
            return null;
        }
    }

    // Временная диагностика: братан говорит, что наша иконка рисуется ПОВЕРХ
    // уже существующего игрового значка (например, значка уровня "L7"), а не
    // рядом с ним — то есть там уже что-то есть. Чтобы не гадать вслепую (это
    // уже вторая попытка без эффекта), один раз на каждое найденное поле ника
    // печатаем в лог всех "соседей" (siblings) по иерархии: имя, есть ли на
    // них Image/Text, размер и позицию прямоугольника. Дальше по этому логу
    // можно будет точно сказать, что это за объект и как с ним быть —
    // прятать его или перекрашивать вместо того, чтобы плодить свой поверх.
    // EN: Temporary diagnostics: bro says our icon is drawn ON TOP OF
    // an already-existing in-game icon (e.g. the level icon "L7"), rather
    // than next to it - meaning something is already there. Instead of guessing blind (this
    // is already the second attempt with no effect), once per discovered nickname field we
    // log all the "siblings" in the hierarchy: name, whether they have an
    // Image/Text, the rect's size and position. From this log we can
    // then say exactly what this object is and how to handle it -
    // hide it or recolor it instead of piling our own on top.
    private static void LogNicknameNeighborsOnce(TMPro.TextMeshProUGUI item)
    {
        try
        {
            var parent = item.transform.parent;
            if (parent == null)
            {
                Logger.LogInfo("NicknameIcon[debug]: у текста ника нет родителя в иерархии");
                return;
            }

            Logger.LogInfo($"NicknameIcon[debug]: родитель '{parent.name}', детей: {parent.childCount}, ник на индексе {item.transform.GetSiblingIndex()}");
            for (var idx = 0; idx < parent.childCount; idx++)
            {
                var child = parent.GetChild(idx);
                var rt = child as RectTransform;
                var img = child.GetComponent<UnityEngine.UI.Image>();
                var txt = child.GetComponent<TMPro.TextMeshProUGUI>();
                var sizeStr = rt != null
                    ? $"sizeDelta={rt.sizeDelta} anchPos={rt.anchoredPosition} anchMin={rt.anchorMin} anchMax={rt.anchorMax}"
                    : "нет RectTransform";
                Logger.LogInfo($"NicknameIcon[debug]:   [{idx}] '{child.name}' Image={(img != null)} Text={(txt != null)} {sizeStr}");
            }
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon[debug]: ошибка логирования соседей: {e.Message}");
        }
    }

    // v1.9.0 — вероятная настоящая причина "размер в игре не меняется": если у родителя
    // значка есть компонент UI.LayoutGroup (Horizontal/Vertical/GridLayoutGroup) или
    // ContentSizeFitter, он пересчитывает sizeDelta ВСЕХ детей на каждом layout-проходе —
    // который у Unity происходит ПОСЛЕ Update() (в Canvas.willRenderCanvases), то есть
    // уже ПОСЛЕ того, как наш код поставил новый размер. Получается гонка, и каждый
    // кадр итоговый размер молча откатывается обратно на то, что хочет LayoutGroup —
    // отсюда и ощущение "как было, так и осталось", даже при живом пересчёте в коде.
    // LayoutElement.ignoreLayout = true прямо говорит любому родительскому LayoutGroup
    // не трогать RectTransform этого объекта вообще — тогда наш собственный sizeDelta
    // в AnimateTrackedNicknames остаётся как поставили.
    // EN: v1.9.0 - the likely real reason "the size doesn't change in-game": if the icon's
    // parent has a UI.LayoutGroup component (Horizontal/Vertical/GridLayoutGroup) or
    // a ContentSizeFitter, it recalculates sizeDelta for ALL children on every layout pass -
    // which in Unity happens AFTER Update() (in Canvas.willRenderCanvases), meaning
    // AFTER our code has already set the new size. This creates a race, and every
    // frame the final size silently gets rolled back to whatever the LayoutGroup wants -
    // hence the feeling of "nothing changed" even with live recalculation in code.
    // LayoutElement.ignoreLayout = true tells any parent LayoutGroup outright
    // not to touch this object's RectTransform at all - then our own sizeDelta
    // in AnimateTrackedNicknames stays as we set it.
    private static void ForceIgnoreLayout(Component target)
    {
        try
        {
            var le = target.GetComponent<UnityEngine.UI.LayoutElement>();
            if (le == null)
            {
                le = target.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            }
            le.ignoreLayout = true;
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon: не удалось отключить LayoutElement у {target?.name}: {e.Message}");
        }
    }

    // v1.10.13 — НАШЁЛ настоящую причину наложения, с доказательством из лога: когда у значка
    // ignoreLayout=true (ForceIgnoreLayout), родительская LayoutGroup перестаёт учитывать его
    // размер ВООБЩЕ и считает, что на его месте пусто — поэтому она сама двигает ТЕКСТ ВЛЕВО,
    // на место "освободившегося" значка (в логе это видно буквально: исходная позиция текста
    // была 70.95, а в реальном кадре — уже 58.16; в другой панели текст вообще уехал на 0,
    // прямо под значок). Всё это время мы пытались компенсировать это вручную (толкать текст,
    // ограничивать размер значка) — а надо было просто НЕ выключать layout у значка, а наоборот
    // СКАЗАТЬ layout-группе его актуальный (увеличенный) размер через LayoutElement.preferredWidth/
    // Height — тогда она САМА, штатно, подвинет текст вправо ровно настолько, насколько нужно,
    // как она это и делает для любого обычного элемента, который стал больше.
    // v1.10.32 — меняет pivot RectTransform-а БЕЗ визуального сдвига (стандартный приём):
    // компенсируем anchoredPosition на разницу (старый pivot - новый) * размер рамки.
    // Нужно, чтобы принудительная центровка pivot (см. SetupIcon) не "прыгала" на экранах,
    // где этот значок НЕ находится под LayoutGroup (там позицию никто не пересчитает сам).
    // EN: v1.10.13 - FOUND the real cause of the overlap, with proof from the log: when the icon has
    // ignoreLayout=true (ForceIgnoreLayout), the parent LayoutGroup stops accounting for its
    // size AT ALL and treats its spot as empty - so it moves the TEXT LEFT itself,
    // into the icon's now "freed" spot (the log literally shows this: the text's original position
    // was 70.95, but in the actual frame - already 58.16; in another panel the text moved all the way to 0,
    // right under the icon). All this time we were trying to compensate manually (pushing the text,
    // capping the icon's size) - when instead we should simply NOT disable layout on the icon, but rather
    // TELL the layout group its actual (enlarged) size via LayoutElement.preferredWidth/
    // Height - then it will itself, properly, move the text right exactly as much as needed,
    // the same way it does for any ordinary element that grew bigger.
    // v1.10.32 - changes the RectTransform's pivot WITHOUT a visual shift (a standard trick):
    // we compensate anchoredPosition by the difference (old pivot - new pivot) * rect size.
    // Needed so that forcing the pivot to center (see SetupIcon) doesn't "jump" on screens
    // where this icon is NOT under a LayoutGroup (there nobody recalculates the position on its own).
    private static void SetPivotKeepPosition(RectTransform rt, Vector2 newPivot)
    {
        if (rt == null) return;
        var size = rt.rect.size;
        var deltaPivot = rt.pivot - newPivot;
        var deltaPos = new Vector3(deltaPivot.x * size.x, deltaPivot.y * size.y, 0f);
        rt.pivot = newPivot;
        rt.anchoredPosition3D -= deltaPos;
    }

    private static void SetIconLayoutSize(UnityEngine.UI.Image icon, float size)
    {
        try
        {
            var le = icon.GetComponent<UnityEngine.UI.LayoutElement>();
            if (le == null)
            {
                le = icon.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            }
            le.ignoreLayout = false;
            le.preferredWidth = size;
            le.preferredHeight = size;
            le.minWidth = size;
            le.minHeight = size;
            icon.rectTransform.sizeDelta = new Vector2(size, size);
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon: не удалось обновить LayoutElement значка {icon?.name}: {e.Message}");
        }
    }

    private static void SetupIcon(TMPro.TextMeshProUGUI item)
    {
        try
        {
            LogNicknameNeighborsOnce(item);

            var sprite = GetIconSprite();
            if (sprite == null)
            {
                return;
            }

            // По логу выяснили: на этом экране слева от ника уже есть готовый
            // игровой значок-сосед (например, "AccountType" — тот самый "L7"),
            // и зазор до него такой маленький, что любая ДОБАВЛЕННАЯ иконка
            // неизбежно на него налезает. Раз просили "вместо, а не поверх" —
            // ищем такого соседа (Image левее текста по иерархии) и просто
            // подменяем ЕГО спрайт/цвет, вместо того чтобы плодить свой объект.
            // EN: The log revealed: on this screen there's already a ready-made
            // neighbor icon to the left of the nickname (e.g. "AccountType" - the same "L7"),
            // and the gap before it is so small that any ADDED icon
            // inevitably overlaps it. Since we were asked for "instead of, not on top of" -
            // we look for that neighbor (an Image to the left of the text in the hierarchy) and simply
            // swap ITS sprite/color, instead of spawning our own object.
            var parent = item.transform.parent;
            if (parent != null)
            {
                var myIndex = item.transform.GetSiblingIndex();
                for (var idx = myIndex - 1; idx >= 0; idx--)
                {
                    var sib = parent.GetChild(idx);
                    var sibImg = sib.GetComponent<UnityEngine.UI.Image>();
                    if (sibImg != null)
                    {
                        sibImg.sprite = sprite;
                        sibImg.preserveAspect = true;

                        // v1.10.32 — Стасян заметил: на экране "Приготовьтесь" значок вращается
                        // не вокруг центра, а вокруг правого края — на остальных экранах всё ок.
                        // Причина: мы подменяем спрайт в ЧУЖОМ (родном игровом) Image, а pivot
                        // этого Image на разных экранах разный (где-то по центру, тут — справа).
                        // Эффекты (Spin/Pulse/Float) масштабируют/двигают RectTransform именно
                        // вокруг его pivot — отсюда смещённая ось. Этот значок под LayoutGroup
                        // (у него есть/будет LayoutElement, см. SetIconLayoutSize) — значит,
                        // позиция каждый кадр пересчитывается системой layout С УЧЁТОМ текущего
                        // pivot, поэтому можно просто принудительно выставить pivot по центру
                        // один раз здесь, без ручной компенсации позиции — layout сам всё верно
                        // расположит на следующий проход.
                        // EN: v1.10.32 - Stasyan noticed: on the "Get ready" screen the icon spins
                        // around not the center but the right edge - on other screens it's fine.
                        // Reason: we're swapping the sprite inside SOMEONE ELSE'S (native in-game) Image, and that
                        // Image's pivot differs between screens (centered in some, on the right here).
                        // Effects (Spin/Pulse/Float) scale/move the RectTransform precisely
                        // around its pivot - hence the offset axis. This icon is under a LayoutGroup
                        // (it has/will have a LayoutElement, see SetIconLayoutSize) - which means
                        // its position is recalculated every frame by the layout system BASED ON the current
                        // pivot, so we can simply force the pivot to center once here,
                        // with no manual position compensation needed - layout will correctly
                        // place it on the next pass.
                        SetPivotKeepPosition(sibImg.rectTransform, new Vector2(0.5f, 0.5f));

                        // v1.10.13 — БЫЛО ForceIgnoreLayout(sibImg) здесь. Убрал: именно это и
                        // ломало всё — см. комментарий у SetIconLayoutSize выше. Размер значка
                        // теперь выставляется каждый кадр через SetIconLayoutSize (см.
                        // AnimateTrackedNicknames), которая НЕ отключает layout, а сообщает
                        // layout-группе актуальный размер — группа сама сдвигает текст.
                        // EN: v1.10.13 - USED TO HAVE ForceIgnoreLayout(sibImg) here. Removed: that was exactly what
                        // broke everything - see the comment on SetIconLayoutSize above. The icon's size
                        // is now set every frame via SetIconLayoutSize (see
                        // AnimateTrackedNicknames), which does NOT disable layout but instead tells the
                        // layout group the actual size - the group itself shifts the text.

                        // v1.10.8 — "два значка, один маленький и на нём большой": прячем
                        // родные вложенные Image-картинки ВНУТРИ самого значка-соседа (например
                        // маленький силуэт лица внутри круглой рамки 'AccountType'), иначе они
                        // остаются на старом маленьком размере и торчат поверх нашего спрайта.
                        // EN: v1.10.8 - "two icons, a small one with a big one on top": we hide the
                        // neighbor icon's own nested child Images (e.g. a small face silhouette
                        // inside the round 'AccountType' frame), otherwise they'd
                        // stay at their old small size and stick out over our sprite.
                        var childImgs = sibImg.GetComponentsInChildren<UnityEngine.UI.Image>(true);
                        if (childImgs != null && childImgs.Length > 1)
                        {
                            var toHide = new System.Collections.Generic.List<UnityEngine.UI.Image>();
                            foreach (var ci in childImgs)
                            {
                                if (ci != null && ci != sibImg) toHide.Add(ci);
                            }
                            _iconHiddenChildren[sibImg] = toHide.ToArray();
                            Logger.LogInfo($"NicknameIcon[debug]: у значка-соседа '{sib.name}' найдено вложенных Image: {toHide.Count} — скрываю их.");
                        }

                        Logger.LogInfo($"NicknameIcon[debug]: значок-сосед '{sib.name}', исходный размер={sibImg.rectTransform.sizeDelta}, позиция значка={sibImg.rectTransform.anchoredPosition}, позиция текста={item.rectTransform.anchoredPosition}");

                        _trackedIcons[item] = sibImg;
                        Logger.LogInfo($"NicknameIcon[debug]: подменил спрайт соседа '{sib.name}' вместо своей иконки (size={IconSize.Value}*{IconScale.Value})");
                        return;
                    }
                }
            }

            // Соседа-значка не нашли (например, на экранах, где слева от ника
            // вообще ничего не было) — тогда создаём свою иконку, как раньше.
            // new GameObject(name) создаёт обычный Transform; AddComponent<RectTransform>()
            // у Unity особый случай — он ПОВЫШАЕТ уже существующий Transform до RectTransform
            // на том же объекте (не добавляет второй компонент), поэтому это безопасно и не
            // зависит от не всегда надёжного под IL2CPP-интеропом конструктора
            // "new GameObject(name, params Type[])".
            // EN: No neighbor icon found (e.g. on screens where there was
            // nothing at all to the left of the nickname) - then we create our own icon, as before.
            // new GameObject(name) creates a plain Transform; AddComponent<RectTransform>()
            // is a special case in Unity - it UPGRADES the already-existing Transform to a RectTransform
            // on the same object (doesn't add a second component), so this is safe and doesn't
            // depend on the "new GameObject(name, params Type[])" constructor, which isn't always
            // reliable under the IL2CPP interop.
            var go = new GameObject("NicknameIcon_Badge");
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(item.transform, false);
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            var size = IconSize.Value;
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(-4f, 0f);

            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            ForceIgnoreLayout(img);
            _iconOrigPos[img] = rt.anchoredPosition;

            _trackedIcons[item] = img;
            _ownChildIcons.Add(img);
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon[watcher]: не удалось добавить иконку: {e.Message}");
        }
    }

    private static Color ParseHexColor(string hex, Color fallback)
        => ColorUtility.TryParseHtmlString("#" + hex.TrimStart('#'), out var c) ? c : fallback;

    // v1.9.0 — список цветов из "Color.Colors" (строка вида "FFFFFF,FF8800,00FFAA").
    // Пустые/битые записи пропускаем; если в итоге список пуст — один белый по умолчанию.
    //
    // v1.10.28 — Стасян: "фризы всё равно есть" даже после фикса сканирования — ПОШЁЛ ДАЛЬШЕ
    // и нашёл вот это: ParseColorList (сплит строки + парсинг цветов + аллокация списка)
    // раньше вызывался БЕЗУСЛОВНО КАЖДЫЙ КАДР внутри BuildColoredNickname, независимо от того,
    // менялась ли сама строка цветов. Это постоянный мусор для сборщика на самом горячем месте
    // (вызывается 60 раз в секунду). Кэшируем результат, перепарсиваем только когда сама строка
    // в конфиге реально поменялась.
    // EN: v1.9.0 - list of colors from "Color.Colors" (a string like "FFFFFF,FF8800,00FFAA").
    // Empty/malformed entries are skipped; if the resulting list is empty - default to a single white.
    // 
    // v1.10.28 - Stasyan: "the freezes are still there" even after the scan fix - WENT FURTHER
    // and found this: ParseColorList (string split + color parsing + list allocation)
    // used to be called UNCONDITIONALLY EVERY FRAME inside BuildColoredNickname, regardless of whether
    // the color string itself had changed. That's constant garbage for the collector in the hottest spot
    // (called 60 times per second). We cache the result and only re-parse when the string
    // in the config actually changed.
    private static string _parsedColorsCacheKey;
    private static System.Collections.Generic.List<Color> _parsedColorsCache;

    private static System.Collections.Generic.List<Color> ParseColorList(string csv)
    {
        if (_parsedColorsCache != null && _parsedColorsCacheKey == csv)
        {
            return _parsedColorsCache;
        }

        var list = new System.Collections.Generic.List<Color>();
        if (!string.IsNullOrWhiteSpace(csv))
        {
            foreach (var part in csv.Split(','))
            {
                var p = part.Trim();
                if (p.Length == 0) continue;
                if (ColorUtility.TryParseHtmlString("#" + p.TrimStart('#'), out var c))
                {
                    list.Add(c);
                }
            }
        }
        if (list.Count == 0) list.Add(Color.white);
        _parsedColorsCacheKey = csv;
        _parsedColorsCache = list;
        return list;
    }

    // Базовый (до анимации) цвет буквы с индексом i из n по режиму ColorMode. scrollShift —
    // доля (0..1 обычно, но может выходить за пределы — это нормально, мы берём mod 1)
    // смещения градиента/списка цветов во времени, используется стилем Scroll.
    // EN: The base (pre-animation) color of letter index i out of n, by ColorMode. scrollShift is
    // a fraction (usually 0..1, but can go outside that range - that's fine, we take it mod 1)
    // of how far the gradient/color-list offset has shifted over time, used by the Scroll style.
    private static Color SampleColor(string mode, System.Collections.Generic.List<Color> colors, int i, int n, float scrollShift)
    {
        if (mode == "PerLetter")
        {
            var idx = ((i + Mathf.FloorToInt(scrollShift * colors.Count)) % colors.Count + colors.Count) % colors.Count;
            return colors[idx];
        }
        if (mode == "Gradient")
        {
            if (colors.Count == 1) return colors[0];
            var f = n <= 1 ? 0f : (float)i / (n - 1);
            f = (f + scrollShift) % 1f;
            if (f < 0f) f += 1f;
            var segF = f * (colors.Count - 1);
            var seg = Mathf.Clamp(Mathf.FloorToInt(segF), 0, colors.Count - 2);
            return Color.Lerp(colors[seg], colors[seg + 1], segF - seg);
        }
        // "Single" (и любое неизвестное значение) — всегда первый цвет из списка.
        // EN: "Single" (and any unknown value) - always the first color from the list.
        return colors[0];
    }

    private static string ColorToHex(Color c)
        => $"{(byte)Mathf.Clamp(c.r * 255f, 0, 255):X2}{(byte)Mathf.Clamp(c.g * 255f, 0, 255):X2}{(byte)Mathf.Clamp(c.b * 255f, 0, 255):X2}";

    // Детерминированный псевдослучайный хэш 0..1 от целого "сида" — нужен для Sparkle/Glitch:
    // не храним никакого состояния (списков "кто сейчас мерцает" и т.п.), просто считаем
    // одно и то же число заново каждый кадр из (индекс буквы, номер дискретного шага времени) —
    // получается стабильное, но на вид случайное мерцание/сбой без доп. памяти между кадрами.
    // EN: Deterministic pseudo-random hash 0..1 from an integer "seed" - needed for Sparkle/Glitch:
    // we keep no state at all (no lists of "who's flickering right now", etc.), we just
    // compute the same number fresh every frame from (letter index, discrete time step number) -
    // producing stable but visually random flicker/glitch with no extra memory between frames.
    private static float Hash01(int seed)
    {
        unchecked
        {
            var x = seed * 374761393;
            x = (x ^ (x >> 13)) * 1274126177;
            x ^= x >> 16;
            return (x & 0x7fffffff) / (float)int.MaxValue;
        }
    }

    // v1.9.0 — собирает готовую rich-text строку ника буква-за-буквой: ColorMode задаёт
    // базовый цвет(а) по индексу буквы, AnimStyle крутит этот цвет (Rainbow/Wave/Scroll)
    // или общий размер (Pulse) во времени. iconSyncColor — цвет первой буквы (как
    // представитель всего ника) для синхронизации цвета иконки.
    // v1.10.28 — если анимация ВЫКЛЮЧЕНА (AnimateEnabled=false), результат этой функции не
    // меняется кадр от кадра — он зависит только от ника и настроек, которые меняются редко
    // (только когда реально правишь в лаунчере). А строился он всё равно КАЖДЫЙ кадр — лишний
    // StringBuilder + цикл по буквам + мусор на ровном месте. Кэшируем по ключу "что могло
    // повлиять на результат"; совпал ключ — отдаём готовую строку без пересборки.
    // EN: v1.9.0 - builds the final rich-text nickname string letter-by-letter: ColorMode sets
    // the base color(s) by letter index, AnimStyle spins that color (Rainbow/Wave/Scroll)
    // or the overall size (Pulse) over time. iconSyncColor - the first letter's color (as
    // a stand-in for the whole nickname) used to sync the icon's color.
    // v1.10.28 - if animation is DISABLED (AnimateEnabled=false), this function's result
    // doesn't change frame to frame - it depends only on the nickname and settings, which rarely
    // change (only when you actually edit them in the launcher). Yet it was still built EVERY
    // frame - a wasted StringBuilder + loop over letters + garbage for nothing. We cache it by a key
    // of "everything that could affect the result"; if the key matches, we return the ready string without rebuilding.
    private static string _staticBuildCacheKey;
    private static string _staticBuildCacheResult;
    private static Color _staticBuildCacheIconColor;

    private static string BuildColoredNickname(string nickname, out Color iconSyncColor)
    {
        var mode = ColorMode.Value;
        var style = AnimStyle.Value;
        var colors = ParseColorList(ColorsCsv.Value);
        var animate = AnimateEnabled.Value;
        var speed = AnimateSpeed.Value;
        var sign = ReverseAnim.Value ? -1f : 1f;
        var t = Time.time * speed * sign;

        if (!animate)
        {
            var cacheKey = $"{nickname}|{mode}|{style}|{ColorsCsv.Value}|{Suffix}|{EnableItalic.Value}";
            if (_staticBuildCacheKey == cacheKey)
            {
                iconSyncColor = _staticBuildCacheIconColor;
                return _staticBuildCacheResult;
            }
        }

        var n = nickname.Length;
        var sizePercent = 100f;
        if (style == "Pulse" && animate)
        {
            var phase = (Mathf.Sin(t * 4f) + 1f) / 2f; // 0..1
            sizePercent = 90f + 20f * phase; // 90..110%
        }

        var scrollShift = style == "Scroll" && animate ? t * 0.5f : 0f;

        var sb = new System.Text.StringBuilder();
        sb.Append("<size=").Append(sizePercent.ToString("0")).Append("%>");

        iconSyncColor = Color.white;
        for (var i = 0; i < n; i++)
        {
            var baseColor = SampleColor(mode, colors, i, n, scrollShift);
            var final = baseColor;
            var voffsetEm = 0f;

            if (style == "Rainbow")
            {
                var hue = animate
                    ? (t * 0.3f + (n > 0 ? (float)i / n * 0.15f : 0f)) % 1f
                    : (n > 0 ? (float)i / n : 0f);
                hue = ((hue % 1f) + 1f) % 1f;
                final = Color.HSVToRGB(hue, 0.85f, 1f);
            }
            else if (style == "Wave" && animate)
            {
                var wave = (Mathf.Sin(t * 3f + i * 0.6f) + 1f) / 2f; // 0..1, сдвиг по фазе на букву
                // EN: 0..1, phase-shifted per letter
                var dim = 0.55f + 0.45f * wave; // буква то темнее, то в полную яркость
                // EN: the letter alternates between dimmer and full brightness
                final = new Color(baseColor.r * dim, baseColor.g * dim, baseColor.b * dim, 1f);
            }
            else if (style == "Sparkle")
            {
                var step = animate ? Mathf.FloorToInt(t * 4f) : 0;
                var h = Hash01(i * 131 + step * 17);
                var bright = h > 0.82f ? 1.6f : 0.75f + 0.15f * h; // изредка яркая вспышка, иначе лёгкое мерцание
                // EN: occasionally a bright flash, otherwise a light flicker
                final = new Color(
                    Mathf.Clamp01(baseColor.r * bright),
                    Mathf.Clamp01(baseColor.g * bright),
                    Mathf.Clamp01(baseColor.b * bright), 1f);
                if (h > 0.82f) final = Color.Lerp(final, Color.white, 0.6f);
            }
            else if (style == "Glitch")
            {
                // v1.10.17 — братан уточнил точнее: должна глючить РОВНО ОДНА буква за раз —
                // хаотично дёргается и в этот самый момент меняет цвет на случайный, — а потом
                // так же, по очереди, следующая буква. Раньше (до v1.10.17) это было
                // вероятностно и сразу у нескольких букв одновременно — не то.
                // Активная буква выбирается строго круговым индексом от времени (dwellSec —
                // сколько "глючит" одна буква, прежде чем очередь переходит к следующей),
                // а ВНУТРИ своей очереди она дёргается/мигает часто — отдельный быстрый хэш
                // от времени, не привязанный к смене буквы, — это и даёт ощущение "глюка",
                // а не просто мигания.
                // EN: v1.10.17 - bro clarified more precisely: EXACTLY ONE letter at a time should glitch -
                // jittering chaotically and at that very moment changing to a random color - and then,
                // in turn, the next letter does the same. Previously (before v1.10.17) this was
                // probabilistic and happened to several letters at once - not quite right.
                // The active letter is chosen strictly by a circular index based on time (dwellSec -
                // how long one letter "glitches" before the turn passes to the next),
                // and WITHIN its turn it jitters/flickers often - a separate fast hash
                // based on time, not tied to the letter change - that's what gives the feeling of a "glitch",
                // rather than just blinking.
                if (animate && n > 0)
                {
                    const float dwellSec = 0.14f;
                    var cycleStep = Mathf.FloorToInt(t / dwellSec);
                    var activeIndex = ((cycleStep % n) + n) % n;
                    if (i == activeIndex)
                    {
                        var jitterSeed = Mathf.FloorToInt(Time.time * 30f); // ~30 раз/сек — быстрое "дёрганье"
                        // EN: ~30 times/sec - fast "jitter"
                        var glitchHue = Hash01(i * 97 + jitterSeed * 53);
                        final = Color.HSVToRGB(glitchHue, 1f, 1f);
                        var jitter = Hash01(i * 307 + jitterSeed * 71);
                        voffsetEm = (jitter - 0.5f) * 0.5f;
                    }
                }
            }
            else if (style == "Bounce" && animate)
            {
                var bouncePhase = Mathf.Sin(t * 6f - i * 0.9f);
                voffsetEm = Mathf.Max(0f, bouncePhase) * 0.18f; // буквы подпрыгивают вверх по очереди
                // EN: letters bounce upward one after another
            }

            if (i == 0) iconSyncColor = final;

            var ch = nickname[i] switch
            {
                '<' => "&lt;",
                '>' => "&gt;",
                _ => nickname[i].ToString(),
            };

            var hasV = voffsetEm > 0.001f;
            if (hasV) sb.Append("<voffset=").Append(voffsetEm.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append("em>");
            sb.Append("<color=#").Append(ColorToHex(final)).Append('>').Append(ch).Append("</color>");
            if (hasV) sb.Append("</voffset>");
        }

        sb.Append("</size>").Append(Suffix);
        var result = sb.ToString();
        var final2 = EnableItalic.Value ? $"<i>{result}</i>" : result;

        if (!animate)
        {
            _staticBuildCacheKey = $"{nickname}|{mode}|{style}|{ColorsCsv.Value}|{Suffix}|{EnableItalic.Value}";
            _staticBuildCacheResult = final2;
            _staticBuildCacheIconColor = iconSyncColor;
        }

        return final2;
    }

    // Первый слой визуальных эффектов в духе референсного NamePlate — Motions.Rainbow:
    // ник переливается по цветам (вращение HSV-оттенка во времени). Вызывается КАЖДЫЙ
    // кадр, но список _tracked обычно короткий (несколько найденных TMP-текстов),
    // так что это дёшево. Остальные эффекты (pulse/glow/outline/иконка) добавим следующими
    // слоями поверх этого же механизма.
    // EN: First layer of visual effects in the spirit of the reference NamePlate - Motions.Rainbow:
    // the nickname shifts through colors (rotating the HSV hue over time). Called EVERY
    // frame, but the _tracked list is usually short (a handful of found TMP texts),
    // so it's cheap. The other effects (pulse/glow/outline/icon) will be added as further
    // layers on top of this same mechanism.
    private static float _lastConfigReloadAt;
    private static DateTime _lastConfigMtime;

    internal static void AnimateTrackedNicknames()
    {
        try
        {
            // Раз в секунду ПРОВЕРЯЕМ .cfg на диске — чтобы правки, сделанные в лаунчере
            // ПОКА игра уже запущена (цвет/размер/скорость и т.п.), реально подхватывались
            // без перезапуска игры.
            // EN: Once a second we CHECK the .cfg on disk - so edits made in the launcher
            // WHILE the game is already running (color/size/speed etc.) actually get picked up
            // without restarting the game.
            //
            // v1.10.22 — Стасян поймал микрофризы, которые пропадали при удалении DLL:
            // здесь БЕЗУСЛОВНО вызывался _configRef.Reload() каждую секунду — а это
            // полное чтение файла с диска + перепарсинг ВСЕХ настроек заново (даже когда
            // в файле ничего не менялось), плюс мусор от парсинга строк — вот и сборка
            // мусора/диск-I/O раз в секунду, ровно похоже на "микрофриз". Чиним дёшево:
            // сначала смотрим mtime файла (почти бесплатный вызов ОС, никакого чтения
            // содержимого), и реально дёргаем Reload() ТОЛЬКО если файл правда поменялся
            // с прошлой проверки — то есть реально что-то правили в лаунчере.
            // EN: v1.10.22 - Stasyan caught micro-freezes that disappeared when the DLL was removed:
            // here _configRef.Reload() used to be called UNCONDITIONALLY every second - and that's
            // a full read of the file from disk plus re-parsing ALL settings again (even when
            // nothing in the file changed), plus garbage from string parsing - there's your garbage
            // collection/disk I/O once a second, exactly matching a "micro-freeze". Fixing it cheaply:
            // first check the file's mtime (an almost-free OS call, no reading of the
            // actual content), and only really call Reload() if the file actually changed
            // since the last check - i.e. something was really edited in the launcher.
            if (Time.time - _lastConfigReloadAt > 1f)
            {
                _lastConfigReloadAt = Time.time;
                try
                {
                    var cfgPath = _configRef?.ConfigFilePath;
                    if (!string.IsNullOrEmpty(cfgPath) && System.IO.File.Exists(cfgPath))
                    {
                        var mtime = System.IO.File.GetLastWriteTimeUtc(cfgPath);
                        if (mtime != _lastConfigMtime)
                        {
                            _lastConfigMtime = mtime;
                            _configRef?.Reload();
                        }
                    }
                }
                catch (Exception e) { Logger.LogWarning($"NicknameIcon: не удалось перечитать конфиг: {e.Message}"); }
            }

            // v1.10.33 — главный выключатель мода (кнопка на странице настроек лаунчера).
            // Стоит ПОСЛЕ проверки mtime конфига выше — значит, если выключить мод прямо
            // во время рейда, это подхватится в течение секунды, без перезапуска игры.
            // EN: v1.10.33 - the mod's master switch (button on the launcher's settings page).
            // Placed AFTER the config mtime check above - meaning if you disable the mod right
            // in the middle of a raid, it's picked up within a second, with no game restart.
            if (!ModEnabled.Value)
            {
                return;
            }

            if (_tracked.Count == 0)
            {
                return;
            }

            var nickname = LastKnownNickname;
            if (string.IsNullOrEmpty(nickname))
            {
                return;
            }

            var colored = BuildColoredNickname(nickname, out var iconSyncRgb);

            // IconEffectKinds: либо тот же цвет, что и ник (первая буква — как
            // представитель, если цвет по буквам разный), либо фиксированный из
            // конфига — по флагу IconSyncColor.
            // EN: IconEffectKinds: either the same color as the nickname (the first letter as a
            // stand-in, if the color differs by letter), or a fixed one from the
            // config - controlled by the IconSyncColor flag.
            var iconColor = IconSyncColor.Value ? iconSyncRgb : ParseHexColor(IconColorHex.Value, Color.white);

            for (var i = _tracked.Count - 1; i >= 0; i--)
            {
                var item = _tracked[i];
                if (item == null)
                {
                    _tracked.RemoveAt(i);
                    _trackedIcons.Remove(item);
                    continue;
                }

                item.text = colored;

                // v1.10.33 — новый слой свечения текста (см. CreateTextGlowChild): каждый кадр
                // подгоняем размер под текущую длину ника (суффикс/анимация размера меняют её)
                // и красим в цвет ника (первая буква — как представитель всего ника).
                // EN: v1.10.33 - the new text-glow layer (see CreateTextGlowChild): every frame
                // we resize it to the current nickname length (suffix/size animation change it)
                // and tint it with the nickname's color (first letter as a stand-in for the whole nickname).
                // EN: v1.10.33 - a new text-glow layer (see CreateTextGlowChild): every frame
                // we resize it to match the current nickname length (suffix/size animation change it)
                // and tint it with the nickname's color (first letter as a stand-in for the whole nickname).
                if (!EnableGlow.Value)
                {
                    if (_textGlow.TryGetValue(item, out var offGlow) && offGlow != null && offGlow.gameObject.activeSelf)
                    {
                        offGlow.gameObject.SetActive(false);
                    }
                }
                else
                {
                    if (!_textGlow.TryGetValue(item, out var textGlowImg) || textGlowImg == null)
                    {
                        textGlowImg = CreateTextGlowChild(item);
                        if (textGlowImg != null) _textGlow[item] = textGlowImg;
                    }
                    if (textGlowImg != null)
                    {
                        textGlowImg.gameObject.SetActive(true);
                        var pad = 10f;
                        var tw = item.preferredWidth + pad * 2f;
                        var th = item.preferredHeight + pad * 2f;
                        textGlowImg.rectTransform.sizeDelta = new Vector2(Mathf.Max(tw, 1f), Mathf.Max(th, 1f));
                        var gc = iconSyncRgb;
                        gc.a = GlowAlpha.Value;
                        textGlowImg.color = gc;
                    }
                }

                if (_trackedIcons.TryGetValue(item, out var icon))
                {
                    if (icon == null)
                    {
                        _trackedIcons.Remove(item);
                    }
                    else
                    {
                        // v1.10.17 — значки ачивок/своя картинка цветные сами по себе — красить
                        // их в один сплошной цвет ника, как монохромные seasonal-perks, нельзя
                        // (превратится в цветное пятно). Для них держим color = белый (картинка
                        // показывается как есть, альфа/прозрачность сохраняется).
                        // EN: v1.10.17 - achievement icons/custom images are colored by themselves - tinting
                        // them a single solid nickname color, like the monochrome seasonal-perks ones, isn't allowed
                        // (it would turn into a colored blob). For these we keep color = white (the image is
                        // shown as-is, with its alpha/transparency preserved).
                        icon.color = CurrentIconIsTintable ? iconColor : Color.white;

                        // EN: v1.10.17 - achievement icons/custom images are colored by themselves - tinting
                        // them a single solid nickname color, like the monochrome seasonal-perks ones, isn't allowed
                        // (it would turn into a colored blob). For these we keep color = white (the image is
                        // shown as-is, with its alpha/transparency preserved).
                        // v1.10.2 — братан заметил: в профиле/жетоне значок иногда САМ откатывается
                        // обратно на родной "L7" (а в чате держится). Причина — спрайт мы ставили
                        // ТОЛЬКО ОДИН РАЗ при обнаружении (SetupIcon); если игра потом сама обновляет
                        // эту панель (например, при повторном открытии профиля) — она перезаписывает
                        // Image.sprite обратно на нативный значок, а мы это никак не отслеживали.
                        // Переустанавливаем спрайт каждый кадр, как цвет и размер, — тогда игра
                        // физически не успевает "откатить" его надолго.
                        // EN: v1.10.2 - bro noticed: in the profile/dog tag the icon sometimes rolls
                        // back on its own to the native "L7" (while it holds in chat). Cause - we only set the sprite
                        // ONCE on discovery (SetupIcon); if the game later refreshes
                        // this panel on its own (e.g. when reopening the profile) it overwrites
                        // Image.sprite back to the native icon, and we weren't tracking that at all.
                        // We re-set the sprite every frame, just like color and size - then the game
                        // physically doesn't get a chance to "roll it back" for long.
                        if (_ownChildIcons.Contains(icon) == false)
                        {
                            var sprite = GetIconSprite();
                            if (sprite != null && icon.sprite != sprite)
                            {
                                icon.sprite = sprite;
                                icon.preserveAspect = true;
                            }
                        }

                        // v1.10.8 — каждый кадр гасим родные вложенные картинки значка (см.
                        // SetupIcon), на случай если игра сама их включает обратно.
                        // EN: v1.10.8 - every frame we hide the neighbor icon's native nested images (see
                        // SetupIcon), in case the game turns them back on by itself.
                        if (_iconHiddenChildren.TryGetValue(icon, out var hiddenChildren) && hiddenChildren != null)
                        {
                            foreach (var hc in hiddenChildren)
                            {
                                if (hc != null && hc.enabled) hc.enabled = false;
                            }
                        }

                        // Размер — каждый кадр заново из конфига (а не один раз при обнаружении),
                        // чтобы ползунки IconScale/IconSize в лаунчере реально действовали "на лету",
                        // пока ты уже в игре. IconSize теперь АБСОЛЮТНЫЙ итоговый размер (не зависит
                        // от исходного размера подменённого значка) — вместе с ForceIgnoreLayout
                        // (см. SetupIcon) это и снимает оба старых ограничения: "не больше L7" и
                        // "не меняется на лету".
                        // EN: Size - recomputed from config every frame (not just once on discovery),
                        // so the IconScale/IconSize sliders in the launcher actually work live
                        // while you're already in-game. IconSize is now the ABSOLUTE final size (independent
                        // of the substituted icon's original size) - together with ForceIgnoreLayout
                        // (see SetupIcon) this removes both old limitations: "no bigger than L7" and
                        // "doesn't change live".
                        try
                        {
                            var baseS = IconSize.Value * IconScale.Value;
                            var effect = IconEffect.Value;
                            // v1.10.19 — старый .cfg мог сохранить значение "Glitch" (так эффект
                            // назывался до переименования в Spin) — подменяем, иначе эффект
                            // молча перестанет работать у тех, кто уже выбрал его раньше.
                            // EN: v1.10.19 - an old .cfg might have the value "Glitch" saved (that's what the
                            // effect used to be called before being renamed to Spin) - we remap it, otherwise the
                            // effect would silently stop working for anyone who already picked it before.
                            if (effect == "Glitch") effect = "Spin";

                            // v1.10.20 — братан попросил регулировку скорости эффектов значка.
                            // EN: v1.10.20 - bro asked for a speed control for icon effects.
                            var effectT = Time.time * IconEffectSpeed.Value;

                            // v1.10.3 — эффекты значка (как в референсном редакторе иконок):
                            // Pulse — размер "дышит", Flip — зеркальный разворот по X, Float —
                            // лёгкое покачивание по Y, Glow — увеличенный полупрозрачный ореол
                            // того же спрайта позади значка.
                            // EN: v1.10.3 - icon effects (as in the reference icon editor):
                            // Pulse - size "breathes", Flip - mirror flip on X, Float -
                            // gentle bobbing on Y, Glow - an enlarged semi-transparent halo
                            // of the same sprite behind the icon.
                            var pulseMul = effect == "Pulse" ? 1f + 0.12f * Mathf.Sin(effectT * 4f) : 1f;
                            var s = baseS * pulseMul;

                            // v1.10.13 — вместо ручного sizeDelta на значке с отключённым layout
                            // (что и ломало всё — см. комментарий у SetIconLayoutSize), говорим
                            // layout-группе через LayoutElement, что значок стал такого размера.
                            // Группа САМА корректно подвинет текст — это и есть то, для чего
                            // вообще существует LayoutGroup, нет смысла изобретать костыль рядом.
                            // EN: v1.10.13 - instead of manually setting sizeDelta on an icon with layout disabled
                            // (which is exactly what broke everything - see the comment on SetIconLayoutSize), we tell the
                            // layout group, via LayoutElement, that the icon has become this size.
                            // The group itself will correctly shift the text - that's the whole point of
                            // having a LayoutGroup in the first place, no sense inventing a workaround next to it.
                            SetIconLayoutSize(icon, s);
                            // v1.10.30 — Стасян залил мне LogOutput.log напрямую: этот debug-лог
                            // (гейтился "раз в секунду", НО писался ОДИН РАЗ НА КАЖДЫЙ элемент
                            // _tracked, а их десятки — HUD, инвентарь, чат, персонаж и т.д.) рисовал
                            // пачку синхронных записей в лог КАЖДУЮ секунду. Чисто отладочный вывод,
                            // который уже выполнил свою роль — убираю совсем, а не просто реже.
                            // EN: v1.10.30 - Stasyan sent me LogOutput.log directly: this debug log
                            // (gated to "once a second", BUT written ONCE PER EACH _tracked
                            // element, and there are dozens of them - HUD, inventory, chat, character, etc.) was dumping
                            // a batch of synchronous log entries EVERY second. Purely debug output
                            // that already served its purpose - removing it entirely rather than just making it less frequent.

                            // v1.10.19 — братан объяснил точнее: "крутится вокруг себя, не как
                            // колесо, а как человек поворачивается на месте" — т.е. вращение
                            // вокруг ВЕРТИКАЛЬНОЙ оси (как в 3D поворот), а не плоское вращение
                            // по Z (которое выглядит как юла/колесо, лежащее плашмя). У плоского
                            // 2D-спрайта честного 3D нет, но поворот вокруг вертикальной оси
                            // имитируется классическим приёмом: ширина (масштаб по X) идёт по
                            // косинусу угла поворота — значок "сужается" в профиль, проходит
                            // через ребро (scaleX=0) и "разворачивается" зеркально — глазами
                            // это читается именно как поворот вокруг своей оси, а не как плоский
                            // диск, крутящийся на столе.
                            // v1.10.31 — Стасян: клэмп минимальной ширины (v1.10.30) испортил
                            // вид везде, а не только на загрузочном экране — откатываю обратно
                            // на чистый косинус, как было.
                            // EN: v1.10.19 - bro explained more precisely: "it spins in place, not like
                            // a wheel, but like a person turning around on the spot" - i.e. rotation
                            // around the VERTICAL axis (like a 3D turn), not a flat rotation
                            // around Z (which looks like a top/wheel lying flat). A flat
                            // 2D sprite has no real 3D, but rotation around the vertical axis
                            // is faked with the classic trick: width (X scale) follows the
                            // cosine of the rotation angle - the icon "narrows" into profile, passes
                            // through the edge (scaleX=0) and "unfolds" mirrored - to the eye
                            // this reads exactly as spinning around its own axis, not as a flat
                            // disc spinning on a table.
                            // v1.10.31 - Stasyan: clamping the minimum width (v1.10.30) ruined
                            // the look everywhere, not just on the loading screen - reverting
                            // to a plain cosine, as it was before.
                            float scaleX;
                            if (effect == "Spin")
                            {
                                scaleX = Mathf.Cos(effectT * 3f);
                            }
                            else
                            {
                                scaleX = effect == "Flip" ? -1f : 1f;
                            }
                            icon.rectTransform.localScale = new Vector3(scaleX, 1f, 1f);
                            icon.rectTransform.localEulerAngles = Vector3.zero;

                            var floatOffset = effect == "Float" ? Mathf.Sin(effectT * 3f) * 4f : 0f;
                            if (_iconOrigPos.TryGetValue(icon, out var origIconPos))
                            {
                                icon.rectTransform.anchoredPosition = origIconPos + new Vector2(0f, floatOffset);
                            }

                            if (effect == "Glow")
                            {
                                if (!_iconGlow.TryGetValue(icon, out var layers) || layers == null)
                                {
                                    layers = CreateGlowChild(icon);
                                    if (layers != null) _iconGlow[icon] = layers;
                                }
                                if (layers != null && layers.Length > 0 && layers[0] != null)
                                {
                                    // v1.10.17 — братан: "видно ступени подсветки". Раньше тут было
                                    // 3 копии СПРАЙТА САМОГО ЗНАЧКА разного размера — для не-круглой
                                    // картинки (ачивки, своя картинка) это рисовало контур фигуры
                                    // трижды подряд, что и выглядело "ступенями". Теперь — ОДИН слой
                                    // с процедурной мягкой круглой текстурой (GetGlowGradientSprite,
                                    // не повторяет форму значка), поменьше размером, пульсирует
                                    // только яркость (альфа) — сама фигурка (icon.rectTransform выше)
                                    // по-прежнему не меняет размер для Glow.
                                    // EN: v1.10.17 - bro: "you can see glow steps". Previously there were
                                    // 3 copies of the ICON'S OWN SPRITE at different sizes - for a non-round
                                    // image (achievements, custom image) this drew the shape's outline
                                    // three times in a row, which looked like "steps". Now - ONE layer
                                    // with a procedural soft round texture (GetGlowGradientSprite,
                                    // doesn't repeat the icon's shape), smaller in size, pulsing
                                    // only brightness (alpha) - the icon itself (icon.rectTransform above)
                                    // still doesn't change size for Glow.
                                    var glow = layers[0];
                                    glow.gameObject.SetActive(true);
                                    var glowPulse = (Mathf.Sin(effectT * 2.5f) + 1f) / 2f; // 0..1
                                    var glowSize = baseS * 1.6f;
                                    glow.rectTransform.sizeDelta = new Vector2(glowSize, glowSize);
                                    var gc = CurrentIconIsTintable ? iconColor : Color.white;
                                    gc.a = 0.5f * (0.5f + 0.5f * glowPulse);
                                    glow.color = gc;
                                }
                            }
                            else if (_iconGlow.TryGetValue(icon, out var oldLayers) && oldLayers != null)
                            {
                                foreach (var ol in oldLayers)
                                {
                                    if (ol != null) ol.gameObject.SetActive(false);
                                }
                            }

                        }
                        catch { /* не критично — просто не обновили размер в этом кадре */ }
                        /* EN: not critical - we simply didn't update the size this frame */

                        // Эта подгонка позиции имеет смысл ТОЛЬКО для иконки, которую
                        // создали мы сами как дочерний объект текста (fallback-путь).
                        // Если иконка — это чужой объект (готовый игровой значок, который
                        // мы просто перекрасили "на месте", см. SetupIcon), он сидит в
                        // системе координат другого родителя, и этот пересчёт его сломает.
                        // EN: This position adjustment only makes sense for an icon that
                        // we created ourselves as a child object of the text (the fallback path).
                        // If the icon is someone else's object (a ready-made in-game icon that
                        // we just recolored "in place", see SetupIcon), it sits in
                        // a different parent's coordinate system, and this recalculation would break it.
                        if (!_ownChildIcons.Contains(icon))
                        {
                            continue;
                        }

                        // Раньше иконка была прибита гвоздями к левому краю ПРЯМОУГОЛЬНИКА
                        // текста (RectTransform). На части экранов этот прямоугольник шире,
                        // чем сам ник (например, в нём ещё зарезервировано место под другой
                        // игровой значок вроде уровня "L7") — из-за этого наша иконка
                        // рисовалась поверх того значка, а не вместо него/рядом с ником.
                        // Чиним: каждый кадр берём textBounds — реальные границы
                        // ОТРИСОВАННЫХ букв ника в тех же локальных координатах текста —
                        // и ставим иконку по факту к их левому краю, а не к краю рамки.
                        // EN: The icon used to be nailed to the left edge of the text's RECTANGLE
                        // (RectTransform). On some screens this rectangle is wider
                        // than the nickname itself (e.g. it also reserves space for another
                        // in-game icon like the level "L7") - because of that our icon
                        // was drawn on top of that icon instead of in place of it/next to the nickname.
                        // Fix: every frame we take textBounds - the actual bounds of the
                        // RENDERED nickname letters in the same local text coordinates -
                        // and position the icon against their actual left edge, not the frame's edge.
                        try
                        {
                            var rt = icon.rectTransform;
                            var bounds = item.textBounds;
                            var textLeftX = bounds.min.x;
                            var frameLeftX = item.rectTransform.rect.xMin;
                            const float gap = 4f;
                            rt.anchoredPosition = new Vector2(textLeftX - frameLeftX - gap, 0f);

                            // v1.10.12 — раньше размер своей иконки (fallback-путь) выставлялся
                            // ОДИН раз при создании и БЕЗ учёта IconScale — из-за этого ползунок
                            // "Scale" в лаунчере не действовал на неё на лету. Теперь, как и у
                            // подменённого значка, пересчитываем каждый кадр.
                            // EN: v1.10.12 - previously the size of our own icon (fallback path) was set
                            // ONCE on creation and WITHOUT accounting for IconScale - because of this the
                            // "Scale" slider in the launcher had no effect on it live. Now, just like
                            // the substituted icon, we recompute it every frame.
                            var ownSize = IconSize.Value * IconScale.Value;
                            rt.sizeDelta = new Vector2(ownSize, ownSize);
                            // v1.10.30 — тот же лишний лог, см. комментарий выше по этому же патчу.
                            // EN: v1.10.30 - the same redundant log, see the comment above on this same patch.
                        }
                        catch
                        {
                            // не критично — просто не подвинули иконку в этом кадре,
                            // останется на предыдущей/стартовой позиции.
                            // EN: not critical - we just didn't move the icon this frame,
                            // it stays at its previous/starting position.
                        }
                    }
                }
            }
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon[watcher]: ошибка анимации: {e.Message}");
        }
    }

    // Та же идея, что SpyOnNamedMethod, но срабатывает ОДИН раз на каждый
    // живой экземпляр панели (иначе Update() будет спамить лог 60 раз в
    // секунду). Используем набор идентификационных хэшей уже залогированных
    // экземпляров.
    // EN: Same idea as SpyOnNamedMethod, but fires ONCE per each
    // live panel instance (otherwise Update() would spam the log 60 times a
    // second). We use a set of identifying hashes of already-logged
    // instances.
    private static readonly System.Collections.Generic.HashSet<int> _loggedInstances = new();

    private static void SpyOnNamedMethodOnce(Harmony harmony, Type type, string methodName, string tag)
    {
        var postfixInfo = typeof(Plugin).GetMethod(nameof(AttributeBarsSpyPostfixOnce), BindingFlags.Static | BindingFlags.NonPublic);
        var methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        foreach (var m in methods)
        {
            if (m.Name != methodName)
            {
                continue;
            }

            try
            {
                harmony.Patch(m, postfix: new HarmonyMethod(postfixInfo));
                Logger.LogInfo($"NicknameIcon[{tag}]: пропатчили {m}");
            }
            catch (Exception e)
            {
                Logger.LogWarning($"NicknameIcon[{tag}]: не удалось пропатчить {m}: {e.Message}");
            }
        }
    }

    private static void AttributeBarsSpyPostfixOnce(object __instance)
    {
        try
        {
            var id = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(__instance);
            if (_loggedInstances.Contains(id))
            {
                return;
            }

            _loggedInstances.Add(id);
            FixNicknameTmpTexts(__instance, "ISP-Update");
        }
        catch
        {
        }
    }

    // Диагностический шпион: вешаем Postfix на каждый метод типа, который
    // получится пропатчить (каждый — в своём try/catch, чтобы один проблемный
    // метод не сломал остальные). Postfix ничего не меняет — только логирует
    // имя метода и его аргументы. Это безопасно, даже если IL2CPP "склеил"
    // какой-то метод с чужим (максимум — лишняя строка в логе).
    // EN: Diagnostic spy: hook a Postfix onto every method of the type that
    // we manage to patch (each one - in its own try/catch, so one problematic
    // method doesn't break the rest). The Postfix changes nothing - it only logs
    // the method name and its arguments. This is safe even if IL2CPP "merged"
    // some method with an unrelated one (at worst - an extra log line).
    // Точечный патч ТОЛЬКО одного метода по имени (а не всех методов типа —
    // так мы в прошлый раз случайно сломали ProcessCompactCells через shared
    // il2cpp body). Postfix ничего не мутирует — только читает дочерние
    // TMP-тексты панели и логирует их, чтобы увидеть реальную структуру UI.
    // EN: A targeted patch on ONLY one named method (not every method of the type -
    // that's how we accidentally broke ProcessCompactCells last time via a shared
    // il2cpp body). The Postfix mutates nothing - it only reads the panel's child
    // TMP texts and logs them, to see the real UI structure.
    private static void SpyOnNamedMethod(Harmony harmony, Type type, string methodName, string tag)
    {
        var postfixInfo = typeof(Plugin).GetMethod(nameof(AttributeBarsSpyPostfix), BindingFlags.Static | BindingFlags.NonPublic);
        var methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        foreach (var m in methods)
        {
            if (m.Name != methodName)
            {
                continue;
            }

            try
            {
                harmony.Patch(m, postfix: new HarmonyMethod(postfixInfo));
                Logger.LogInfo($"NicknameIcon[{tag}]: пропатчили {m}");
            }
            catch (Exception e)
            {
                Logger.LogWarning($"NicknameIcon[{tag}]: не удалось пропатчить {m}: {e.Message}");
            }
        }
    }

    private static void AttributeBarsSpyPostfix(object __instance)
    {
        FixNicknameTmpTexts(__instance, "ISP");
    }

    // Настоящий фикс: ищем среди всех TMP-текстов панели тот, чьё содержимое
    // ТОЧНО совпадает с последним известным "сырым" ником игрока (пришедшим
    // из EFT.Profile.get_Nickname — единственного геттера, который реально
    // вызывается как managed-метод), и дописываем к нему суффикс прямо в
    // живом TMP-компоненте. Это и есть строка "Tutor" в панели жетона.
    // EN: The actual fix: among all of the panel's TMP texts we look for the one whose content
    // EXACTLY matches the player's last known "raw" nickname (coming
    // from EFT.Profile.get_Nickname - the only getter that's actually
    // called as a managed method), and append the suffix to it directly in the
    // live TMP component. This is the "Tutor" string on the dog tag panel.
    private static void FixNicknameTmpTexts(object __instance, string tag)
    {
        try
        {
            var comp = __instance as UnityEngine.Component;
            if (comp == null)
            {
                return;
            }

            var found = comp.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true);
            if (found == null)
            {
                return;
            }

            var nickname = LastKnownNickname;
            if (string.IsNullOrEmpty(nickname))
            {
                Logger.LogInfo($"NicknameIcon[{tag}]: LastKnownNickname пуст, нечего сопоставлять");
                return;
            }

            foreach (var item in found)
            {
                if (item.text == nickname)
                {
                    item.text = nickname + Suffix;
                    Logger.LogInfo($"NicknameIcon[{tag}]: дописали суффикс к нику на жетоне: '{item.text}'");
                }
            }
        }
        catch (Exception e)
        {
            Logger.LogWarning($"NicknameIcon[{tag}]: postfix error: {e.Message}");
        }
    }

    // (полное имя типа без "typeof", имя свойства) — резолвим КАЖДЫЙ по строке в своём try/catch.
    // EN: (full type name without "typeof", property name) - each one resolved by string in its own try/catch.
    private static readonly (string typeName, string prop)[] Targets =
    {
        ("EFT.ProfileInfo", "Nickname"),
        ("EFT.ProfileInfoDescriptor", "Nickname"),
        ("EFT.DogTagComponentDescriptor", "Nickname"),
        ("EFT.InventoryLogic.DogtagComponent", "Nickname"), // сам предмет-жетон
        // EN: the dog tag item itself
        ("EFT.ObserverBridge", "Nickname"),
        ("EFT.PlayerBridge", "Nickname"),
        ("JsonType.PlayerInfo", "Nickname"),
        ("ChatShared.ChatRoomMember+MemberInfo", "Nickname"), // чат (вложенный тип — через "+")
        // EN: chat (nested type - via "+")
        ("ChatShared.UpdatableChatMember+UpdatableChatMemberInfo", "Nickname"), // чат
        // EN: chat
        // ВЫКИНУЛИ: EFT.NextObservedPlayer.ObservedPlayerView/ObservedPlayerInfoContainer (NickName).
        // По логу подтвердилось — IL2CPP "склеил" этот геттер с внутренним геттером
        // манифеста ассет-бандлов (возвращал 'FileName'/'Crc'/'Dependencies' вместо ника),
        // наша дописка [TEST] портила служебные строки и ронála EFT.AssetsEnvironment
        // с ArgumentNullException. Всю ветку NextObservedPlayer пока не трогаем.
        // EN: REMOVED: EFT.NextObservedPlayer.ObservedPlayerView/ObservedPlayerInfoContainer (NickName).
        // Confirmed by the log - IL2CPP "merged" this getter with the internal getter
        // of the asset bundle manifest (returned 'FileName'/'Crc'/'Dependencies' instead of the nickname),
        // our suffix append corrupted internal strings and crashed EFT.AssetsEnvironment
        // with an ArgumentNullException. Leaving the whole NextObservedPlayer branch untouched for now.
    };

    private static void PatchAllNicknameProperties(Harmony harmony)
    {
        var postfixInfo = typeof(Plugin).GetMethod(nameof(GenericNicknamePostfix), BindingFlags.Static | BindingFlags.NonPublic);

        foreach (var (typeName, propName) in Targets)
        {
            // Резолвим тип по имени СТРОГО в try/catch — если он не найдётся или уронит
            // IL2CppInterop при попытке обернуть его, мы это поймаем и просто пропустим.
            // EN: Resolve the type by name STRICTLY inside a try/catch - if it's not found or
            // IL2CppInterop chokes trying to wrap it, we catch that and just skip it.
            Type type;
            try
            {
                type = Type.GetType($"{typeName}, Assembly-CSharp");
            }
            catch (Exception e)
            {
                Logger.LogWarning($"NicknameIcon: не удалось резолвить тип {typeName}: {e.Message}");
                continue;
            }

            if (type == null)
            {
                Logger.LogWarning($"NicknameIcon: тип {typeName} не найден, пропускаю");
                continue;
            }

            try
            {
                var prop = type.GetProperty(propName, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var getter = prop?.GetGetMethod(true);
                if (getter == null)
                {
                    Logger.LogWarning($"NicknameIcon: {typeName}.{propName} — нет геттера (возможно, поле, а не свойство), пропускаю");
                    continue;
                }

                harmony.Patch(getter, postfix: new HarmonyMethod(postfixInfo));
                Logger.LogInfo($"NicknameIcon: OK патч {typeName}.{propName}");
            }
            catch (Exception e)
            {
                Logger.LogWarning($"NicknameIcon: FAIL патч {typeName}.{propName}: {e.Message}");
            }
        }
    }

    private static void GenericNicknamePostfix(MethodBase __originalMethod, ref string __result)
    {
        try
        {
            // v1.10.22 — тут тоже был безусловный Logger.LogInfo на КАЖДЫЙ вызов, а этот
            // постфикс висит сразу на ПОЛНОМ списке геттеров Nickname по всей игре (см.
            // Targets выше — чат, жетоны, observer/player bridge и т.д.), каждый из которых
            // игра дёргает постоянно для КАЖДОГО видимого игрока/бота/сообщения в чате.
            // Это самый вероятный настоящий источник фризов (даже больше, чем
            // Profile_Nickname_Patch) — убираем лог отсюда тоже, он был диагностическим.
            // v1.10.1 — баг: "".Contains("") == true, то есть любая строка "уже содержит" ПУСТОЙ
            // суффикс, поэтому при Suffix="" это условие было ВСЕГДА false и блок ниже никогда
            // не выполнялся — ломая не только добавление суффикса, но (в Profile_Nickname_Patch)
            // ещё и LastKnownNickname, от которого зависит вообще вся остальная покраска/значок.
            // v1.10.25 — та же дешёвая проверка в начале (см. комментарий в Profile_Nickname_Patch):
            // если вписан ручной ник — сразу отбрасываем всё, что не совпадает, ДО Contains().
            // Этот метод висит на самом длинном списке геттеров во всей игре (Targets выше),
            // так что экономия тут даже важнее.
            // v1.10.28 — та же автозащита без ручного поля, см. Profile_Nickname_Patch.
            // v1.10.33 — главный выключатель: если мод выключен в лаунчере, вообще не
            // трогаем ник (не запоминаем, не подменяем суффикс) — игра видит чистый
            // ник, как будто мода нет.
            // EN: v1.10.22 - here too there used to be an unconditional Logger.LogInfo on EVERY call, and this
            // postfix sits on the ENTIRE list of Nickname getters across the whole game (see
            // Targets above - chat, dog tags, observer/player bridge, etc.), each of which
            // the game calls constantly for EVERY visible player/bot/chat message.
            // This is the most likely real source of the freezes (even more so than
            // Profile_Nickname_Patch) - removing the log here too, it was diagnostic.
            // v1.10.1 - bug: "".Contains("") == true, meaning any string "already contains" an EMPTY
            // suffix, so with Suffix="" this condition used to ALWAYS be false and the block below never
            // ran - breaking not just the suffix append but also (in Profile_Nickname_Patch)
            // LastKnownNickname, which the entire rest of the coloring/icon logic depends on.
            // v1.10.25 - same cheap check up front (see the comment in Profile_Nickname_Patch):
            // if a manual nickname is set, we immediately discard anything that doesn't match, BEFORE Contains().
            // This method sits on the longest list of getters in the whole game (Targets above),
            // so the savings here matter even more.
            // v1.10.28 - the same auto-protection without a manual field, see Profile_Nickname_Patch.
            // v1.10.33 - master switch: if the mod is disabled in the launcher, we don't
            // touch the nickname at all (don't remember it, don't apply the suffix) - the game sees a clean
            // nickname, as if the mod weren't there.
            if (!ModEnabled.Value) return;
            if (string.IsNullOrEmpty(__result)) return;
            var manual = PlayerNickname.Value;
            if (!string.IsNullOrEmpty(manual))
            {
                if (__result != manual) return;
            }
            else if (!string.IsNullOrEmpty(LastKnownNickname)
                     && __result != LastKnownNickname
                     && __result != LastKnownNickname + Suffix)
            {
                return;
            }
            if (Suffix.Length == 0 || !__result.Contains(Suffix))
            {
                __result += Suffix;
            }
        }
        catch
        {
        }
    }

    private static void PatchNicknameSetter(Harmony harmony, Type type)
    {
        var prefixInfo = typeof(Plugin).GetMethod(nameof(FixNamePrefix), BindingFlags.Static | BindingFlags.NonPublic);

        var methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        foreach (var m in methods)
        {
            if (m.Name != "Set")
            {
                continue;
            }

            var pars = m.GetParameters();
            if (pars.Length != 6)
            {
                continue;
            }

            try
            {
                harmony.Patch(m, prefix: new HarmonyMethod(prefixInfo));
                Logger.LogInfo($"NicknameIcon: пропатчили {m}");
            }
            catch (Exception e)
            {
                Logger.LogWarning($"NicknameIcon: не удалось пропатчить {m}: {e.Message}");
            }
        }
    }

    private static void FixNamePrefix(ref string __2)
    {
        try
        {
            if (!string.IsNullOrEmpty(__2) && (Suffix.Length == 0 || !__2.Contains(Suffix)))
            {
                __2 += Suffix;
            }
        }
        catch
        {
        }
    }
}

[HarmonyPatch(typeof(EFT.Profile), nameof(EFT.Profile.Nickname), MethodType.Getter)]
internal static class Profile_Nickname_Patch
{
    private static void Postfix(ref string __result)
    {
        // v1.10.22 — Стасян: "фризы никуда не делись". НАШЁЛ: этот геттер патчится
        // ГЛОБАЛЬНО (через harmony.PatchAll()) — он срабатывает для КАЖДОГО профиля,
        // не только твоего: для каждого бота/игрока в рейде, и игра сама дёргает
        // Profile.Nickname очень часто (UI, наплашки, ИИ и т.д.) — скорее всего
        // десятки раз в секунду НА КАЖДОГО бота в рейде. А тут стоял безусловный
        // Logger.LogInfo на КАЖДЫЙ такой вызов — это реальная дисковая/консольная
        // операция (форматирование строки + запись в лог), которая срабатывала
        // ПОСТОЯННО на самом горячем месте игры. Это и есть причина фризов, которые
        // пропадали при удалении DLL. Убираем лог полностью — он был диагностическим,
        // оставшимся с отладки старого бага с суффиксом, и по логике уже не нужен.
        // v1.10.1 — КРИТИЧНЫЙ баг именно здесь: "строка".Contains("") всегда true, поэтому
        // при пустом Suffix (братан специально убрал суффикс) условие ниже было ВСЕГДА false,
        // LastKnownNickname никогда не присваивался — а именно от него зависит DiscoverNicknameTexts
        // (и вообще вся покраска/иконка). Отсюда и "без суффикса всё уходит в сток": дело не в
        // самом суффиксе, а в этой проверке на пустую строку.
        // v1.10.25 — Стасян: сделал ту же проверку, но ДО Contains() и ДО всего остального.
        // Contains() бежит по всей строке посимвольно — если ручной ник задан, сравнение
        // "это вообще не тот профиль" должно быть ПЕРВЫМ и самым дешёвым, а не последним,
        // иначе на каждый вызов (а их — десятки в секунду НА КАЖДОГО бота в рейде) мы всё
        // равно выполняем Contains() впустую для 99% профилей, которые тут же отбросим.
        // v1.10.28 — Стасян: "подмена осталась" — значит, либо ты ещё не вписал ник в поле,
        // либо вписал, но это всё равно не должно требовать ручных действий. Делаю АВТОЗАЩИТУ,
        // которая работает ДАЖЕ БЕЗ ручного поля: как только LastKnownNickname хоть раз получил
        // непустое значение (а первый вызов этого геттера в сессии — почти гарантированно ТВОЙ
        // профиль, потому что боты ещё не созданы, они появляются только при загрузке в рейд) —
        // запрещаем ЛЮБОМУ другому нику (ботам) его перезаписывать. Ручное поле (если заполнено)
        // остаётся приоритетнее и точнее — используем его, если оно задано.
        // v1.10.33 — главный выключатель мода: выключено — вообще не лезем в ник.
        // EN: v1.10.22 - Stasyan: "the freezes are still there". FOUND IT: this getter is patched
        // GLOBALLY (via harmony.PatchAll()) - it fires for EVERY profile,
        // not just yours: for every bot/player in the raid, and the game itself calls
        // Profile.Nickname very often (UI, nameplates, AI, etc.) - likely
        // dozens of times per second PER BOT in the raid. And there used to be an unconditional
        // Logger.LogInfo on EVERY such call - that's a real disk/console
        // operation (string formatting + writing to the log), firing
        // CONSTANTLY in the hottest spot of the game. This is the cause of the freezes that
        // went away when the DLL was removed. Removing the log entirely - it was diagnostic,
        // left over from debugging the old suffix bug, and logically no longer needed.
        // v1.10.1 - the CRITICAL bug is right here: "string".Contains("") is always true, so
        // with an empty Suffix (bro deliberately removed the suffix) the condition below was ALWAYS false,
        // LastKnownNickname was never assigned - and DiscoverNicknameTexts depends on exactly that
        // (and really the entire coloring/icon logic). Hence "without a suffix everything goes to default": the issue isn't
        // the suffix itself, but this empty-string check.
        // v1.10.25 - Stasyan: did the same check, but BEFORE Contains() and before everything else.
        // Contains() walks the whole string character by character - if a manual nickname is set, the
        // "this isn't even the right profile" check should be FIRST and cheapest, not last,
        // otherwise on every call (and there are dozens per second PER BOT in the raid) we'd
        // still run Contains() for nothing on 99% of profiles that get discarded right after anyway.
        // v1.10.28 - Stasyan: "the substitution is still there" - meaning either you haven't filled in
        // the nickname field yet, or you have, but this still shouldn't require manual action. Adding AUTO-PROTECTION
        // that works EVEN WITHOUT the manual field: as soon as LastKnownNickname has received a
        // non-empty value once (and the first call of this getter in a session is almost guaranteed to be YOUR
        // profile, because bots haven't been created yet - they only appear once you load into a raid) -
        // we forbid ANY other nickname (bots) from overwriting it. The manual field (if filled in)
        // still takes priority and is more precise - we use it when it's set.
        // v1.10.33 - the mod's master switch: disabled - we don't touch the nickname at all.
        if (!Plugin.ModEnabled.Value) return;
        if (string.IsNullOrEmpty(__result)) return;
        var manual = Plugin.PlayerNickname.Value;
        if (!string.IsNullOrEmpty(manual))
        {
            if (__result != manual) return;
        }
        else if (!string.IsNullOrEmpty(Plugin.LastKnownNickname)
                 && __result != Plugin.LastKnownNickname
                 && __result != Plugin.LastKnownNickname + Plugin.Suffix)
        {
            return; // ник уже "пойман" один раз — это чужой профиль (бот), игнорируем
            // EN: nickname already "caught" once - this is someone else's profile (a bot), ignore it
        }
        if (Plugin.Suffix.Length == 0 || !__result.Contains(Plugin.Suffix))
        {
            Plugin.LastKnownNickname = __result; // сохраняем "сырое" значение до суффикса
            // EN: store the "raw" value, before the suffix
            __result += Plugin.Suffix;
        }
    }
}

// v1.10.29 — Стасян замерил реальные цифры (10-66мс за вызов FindObjectsByType, растёт по ходу
// рейда) — периодическое сканирование ВСЕЙ сцены и есть источник фризов. Вместо того чтобы
// искать ник среди всех TMP-текстов сцены раз в N секунд, патчим сам сеттер TMPro.TMP_Text.text
// (базовый класс, TextMeshProUGUI от него наследуется) — постфикс срабатывает ТОЛЬКО когда
// игра реально присваивает какому-то тексту новое содержимое, и это просто сравнение двух строк
// (дёшево), а не обход всей сцены. Табличка с ником красится сразу же, как только у неё
// появляется нужный текст — заодно решает и "ник появляется с задержкой 1-2 секунды".
// EN: v1.10.29 - Stasyan measured the real numbers (10-66ms per FindObjectsByType call, growing over the
// course of a raid) - periodic scanning of the ENTIRE scene is the source of the freezes. Instead of
// searching for the nickname among all the scene's TMP texts every N seconds, we patch the setter of
// TMPro.TMP_Text.text itself (the base class TextMeshProUGUI inherits from) - the postfix fires ONLY when
// the game actually assigns new content to some text, and that's just comparing two strings
// (cheap), not walking the whole scene. The nameplate gets colored as soon as it
// gets the right text - which also fixes the "nickname appears with a 1-2 second delay" issue.
[HarmonyPatch(typeof(TMPro.TMP_Text), nameof(TMPro.TMP_Text.text), MethodType.Setter)]
internal static class TMP_Text_Set_Patch
{
    private static void Postfix(TMPro.TMP_Text __instance)
    {
        try
        {
            // v1.10.33 — главный выключатель мода.
            // EN: v1.10.33 - the mod's master switch.
            if (!Plugin.ModEnabled.Value) return;
            var nickname = Plugin.LastKnownNickname;
            if (string.IsNullOrEmpty(nickname)) return;
            if (__instance == null) return;

            var ugui = __instance as TMPro.TextMeshProUGUI;
            if (ugui == null) return;

            Plugin.TryApplyNicknameEffects(ugui, nickname, nickname + Plugin.Suffix);
        }
        catch
        {
            // тихо игнорируем — это горячий путь, вызывается очень часто для ЛЮБОГО TMP-текста
            // во всей игре, лишний Logger здесь был бы той же ошибкой, что мы уже чинили выше.
            // EN: quietly ignore - this is a hot path, called very often for ANY TMP text
            // in the whole game, an extra Logger call here would be the same mistake we already fixed above.
        }
    }
}

// Свой компонент, добавленный в игру через ClassInjector — НЕ патч чужого
// кода, поэтому никаких рисков с shared il2cpp body. Раз в ~0.5с сканирует
// все TMP-тексты сцены (см. Plugin.ScanAllNicknames) — покрывает чат, килфид,
// статистику и главное меню без необходимости патчить каждый экран отдельно.
// EN: Our own component, added to the game via ClassInjector - NOT a patch on someone else's
// code, so no risk around a shared il2cpp body. About every ~0.5s it scans
// all TMP texts in the scene (see Plugin.ScanAllNicknames) - covers chat, kill feed,
// stats and the main menu without needing to patch each screen separately.
public class NicknameWatcher : MonoBehaviour
{
    public NicknameWatcher(IntPtr ptr) : base(ptr)
    {
    }

    private float _aliveTime;
    private bool _didInitialScan;

    private void Update()
    {
        // Анимация (перекраска уже найденных ников) — каждый кадр, список короткий.
        // EN: Animation (recoloring already-found nicknames) - every frame, the list is short.
        Plugin.AnimateTrackedNicknames();

        _aliveTime += Time.deltaTime;

        // v1.10.31 — Стасян зафиксировал фризы с интервалом ~1 минута и прислал новый лог:
        // "резервное сканирование" ВСЁ РАВНО стабильно занимает 60-120мс КАЖДЫЙ раз, когда
        // срабатывает, и срабатывало заметно чаще, чем задуманные 10-30с (похоже, периодический
        // таймер — сам по себе ненадёжная штука рядом с рывками FPS при загрузке/стрельбе).
        // Раз основной механизм (реактивный патч на TMP_Text.text, TMP_Text_Set_Patch) и так
        // ловит все новые таблички мгновенно без обхода сцены — периодическое сканирование
        // вообще не нужно. Оставляем ОДИН-ЕДИНСТВЕННЫЙ скан за всю сессию игры (через 5с после
        // старта, когда ник уже должен быть пойман) — только чтобы подобрать таблички, которые
        // могли получить текст ДО того, как патч встал на место. Дальше — никогда не сканируем.
        // EN: v1.10.31 - Stasyan pinned down freezes at ~1-minute intervals and sent a new log:
        // the "fallback scan" STILL consistently takes 60-120ms every time it
        // fires, and it fired noticeably more often than the intended 10-30s (seems the periodic
        // timer is itself unreliable around FPS hitches while loading/shooting).
        // Since the main mechanism (the reactive patch on TMP_Text.text, TMP_Text_Set_Patch) already
        // catches every new nameplate instantly without walking the scene - the periodic scan
        // isn't needed at all. We keep exactly ONE scan for the whole game session (5s after
        // start, by when the nickname should already be captured) - just to pick up nameplates that
        // might have gotten their text BEFORE the patch was in place. After that - never scan again.
        if (!_didInitialScan && _aliveTime > 5f && !string.IsNullOrEmpty(Plugin.LastKnownNickname))
        {
            _didInitialScan = true;
            Plugin.DiscoverNicknameTexts();
        }
    }
}
