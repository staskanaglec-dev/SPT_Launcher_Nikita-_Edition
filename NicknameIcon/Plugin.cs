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
[BepInPlugin("com.stas.nicknameicon", "NicknameIcon", "1.10.33")]
public class Plugin : BasePlugin
{
    internal static ManualLogSource Logger;

    // v1.6.0 — всё, что раньше было захардкожено (суффикс, радуга, пульс,
    // обводка), теперь живёт в BepInEx-конфиге. Файл создаётся/лежит тут:
    // BepInEx/config/com.stas.nicknameicon.cfg — можно руками редактировать,
    // или через мод ConfigurationManager (F1/F12) прямо в игре.
    internal static ConfigEntry<string> SuffixConfig;
    // v1.10.33 — Стасян попросил кнопку "выключить мод полностью" прямо на странице настроек.
    internal static ConfigEntry<bool> ModEnabled;
    internal static ConfigEntry<string> PlayerNickname; // v1.10.24 — ручной ник, см. комментарий у BindConfig

    // v1.9.0 — братан попросил сделать полноценную систему цвета/анимации (как на
    // референсном скриншоте: один цвет / градиент / по буквам + выбор стиля анимации
    // Scroll/Pulse/Wave/Rainbow + Reverse + скорость в "шагах/сек"), вместо двух
    // отдельных независимых переключателей Rainbow/Pulse. РЕЖИМ ЦВЕТА (ColorMode)
    // и СТИЛЬ АНИМАЦИИ (AnimStyle) теперь раздельные настройки: режим цвета задаёт
    // БАЗОВЫЙ цвет(а) букв, стиль анимации задаёт, как этот цвет (или размер/яркость)
    // меняется во времени. Полный набор стилей из референса (Sparkle/Glitch/Bounce)
    // пока не делаем — это следующий шаг, если понадобится.
    internal static ConfigEntry<string> ColorMode;   // "Single" | "Gradient" | "PerLetter"
    internal static ConfigEntry<string> ColorsCsv;   // "RRGGBB,RRGGBB,..." (без '#', через запятую)

    internal static ConfigEntry<string> AnimStyle;   // "None" | "Rainbow" | "Pulse" | "Wave" | "Scroll"
    internal static ConfigEntry<bool> AnimateEnabled;
    internal static ConfigEntry<float> AnimateSpeed; // "шагов в секунду" — общий множитель скорости для любого стиля
    internal static ConfigEntry<bool> ReverseAnim;

    internal static ConfigEntry<bool> EnableOutline;
    internal static ConfigEntry<float> OutlineWidth;
    internal static ConfigEntry<float> OutlineAlpha;

    // v1.10.0 — братан сказал "нужно ВСЕ": добавляем оставшиеся стили анимации (Sparkle/Glitch/
    // Bounce) и оставшиеся эффекты текста из референса (Glow/Shadow/Italic). Glow/Shadow по
    // умолчанию ВЫКЛЮЧЕНЫ — раньше GLOW_ON уже один раз ломал визуально работающую обводку
    // (см. старый комментарий у SetupGlow), так что это опционально, не включено "из коробки".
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
    internal static ConfigEntry<bool> EnableIcon;
    internal static ConfigEntry<string> IconFileName;
    internal static ConfigEntry<bool> IconSyncColor;
    internal static ConfigEntry<string> IconColorHex;
    internal static ConfigEntry<float> IconSize;
    internal static ConfigEntry<float> IconScale;
    internal static ConfigEntry<string> IconEffect; // "None" | "Pulse" | "Glow" | "Flip" | "Float" | "Spin"
    internal static ConfigEntry<float> IconEffectSpeed; // множитель скорости Pulse/Float/Spin/Glow (1 = как раньше)

    // v1.10.17 — братан попросил добавить картинки значков ачивок
    // (SPT_Runtime/SPT_Data/images/achievement) и возможность загрузить свою картинку.
    // IconSource переключает, из какой "корзины" берётся IconFileName:
    //  - Seasonal    — старая папка seasonal-perks (монохромные значки, красятся через IconColorHex)
    //  - Achievement — папка achievement (цветные иконки, красить НЕ нужно — показываем как есть)
    //  - Custom      — своя картинка, скопированная лаунчером в IconCustomPath (тоже без тонировки)
    internal static ConfigEntry<string> IconSource; // "Seasonal" | "Achievement" | "Custom"
    internal static ConfigEntry<string> IconCustomPath;

    // Старое имя Suffix оставляем как удобный короткий алиас, чтобы не
    // переписывать все места использования на SuffixConfig.Value.
    internal static string Suffix => SuffixConfig.Value;

    // ВАЖНО: BasePlugin.Config — это ИНСТАНСНОЕ свойство (не static), а почти весь остальной
    // код класса Plugin написан как static (чтобы Harmony-патчи и NicknameWatcher могли достучаться
    // без объекта плагина). Поэтому Config нельзя трогать из static-метода напрямую (CS0120) —
    // передаём его параметром из Load() (там Config доступен как this.Config).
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
    internal static string LastKnownNickname;

    // Нужен, чтобы вручную перечитывать .cfg с диска, пока игра уже запущена (см.
    // _lastConfigReloadAt ниже) — BepInEx сам по себе НЕ подхватывает правки файла на лету,
    // если их внёс кто-то другой (например, наш же лаунчер), пока сама игра работает:
    // ConfigEntry<T>.Value остаётся тем, что было прочитано при старте, и так до перезапуска
    // игры. Поэтому ползунки в лаунчере "не действовали на лету", хотя код их уже применял
    // каждый кадр — он просто применял одно и то же старое значение из памяти.
    private static ConfigFile _configRef;

    public override void Load()
    {
        Logger = BepInEx.Logging.Logger.CreateLogSource("NicknameIcon");
        Logger.LogInfo("NicknameIcon: Load() start, патчим...");

        _configRef = Config;
        BindConfig(Config);

        var harmony = new Harmony("com.stas.nicknameicon");
        harmony.PatchAll(); // подхватит Profile_Nickname_Patch ниже по атрибуту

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
    private static readonly System.Collections.Generic.List<TMPro.TextMeshProUGUI> _tracked = new();

    // v1.10.29 — Стасян замерил: FindObjectsOfType/FindObjectsByType реально занимает
    // 10-66мс ЗА ВЫЗОВ (цифры из его LogOutput.log, растут по ходу рейда — сцена заполняется
    // объектами). Это и есть фриз, без всяких "может быть". Выносим применение эффектов в
    // отдельный метод — он теперь вызывается НЕ из периодического сканера, а РЕАКТИВНО, из
    // патча на сам TMP_Text.text (см. TMP_Text_Set_Patch ниже) — срабатывает ТОЛЬКО когда
    // кому-то реально присвоили текст, без обхода всей сцены.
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
    private static void SetupShadow(TMPro.TextMeshProUGUI item)
    {
        try
        {
            var mat = item.fontMaterial;
            if (!mat.HasProperty("_UnderlayColor"))
            {
                return; // шейдер этого материала тень-подложку не поддерживает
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
    private static Sprite _iconSprite;
    private static string _iconCacheKey; // источник+файл, на который испечён _iconSprite — меняется в лаунчере на лету
    private static bool _iconLoadFailedForKey;

    // v1.10.17 — значки ачивок (Achievement) и своя картинка (Custom) ЦВЕТНЫЕ —
    // в отличие от монохромных seasonal-perks их нельзя красить через Image.color
    // (перекрасит и так разноцветную картинку в один сплошной цвет). Используем
    // это, чтобы решить, накладывать ли тонировку цветом ника на значок.
    internal static bool CurrentIconIsTintable => IconSource.Value == "Seasonal";

    private static string GetGameRoot()
    {
        // И Paths.GameRootPath, и Paths.BepInExRootPath у этой сборки BepInEx почему-то
        // дают CS0117 при компиляции (хотя в самой BepInEx.Core.dll эти свойства
        // физически есть — проверяли), так что просто не трогаем класс Paths вообще.
        // Надёжнее: наша же сборка лежит по известному пути BepInEx\plugins\NicknameIcon\
        // NicknameIcon.dll — поднимаемся от неё на 3 уровня вверх до корня игры.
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
        var source = IconSource.Value;
        var key = source == "Custom" ? $"Custom|{IconCustomPath.Value}" : $"{source}|{IconFileName.Value}";

        if (_iconSprite != null && _iconCacheKey == key)
        {
            return _iconSprite;
        }
        if (_iconLoadFailedForKey && _iconCacheKey == key)
        {
            return null; // уже пробовали именно этот набор и не вышло — не долбимся в диск каждый кадр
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
    private static readonly System.Collections.Generic.Dictionary<TMPro.TextMeshProUGUI, UnityEngine.UI.Image> _trackedIcons = new();

    // Иконки из _trackedIcons, которые мы САМИ создали как дочерний объект текста
    // (fallback-путь). Для них каждый кадр подгоняем позицию под textBounds (см.
    // AnimateTrackedNicknames). Если же иконка — это ЧУЖОЙ объект (готовый игровой
    // значок, который мы просто перекрасили "на месте"), трогать её RectTransform
    // нельзя: он живёт в системе координат совсем другого родителя и наш пересчёт
    // попросту сломает его позицию.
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

    // v1.10.8 — братан заметил "два значка, один маленький и на нём большой": у самого
    // значка-соседа (например 'AccountType') оказался СВОЙ дочерний Image (родной маленький
    // силуэт/лицо) — мы подменяем и увеличиваем ТОЛЬКО сам 'AccountType' (как фон/контейнер),
    // а этот вложенный родной рисунок остаётся как был и рендерится поверх нашего увеличенного
    // спрайта. Прячем все дочерние Image значка-соседа, чтобы было видно только наш спрайт.
    private static readonly System.Collections.Generic.Dictionary<UnityEngine.UI.Image, UnityEngine.UI.Image[]> _iconHiddenChildren = new();

    // v1.10.3 — эффекты значка (Pulse/Glow/Flip/Float), братан попросил "как тут" (скриншот
    // стороннего редактора иконок с рядом кнопок None/Pulse/Glow/Flip/Float). _iconOrigPos —
    // исходная anchoredPosition значка (баланс для Float, чтобы покачивание было ВОКРУГ
    // исходной точки, а не улетало). _iconGlow — отдельный дочерний Image-ореол под/над
    // значком для эффекта Glow (увеличенная полупрозрачная копия того же спрайта).
    private static readonly System.Collections.Generic.Dictionary<UnityEngine.UI.Image, Vector2> _iconOrigPos = new();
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
    private static readonly System.Collections.Generic.Dictionary<UnityEngine.UI.Image, UnityEngine.UI.Image[]> _iconGlow = new();

    // v1.10.33 — Стасян: "эффект свечения работает ужасно!!!" — и в превью, и в игре.
    // Причина: SetupGlow раньше включал шейдерный keyword GLOW_ON прямо на fontMaterial
    // текста, а он конфликтует с Outline на ТОМ ЖЕ материале (это было известно ещё с
    // v1.10.0 — см. старый комментарий у SetupGlow), и именно обводка+свечение вместе —
    // это ровно то, что было включено на скрине (обводка 100%, свечение 41%). Вместо
    // конфликтующего keyword'а — тот же приём, что уже РАБОТАЕТ для значка (CreateGlowChild
    // выше): отдельный слой с мягкой процедурной текстурой позади текста, без вмешательства
    // в материал шрифта вообще — обводка и свечение никак друг другу не мешают.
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
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;

            var glowImg = go.AddComponent<UnityEngine.UI.Image>();
            glowImg.sprite = gradSprite; // процедурный мягкий круг, НЕ силуэт значка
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
                        SetPivotKeepPosition(sibImg.rectTransform, new Vector2(0.5f, 0.5f));

                        // v1.10.13 — БЫЛО ForceIgnoreLayout(sibImg) здесь. Убрал: именно это и
                        // ломало всё — см. комментарий у SetIconLayoutSize выше. Размер значка
                        // теперь выставляется каждый кадр через SetIconLayoutSize (см.
                        // AnimateTrackedNicknames), которая НЕ отключает layout, а сообщает
                        // layout-группе актуальный размер — группа сама сдвигает текст.

                        // v1.10.8 — "два значка, один маленький и на нём большой": прячем
                        // родные вложенные Image-картинки ВНУТРИ самого значка-соседа (например
                        // маленький силуэт лица внутри круглой рамки 'AccountType'), иначе они
                        // остаются на старом маленьком размере и торчат поверх нашего спрайта.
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
        return colors[0];
    }

    private static string ColorToHex(Color c)
        => $"{(byte)Mathf.Clamp(c.r * 255f, 0, 255):X2}{(byte)Mathf.Clamp(c.g * 255f, 0, 255):X2}{(byte)Mathf.Clamp(c.b * 255f, 0, 255):X2}";

    // Детерминированный псевдослучайный хэш 0..1 от целого "сида" — нужен для Sparkle/Glitch:
    // не храним никакого состояния (списков "кто сейчас мерцает" и т.п.), просто считаем
    // одно и то же число заново каждый кадр из (индекс буквы, номер дискретного шага времени) —
    // получается стабильное, но на вид случайное мерцание/сбой без доп. памяти между кадрами.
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
                var dim = 0.55f + 0.45f * wave; // буква то темнее, то в полную яркость
                final = new Color(baseColor.r * dim, baseColor.g * dim, baseColor.b * dim, 1f);
            }
            else if (style == "Sparkle")
            {
                var step = animate ? Mathf.FloorToInt(t * 4f) : 0;
                var h = Hash01(i * 131 + step * 17);
                var bright = h > 0.82f ? 1.6f : 0.75f + 0.15f * h; // изредка яркая вспышка, иначе лёгкое мерцание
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
                if (animate && n > 0)
                {
                    const float dwellSec = 0.14f;
                    var cycleStep = Mathf.FloorToInt(t / dwellSec);
                    var activeIndex = ((cycleStep % n) + n) % n;
                    if (i == activeIndex)
                    {
                        var jitterSeed = Mathf.FloorToInt(Time.time * 30f); // ~30 раз/сек — быстрое "дёрганье"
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
    private static float _lastConfigReloadAt;
    private static DateTime _lastConfigMtime;

    internal static void AnimateTrackedNicknames()
    {
        try
        {
            // Раз в секунду ПРОВЕРЯЕМ .cfg на диске — чтобы правки, сделанные в лаунчере
            // ПОКА игра уже запущена (цвет/размер/скорость и т.п.), реально подхватывались
            // без перезапуска игры.
            //
            // v1.10.22 — Стасян поймал микрофризы, которые пропадали при удалении DLL:
            // здесь БЕЗУСЛОВНО вызывался _configRef.Reload() каждую секунду — а это
            // полное чтение файла с диска + перепарсинг ВСЕХ настроек заново (даже когда
            // в файле ничего не менялось), плюс мусор от парсинга строк — вот и сборка
            // мусора/диск-I/O раз в секунду, ровно похоже на "микрофриз". Чиним дёшево:
            // сначала смотрим mtime файла (почти бесплатный вызов ОС, никакого чтения
            // содержимого), и реально дёргаем Reload() ТОЛЬКО если файл правда поменялся
            // с прошлой проверки — то есть реально что-то правили в лаунчере.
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
                        icon.color = CurrentIconIsTintable ? iconColor : Color.white;

                        // v1.10.2 — братан заметил: в профиле/жетоне значок иногда САМ откатывается
                        // обратно на родной "L7" (а в чате держится). Причина — спрайт мы ставили
                        // ТОЛЬКО ОДИН РАЗ при обнаружении (SetupIcon); если игра потом сама обновляет
                        // эту панель (например, при повторном открытии профиля) — она перезаписывает
                        // Image.sprite обратно на нативный значок, а мы это никак не отслеживали.
                        // Переустанавливаем спрайт каждый кадр, как цвет и размер, — тогда игра
                        // физически не успевает "откатить" его надолго.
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
                        try
                        {
                            var baseS = IconSize.Value * IconScale.Value;
                            var effect = IconEffect.Value;
                            // v1.10.19 — старый .cfg мог сохранить значение "Glitch" (так эффект
                            // назывался до переименования в Spin) — подменяем, иначе эффект
                            // молча перестанет работать у тех, кто уже выбрал его раньше.
                            if (effect == "Glitch") effect = "Spin";

                            // v1.10.20 — братан попросил регулировку скорости эффектов значка.
                            var effectT = Time.time * IconEffectSpeed.Value;

                            // v1.10.3 — эффекты значка (как в референсном редакторе иконок):
                            // Pulse — размер "дышит", Flip — зеркальный разворот по X, Float —
                            // лёгкое покачивание по Y, Glow — увеличенный полупрозрачный ореол
                            // того же спрайта позади значка.
                            var pulseMul = effect == "Pulse" ? 1f + 0.12f * Mathf.Sin(effectT * 4f) : 1f;
                            var s = baseS * pulseMul;

                            // v1.10.13 — вместо ручного sizeDelta на значке с отключённым layout
                            // (что и ломало всё — см. комментарий у SetIconLayoutSize), говорим
                            // layout-группе через LayoutElement, что значок стал такого размера.
                            // Группа САМА корректно подвинет текст — это и есть то, для чего
                            // вообще существует LayoutGroup, нет смысла изобретать костыль рядом.
                            SetIconLayoutSize(icon, s);
                            // v1.10.30 — Стасян залил мне LogOutput.log напрямую: этот debug-лог
                            // (гейтился "раз в секунду", НО писался ОДИН РАЗ НА КАЖДЫЙ элемент
                            // _tracked, а их десятки — HUD, инвентарь, чат, персонаж и т.д.) рисовал
                            // пачку синхронных записей в лог КАЖДУЮ секунду. Чисто отладочный вывод,
                            // который уже выполнил свою роль — убираю совсем, а не просто реже.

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

                        // Эта подгонка позиции имеет смысл ТОЛЬКО для иконки, которую
                        // создали мы сами как дочерний объект текста (fallback-путь).
                        // Если иконка — это чужой объект (готовый игровой значок, который
                        // мы просто перекрасили "на месте", см. SetupIcon), он сидит в
                        // системе координат другого родителя, и этот пересчёт его сломает.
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
                            var ownSize = IconSize.Value * IconScale.Value;
                            rt.sizeDelta = new Vector2(ownSize, ownSize);
                            // v1.10.30 — тот же лишний лог, см. комментарий выше по этому же патчу.
                        }
                        catch
                        {
                            // не критично — просто не подвинули иконку в этом кадре,
                            // останется на предыдущей/стартовой позиции.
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
    // Точечный патч ТОЛЬКО одного метода по имени (а не всех методов типа —
    // так мы в прошлый раз случайно сломали ProcessCompactCells через shared
    // il2cpp body). Postfix ничего не мутирует — только читает дочерние
    // TMP-тексты панели и логирует их, чтобы увидеть реальную структуру UI.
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
    private static readonly (string typeName, string prop)[] Targets =
    {
        ("EFT.ProfileInfo", "Nickname"),
        ("EFT.ProfileInfoDescriptor", "Nickname"),
        ("EFT.DogTagComponentDescriptor", "Nickname"),
        ("EFT.InventoryLogic.DogtagComponent", "Nickname"), // сам предмет-жетон
        ("EFT.ObserverBridge", "Nickname"),
        ("EFT.PlayerBridge", "Nickname"),
        ("JsonType.PlayerInfo", "Nickname"),
        ("ChatShared.ChatRoomMember+MemberInfo", "Nickname"), // чат (вложенный тип — через "+")
        ("ChatShared.UpdatableChatMember+UpdatableChatMemberInfo", "Nickname"), // чат
        // ВЫКИНУЛИ: EFT.NextObservedPlayer.ObservedPlayerView/ObservedPlayerInfoContainer (NickName).
        // По логу подтвердилось — IL2CPP "склеил" этот геттер с внутренним геттером
        // манифеста ассет-бандлов (возвращал 'FileName'/'Crc'/'Dependencies' вместо ника),
        // наша дописка [TEST] портила служебные строки и ронála EFT.AssetsEnvironment
        // с ArgumentNullException. Всю ветку NextObservedPlayer пока не трогаем.
    };

    private static void PatchAllNicknameProperties(Harmony harmony)
    {
        var postfixInfo = typeof(Plugin).GetMethod(nameof(GenericNicknamePostfix), BindingFlags.Static | BindingFlags.NonPublic);

        foreach (var (typeName, propName) in Targets)
        {
            // Резолвим тип по имени СТРОГО в try/catch — если он не найдётся или уронит
            // IL2CppInterop при попытке обернуть его, мы это поймаем и просто пропустим.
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
        }
        if (Plugin.Suffix.Length == 0 || !__result.Contains(Plugin.Suffix))
        {
            Plugin.LastKnownNickname = __result; // сохраняем "сырое" значение до суффикса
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
[HarmonyPatch(typeof(TMPro.TMP_Text), nameof(TMPro.TMP_Text.text), MethodType.Setter)]
internal static class TMP_Text_Set_Patch
{
    private static void Postfix(TMPro.TMP_Text __instance)
    {
        try
        {
            // v1.10.33 — главный выключатель мода.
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
        }
    }
}

// Свой компонент, добавленный в игру через ClassInjector — НЕ патч чужого
// кода, поэтому никаких рисков с shared il2cpp body. Раз в ~0.5с сканирует
// все TMP-тексты сцены (см. Plugin.ScanAllNicknames) — покрывает чат, килфид,
// статистику и главное меню без необходимости патчить каждый экран отдельно.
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
        if (!_didInitialScan && _aliveTime > 5f && !string.IsNullOrEmpty(Plugin.LastKnownNickname))
        {
            _didInitialScan = true;
            Plugin.DiscoverNicknameTexts();
        }
    }
}
