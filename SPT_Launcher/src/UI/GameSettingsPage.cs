using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace SptLauncher;

/// <summary>
/// Настройки самой игры (не лаунчера) — читает и правит напрямую файлы, которые пишет сама EFT при
/// сохранении в своём меню настроек: <c>user\sptSettings\{Graphics,Sound,PostFx,Game,Control}.ini</c>
/// (несмотря на расширение .ini — внутри обычный JSON, см. GameService.GameSettingsDir).
///
/// Подход — ОБЩИЙ (без знания точного смысла/допустимых значений каждого конкретного поля, которых
/// там десятки и они меняются от сборки к сборке): для каждого файла разбираем JSON в DOM
/// (JsonObject), для каждого поля ВЕРХНЕГО уровня, которое является простым значением (bool/число/
/// строка, не вложенный объект/массив), рисуем подходящий виджет (переключатель/число/текст) с текущим
/// значением, и при изменении переписываем файл целиком (меняя только одно поле — остальной JSON,
/// включая вложенные структуры вроде раскладки клавиш, остаётся как было). Вложенные объекты/массивы
/// (разрешение/биндинги клавиш и т.п.) сюда специально не попадают — редактор клавиш отдельная фича.
/// "Version" (служебный номер схемы файла) из редактирования исключён — трогать его нельзя.
/// </summary>
/// <remarks>
/// EN:
/// Settings of the game itself (not the launcher) — reads and edits directly the files that EFT itself writes
/// when saving in its own settings menu: <c>user\sptSettings\{Graphics,Sound,PostFx,Game,Control}.ini</c>
/// (despite the .ini extension — plain JSON inside, see GameService.GameSettingsDir).
///
/// The approach is GENERIC (without knowing the exact meaning/valid values of each specific field, of which
/// there are dozens and they change from build to build): for each file we parse the JSON into a DOM
/// (JsonObject), and for every TOP-level field that is a simple value (bool/number/
/// string, not a nested object/array), we draw a matching widget (toggle/number/text) with its current
/// value, and on change we rewrite the whole file (changing only that one field — the rest of the JSON,
/// including nested structures like the key bindings layout, stays as it was). Nested objects/arrays
/// (resolution/key bindings etc.) are deliberately excluded here — the key binding editor is a separate feature.
/// "Version" (the file schema's internal number) is excluded from editing — it must not be touched.
/// </remarks>
public static class GameSettingsPage
{
    public static Control Build(MainWindow w)
    {
        var dir = GameService.GameSettingsDir(AppState.I.S);
        var host = new ContentControl();
        void Refresh() => host.Content = BuildBody(w, dir, Refresh);
        Refresh();
        return host;
    }

    static Control BuildBody(MainWindow w, string dir, Action refresh)
    {
        var root = new StackPanel { Spacing = 20 };
        root.Children.Add(Ui.Txt(Loc.T("giniHint"), 13, Ui.Muted, wrap: true));
        root.Children.Add(FileSection(w, dir, "Game.ini", Loc.T("giniSectionGame"), refresh));
        root.Children.Add(FileSection(w, dir, "Graphics.ini", Loc.T("giniSectionGraphics"), refresh));
        root.Children.Add(FileSection(w, dir, "Sound.ini", Loc.T("giniSectionSound"), refresh));
        root.Children.Add(FileSection(w, dir, "PostFx.ini", Loc.T("giniSectionPostFx"), refresh));
        root.Children.Add(FileSection(w, dir, "Control.ini", Loc.T("giniSectionControl"), refresh));
        return new ScrollViewer { Content = new Border { Padding = new Thickness(24), Child = root } };
    }

    static Control FileSection(MainWindow w, string dir, string fileName, string title, Action refresh)
    {
        var path = Path.Combine(dir, fileName);
        if (!File.Exists(path))
        {
            // Файл появляется только после того, как игра САМА хоть раз сохранит настройки в своём
            // меню — а человек может захотеть настроить всё ещё ДО первого запуска. У лаунчера зашита
            // заготовка (валидный JSON в том же формате — то, что игра уже умеет читать) на этот
            // случай: создаём из неё, а настоящие значения игрока игра перезапишет при первом же
            // сохранении в её собственном меню, как обычно.
            // EN: The file only appears after the game ITSELF has saved settings at least once in its own
            // menu — but a person may want to configure everything BEFORE the first launch. The launcher has a
            // built-in template (valid JSON in the same format — something the game already knows how to read) for this
            // case: we create the file from it, and the game will overwrite it with the player's real values on its
            // very first save in its own menu, as usual.
            var create = Ui.Btn(Loc.T("giniCreate"), () =>
            {
                try
                {
                    var template = Assets.GetText("gs_" + fileName);
                    if (template == null) { w.Toast(Loc.T("giniSaveErr", fileName, "template missing"), true); return; }
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(path, template);
                    w.Toast(Loc.T("setSaved"));
                    refresh();
                }
                catch (Exception ex) { w.Toast(Loc.T("giniSaveErr", fileName, ex.Message), true); }
            }, accent: true);
            return Section(title, Ui.Txt(Loc.T("giniNotFound", fileName), 13, Ui.Muted, wrap: true), create);
        }

        JsonObject obj;
        try { obj = JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? new JsonObject(); }
        catch (Exception ex) { return Section(title, Ui.Txt(ex.Message, 13, Ui.Danger, wrap: true)); }

        void Save()
        {
            try
            {
                // бэкап оригинала — один раз, перед первой правкой этого файла лаунчером
                // EN: back up the original — once, before the launcher's first edit of this file
                var bak = path + ".bak";
                if (!File.Exists(bak)) File.Copy(path, bak);
                File.WriteAllText(path, obj.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                w.Toast(Loc.T("setSaved"));
            }
            catch (Exception ex) { w.Toast(Loc.T("giniSaveErr", fileName, ex.Message), true); }
        }

        var rows = new List<Control>();
        foreach (var kv in obj.ToList()) // ToList — обходим снимок, Save() ниже может переписать obj[key]
        // EN: ToList — iterate over a snapshot, Save() below can rewrite obj[key]
        {
            var key = kv.Key;
            if (ExcludedFields.Contains(key) || kv.Value is not JsonValue jv) continue;
            var label = Label(key);
            if (jv.TryGetValue<bool>(out var bv))
                rows.Add(BoolRow(label, bv, v => { obj[key] = v; Save(); }));
            else if (jv.TryGetValue<double>(out var dv))
                rows.Add(NumberRow(label, dv, v => { obj[key] = v; Save(); }));
            else if (jv.TryGetValue<string>(out var sv))
            {
                if (KnownToggles.TryGetValue(key, out var tg))
                    rows.Add(ToggleOptionRow(label, sv ?? "", tg.True, tg.False, v => { obj[key] = v; Save(); }));
                else if (KnownOptions.TryGetValue(key, out var opts))
                    rows.Add(EnumRow(label, sv ?? "", opts, v => { obj[key] = v; Save(); }));
                else
                    rows.Add(TextRow(label, sv ?? "", v => { obj[key] = v; Save(); }));
            }
        }
        if (rows.Count == 0) rows.Add(Ui.Txt(Loc.T("giniNoEditable"), 13, Ui.Muted, wrap: true));
        return Section(title, rows.ToArray());
    }

    // Имена полей в этих файлах — обычные термины из меню графики/звука/управления самой игры (не
    // придуманные нами), поэтому их можно надёжно перевести по словарю ниже. А вот ДОПУСТИМЫЕ ЗНАЧЕНИЯ
    // строковых полей (например, какие именно строки принимает CloudsQuality) мы не переводим и не
    // валидируем — там гадать не стоит, это осталось как есть (TextRow показывает сырую строку).
    // Поля, которые показывать не нужно: "Version" — служебный номер схемы файла (трогать нельзя),
    // "SelectedMemberCategory" — категория аккаунта/издание, отсюда реально не меняется, "Тип
    // уведомлений" / "Тип соединения" / "Область подсветки предметов" (NotificationTransportType /
    // ConnectionType / HighlightScope) и "InApplyDisplaySettingsProcess" — всё по просьбе пользователя.
    // EN: Field names in these files are the regular terms from the game's own graphics/sound/controls menu (not
    // made up by us), so they can reliably be translated via the dictionary below. The VALID VALUES of
    // string fields (e.g. exactly which strings CloudsQuality accepts), however, are not translated or
    // validated — guessing there isn't worth it, so it's left as-is (TextRow shows the raw string).
    // Fields that shouldn't be shown: "Version" — the file schema's internal number (must not be touched),
    // "SelectedMemberCategory" — account category/edition, isn't actually changed from here, "Notification
    // type" / "Connection type" / "Item highlight scope" (NotificationTransportType /
    // ConnectionType / HighlightScope) and "InApplyDisplaySettingsProcess" — all per the user's request.
    static readonly HashSet<string> ExcludedFields = new()
    {
        "Version", "SelectedMemberCategory", "InApplyDisplaySettingsProcess",
        "NotificationTransportType", "ConnectionType", "HighlightScope",
    };

    // Строковые поля, которые на деле — простое "вкл/выкл" (две строки-значения), просто сериализуются
    // не булевым true/false, а словами "Enabled"/"Disabled" — по просьбе пользователя показываем их
    // переключателем (как настоящий bool, например MalfunctionVisability), а не текстом/списком, но
    // при сохранении всё равно пишем правильную СТРОКУ, а не true/false: тип поля в файле игры менять
    // нельзя, иначе она может не суметь его прочитать и сбросить значение на дефолт.
    // EN: String fields that are actually a simple "on/off" (two string values), simply serialized
    // not as boolean true/false, but as the words "Enabled"/"Disabled" — per the user's request we show them
    // as a toggle (like a real bool, e.g. MalfunctionVisability), not as text/a list, but
    // on save we still write the correct STRING, not true/false: the field's type in the game's file must not
    // be changed, otherwise the game might fail to read it and reset the value to default.
    static readonly Dictionary<string, (string True, string False)> KnownToggles = new()
    {
        ["QuestItemNotificationMode"] = ("Enabled", "Disabled"),
        ["QuestItemSearchMode"] = ("Enabled", "Disabled"),
    };

    static readonly Dictionary<string, (string Ru, string En)> KnownFields = new()
    {
        // Game.ini
        ["Language"] = ("Язык", "Language"),
        ["QuickSlotsVisibility"] = ("Видимость быстрых слотов", "Quick slots visibility"),
        ["StaminaVisibility"] = ("Видимость шкалы выносливости", "Stamina bar visibility"),
        ["HealthVisibility"] = ("Видимость здоровья", "Health visibility"),
        ["HealthColor"] = ("Цвет индикатора здоровья", "Health indicator color"),
        ["FieldOfView"] = ("Угол обзора (FOV)", "Field of view (FOV)"),
        ["HeadBobbing"] = ("Тряска камеры при ходьбе", "Head bobbing"),
        ["AutoEmptyWorkingSet"] = ("Автоочистка памяти процесса", "Auto-empty working set"),
        ["SetAffinityToLogicalCores"] = ("Привязка к логическим ядрам CPU", "Set CPU core affinity"),
        ["EnableHideoutPreload"] = ("Предзагрузка схрона", "Hideout preload"),
        ["StreamerModeEnabled"] = ("Режим стримера", "Streamer mode"),
        ["BlockGroupInvites"] = ("Блокировать приглашения в группу", "Block group invites"),
        ["ItemQuickUseMode"] = ("Режим быстрого использования предметов", "Item quick-use mode"),
        ["PriorityWindowMode"] = ("Приоритет процесса", "Process priority"),
        ["AutoVaultingMode"] = ("Авто-перелезание", "Auto vaulting"),
        ["ContinuousHealMode"] = ("Непрерывное лечение", "Continuous heal"),
        ["QuestItemNotificationMode"] = ("Уведомления о квестовых предметах", "Quest item notifications"),
        ["QuestItemSearchMode"] = ("Поиск квестовых предметов", "Quest item search"),
        ["WishlistNotificationsType"] = ("Уведомления списка желаний", "Wishlist notifications"),
        ["AutoAddToWishlist"] = ("Автодобавление в список желаний", "Auto-add to wishlist"),
        ["MalfunctionVisability"] = ("Индикация неисправности оружия", "Weapon malfunction indicator"),
        ["TradingIntermediateScreen"] = ("Промежуточный экран торговли", "Trading intermediate screen"),
        ["SpectatingEnable"] = ("Разрешить наблюдение за игроком", "Allow spectating"),
        ["RagfairLinesCount"] = ("Строк на Барахолке", "Flea market lines count"),
        ["EnvironmentUiType"] = ("Оформление интерфейса (сезонное)", "Environment UI type"),
        ["TacticalInputMode"] = ("Режим тактических клавиш", "Tactical input mode"),
        // Graphics.ini
        ["ShadowsQuality"] = ("Качество теней", "Shadows quality"),
        ["TextureQuality"] = ("Качество текстур", "Texture quality"),
        ["CloudsQuality"] = ("Качество облаков", "Clouds quality"),
        ["VSync"] = ("Вертикальная синхронизация (VSync)", "Vertical sync (VSync)"),
        ["LobbyFramerate"] = ("FPS в лобби/меню", "Lobby/menu framerate"),
        ["GameFramerate"] = ("Лимит FPS в игре", "In-game framerate limit"),
        ["DisableGameFramerateLimit"] = ("Без лимита FPS в игре", "Disable in-game framerate limit"),
        ["SuperSampling"] = ("Суперсэмплинг", "Supersampling"),
        ["AnisotropicFiltering"] = ("Анизотропная фильтрация", "Anisotropic filtering"),
        ["OverallVisibility"] = ("Дальность прорисовки", "Draw distance"),
        ["LodBias"] = ("Детализация объектов (LOD)", "Level of detail (LOD) bias"),
        ["MipStreamingBufferSize"] = ("Размер буфера текстур (MIP)", "Texture streaming buffer size"),
        ["MipStreamingIOCount"] = ("Потоков подгрузки текстур", "Texture streaming IO count"),
        ["Ssao"] = ("Затенение (SSAO)", "Ambient occlusion (SSAO)"),
        ["Sharpen"] = ("Резкость", "Sharpen"),
        ["SSR"] = ("Отражения экранного пространства (SSR)", "Screen-space reflections (SSR)"),
        ["AntiAliasing"] = ("Сглаживание", "Anti-aliasing"),
        ["NVidiaReflex"] = ("NVIDIA Reflex", "NVIDIA Reflex"),
        ["HighQualityFog"] = ("Качественный туман", "High-quality fog"),
        ["GrassShadow"] = ("Тени от травы", "Grass shadows"),
        ["ChromaticAberrations"] = ("Хроматические аберрации", "Chromatic aberration"),
        ["Noise"] = ("Шум/зернистость", "Film grain / noise"),
        ["ZBlur"] = ("Размытие в движении (Z-blur)", "Motion blur (Z-blur)"),
        ["AreaLightsInstancing"] = ("Инстансинг источников света", "Area lights instancing"),
        ["HighQualityColor"] = ("Качественная цветопередача", "High-quality color"),
        ["SdTarkovStreets"] = ("Улицы Таркова (SD)", "Streets of Tarkov (SD)"),
        ["VolumetricLight"] = ("Объёмный свет", "Volumetric light"),
        ["DLSSMode"] = ("Режим DLSS", "DLSS mode"),
        ["DLSSEnabled"] = ("DLSS включён", "DLSS enabled"),
        ["FSR2Mode"] = ("Режим FSR2", "FSR2 mode"),
        ["FSR2Enabled"] = ("FSR2 включён", "FSR2 enabled"),
        ["FSR3Mode"] = ("Режим FSR3", "FSR3 mode"),
        ["FSR3Enabled"] = ("FSR3 включён", "FSR3 enabled"),
        ["DLSSPreset"] = ("Пресет DLSS", "DLSS preset"),
        ["ShadowDistance"] = ("Дальность теней", "Shadow distance"),
        ["SuperSamplingFactor"] = ("Коэффициент суперсэмплинга", "Supersampling factor"),
        // Sound.ini
        ["OverallVolume"] = ("Общая громкость", "Overall volume"),
        ["InterfaceVolume"] = ("Громкость интерфейса", "Interface volume"),
        ["ChatVolume"] = ("Громкость чата", "Chat volume"),
        ["MusicVolume"] = ("Громкость музыки", "Music volume"),
        ["MenuAmbientVolume"] = ("Громкость фона меню", "Menu ambient volume"),
        ["HideoutVolume"] = ("Громкость в схроне", "Hideout volume"),
        ["MusicOnRaidEnd"] = ("Музыка по окончании рейда", "Music on raid end"),
        ["VoipEnabled"] = ("Голосовой чат включён", "Voice chat enabled"),
        ["VoipDevice"] = ("Устройство микрофона", "Microphone device"),
        ["VoiceChatVolume"] = ("Громкость голосового чата", "Voice chat volume"),
        ["MicrophoneSensitivity"] = ("Чувствительность микрофона", "Microphone sensitivity"),
        ["DenoiseAmount"] = ("Шумоподавление микрофона", "Microphone denoise amount"),
        // PostFx.ini
        ["EnablePostFx"] = ("Пост-эффекты включены", "Post effects enabled"),
        ["Brightness"] = ("Яркость", "Brightness"),
        ["Saturation"] = ("Насыщенность", "Saturation"),
        ["Clarity"] = ("Чёткость", "Clarity"),
        ["Colorfulness"] = ("Цветность", "Colorfulness"),
        ["LumaSharpen"] = ("Резкость (LumaSharpen)", "Sharpen (LumaSharpen)"),
        ["AdaptiveSharpen"] = ("Адаптивная резкость", "Adaptive sharpen"),
        ["ColorFilterType"] = ("Цветовой фильтр", "Color filter"),
        ["Intensity"] = ("Интенсивность фильтра", "Filter intensity"),
        ["ColorBlindnessType"] = ("Тип дальтонизма", "Color blindness type"),
        ["ColorBlindnessIntensity"] = ("Интенсивность коррекции дальтонизма", "Color blindness correction intensity"),
        // Control.ini (только скаляры — мышь)
        // EN: Control.ini (scalars only — mouse)
        ["InvertedXAxis"] = ("Инверсия оси X", "Inverted X axis"),
        ["InvertedYAxis"] = ("Инверсия оси Y", "Inverted Y axis"),
        ["MouseSensitivity"] = ("Чувствительность мыши", "Mouse sensitivity"),
        ["MouseAimingSensitivity"] = ("Чувствительность прицеливания", "Aiming sensitivity"),
        ["DoubleClickTimeout"] = ("Таймаут двойного клика", "Double-click timeout"),
        ["OpticSensitivity"] = ("Чувствительность в прицеле", "Optic sensitivity"),
    };

    // Готовые варианты для строковых полей — вместо свободного текста. В отличие от KnownFields выше
    // (имена полей — просто обычные термины), тут нельзя переводить/подбирать на глаз: неверно
    // написанная строка просто тихо не применится. Поэтому список — по скриншотам реального
    // выпадающего меню из игры пользователя (RU-клиент), сопоставленным с текущим значением в его же
    // JSON-файле (там, где строка из файла видна в выбранном пункте меню — сомнений в сопоставлении
    // нет). Там, где скриншота не было или сопоставление не железное (помечено ниже), поле оставлено
    // обычным текстом — лучше честно "не знаю", чем сломанное значение без возможности понять почему.
    // Общие для Always/OnChange-визуализации (QuickSlots/StaminaVisibility/HealthVisibility — три поля
    // с одинаковым текущим значением "Always" и, судя по всему, общим типом в игре).
    // EN: Ready-made options for string fields — instead of free text. Unlike KnownFields above
    // (where field names are just regular terms), here translating/guessing by eye isn't safe: an incorrectly
    // written string will simply silently fail to apply. So the list is based on screenshots of the user's actual
    // in-game dropdown menu (RU client), matched against the current value in their own
    // JSON file (where the string from the file is visible in the selected menu item — there's no doubt about the
    // match). Where there was no screenshot or the match isn't rock-solid (marked below), the field is left
    // as plain text — honestly saying "don't know" is better than a broken value with no way to understand why.
    // Shared for Always/OnChange-style visualization (QuickSlots/StaminaVisibility/HealthVisibility — three fields
    // with the same current value "Always" and, apparently, a shared type in the game).
    static readonly (string Value, string Ru, string En)[] VisibilityOpts =
    {
        ("Auto", "Автоматически", "Auto"), ("Always", "Всегда показывать", "Always show"), ("Never", "Всегда скрывать", "Always hide"),
    };
    static readonly (string Value, string Ru, string En)[] OffLowMedHighUltra =
    {
        ("Off", "выкл", "Off"), ("Low", "низкое", "Low"), ("Medium", "среднее", "Medium"), ("High", "высокое", "High"), ("Ultra", "ультра", "Ultra"),
    };
    // DLSS/FSR2/FSR3 — тот же набор пунктов в меню для всех трёх (скриншоты совпадают один в один);
    // "Balanced"/"UltraPerformance" — это официальные названия режимов NVIDIA DLSS, а не наша догадка.
    // EN: DLSS/FSR2/FSR3 — the same set of menu items for all three (screenshots match exactly);
    // "Balanced"/"UltraPerformance" are official NVIDIA DLSS mode names, not our guess.
    static readonly (string Value, string Ru, string En)[] UpscalerOpts =
    {
        ("Off", "выкл", "Off"), ("Quality", "качество", "Quality"), ("Balanced", "баланс", "Balanced"),
        ("Performance", "производительность", "Performance"), ("UltraPerformance", "макс. производительность", "Ultra performance"),
    };
    static readonly Dictionary<string, (string Value, string Ru, string En)[]> KnownOptions = new()
    {
        ["QuickSlotsVisibility"] = VisibilityOpts,
        ["StaminaVisibility"] = VisibilityOpts,
        ["HealthVisibility"] = VisibilityOpts,
        ["ItemQuickUseMode"] = new[]
        {
            ("Disabled", "Отключено", "Disabled"),
            ("InRaidOnly", "Только в рейде", "In raid only"), // по шаблону InRaidAndInLobby ниже — средний вариант не проверен напрямую
            // EN: following the InRaidAndInLobby pattern below — the middle option isn't directly verified
            ("InRaidAndInLobby", "В рейде и схроне", "In raid and in hideout"),
        },
        ["ContinuousHealMode"] = new[] { ("Disabled", "Отключено", "Disabled"), ("Enabled", "Включено", "Enabled") },
        ["CloudsQuality"] = new[] { ("Low", "низкое", "Low"), ("Medium", "среднее", "Medium"), ("High", "высокое", "High") },
        ["AntiAliasing"] = new[]
        {
            ("Off", "выкл", "Off"), ("FXAA", "FXAA", "FXAA"), ("TAA", "TAA", "TAA"), ("TAA_High", "TAA Выс.", "TAA High"),
        },
        ["VolumetricLight"] = OffLowMedHighUltra,
        ["SSR"] = OffLowMedHighUltra,
        ["DLSSMode"] = UpscalerOpts,
        ["FSR2Mode"] = UpscalerOpts,
        ["FSR3Mode"] = UpscalerOpts,
        ["AnisotropicFiltering"] = new[]
        {
            ("Disable", "выкл", "Disable"),
            ("TexturesOnly", "только текстуры", "Textures only"), // не проверено напрямую — лучшая догадка по смыслу пункта меню
            // EN: not directly verified — a best guess based on the menu item's meaning
            ("Enable", "вкл", "Enable"), // тоже не проверено напрямую
            // EN: also not directly verified
        },
        ["ColorBlindnessType"] = new[]
        {
            ("None", "Выключено", "None"), ("Deuteranopia", "Дейтеранопия", "Deuteranopia"),
            ("Tritanopia", "Тританопия", "Tritanopia"), ("Protanopia", "Протанопия", "Protanopia"),
        },
        // Имена фильтров — собственные названия (как есть, без перевода), по скриншоту списка из игры;
        // список мог быть прокручен не до конца — если нужного варианта нет, это не вся правда, а то,
        // что попало на скриншоты.
        // EN: Filter names are proper names (as-is, untranslated), taken from a screenshot of the in-game list;
        // the list may not have been scrolled all the way — if the needed option is missing, this isn't the whole
        // truth, just what made it into the screenshots.
        ["ColorFilterType"] = new[]
        {
            "None", "K506", "Zabid", "Cognac", "Edwards", "Cheese", "LateGoose", "Bread", "Montreal", "Feather",
            "Jason", "Fahrenheit", "Owl", "Chillwave", "Albert", "Bayswater", "Atlanta", "Felicity", "Stefano",
            "Boost", "Emilia", "Doze", "Clifden", "Blender", "Tokyo", "Walk", "Olive", "Hotshot",
        }.Select(v => (v, v == "None" ? "Нет" : v, v == "None" ? "None" : v)).ToArray(),
    };

    // Для известных полей — перевод по словарю выше; для неизвестных (на случай, если новая версия
    // SPT добавит поле, которого здесь ещё нет) — просто "GameFramerate" -> "Game Framerate", чтобы
    // страница не ломалась и не показывала пустых подписей.
    // EN: For known fields — a translation from the dictionary above; for unknown ones (in case a new version
    // of SPT adds a field that isn't here yet) — simply "GameFramerate" -> "Game Framerate", so
    // the page doesn't break and doesn't show empty labels.
    static string Label(string key) => KnownFields.TryGetValue(key, out var t)
        ? (Loc.Lang == "ru" ? t.Ru : t.En)
        : Regex.Replace(key, "(?<=[a-z0-9])(?=[A-Z])", " ");

    static Control BoolRow(string label, bool value, Action<bool> onChange)
    {
        var sw = new ToggleSwitch { IsChecked = value, OnContent = "", OffContent = "" };
        sw.IsCheckedChanged += (_, _) => onChange(sw.IsChecked == true);
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 3) };
        var l = Ui.Txt(label, 14, wrap: true); l.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(l);
        Grid.SetColumn(sw, 1); g.Children.Add(sw);
        return g;
    }

    static Control NumberRow(string label, double value, Action<double> onChange)
    {
        var whole = Math.Abs(value - Math.Round(value)) < 1e-9;
        var nud = new NumericUpDown
        {
            Value = (decimal)value, Increment = whole ? 1 : 0.1m, FormatString = "0.####",
            Width = 140, VerticalAlignment = VerticalAlignment.Center,
        };
        nud.ValueChanged += (_, _) => { if (nud.Value.HasValue) onChange((double)nud.Value.Value); };
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 3) };
        var l = Ui.Txt(label, 14, wrap: true); l.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(l);
        Grid.SetColumn(nud, 1); g.Children.Add(nud);
        return g;
    }

    // Выглядит как обычный переключатель (ToggleSwitch), но вместо булева true/false пишет одну из
    // двух строк (trueValue/falseValue) — для строковых полей, которые по смыслу "вкл/выкл", но в
    // файле хранятся не как bool. См. KnownToggles.
    // EN: Looks like a regular toggle (ToggleSwitch), but instead of a boolean true/false writes one of
    // two strings (trueValue/falseValue) — for string fields that are semantically "on/off" but in the
    // file are not stored as a bool. See KnownToggles.
    static Control ToggleOptionRow(string label, string current, string trueValue, string falseValue, Action<string> onChange)
    {
        var sw = new ToggleSwitch { IsChecked = current == trueValue, OnContent = "", OffContent = "" };
        sw.IsCheckedChanged += (_, _) => onChange(sw.IsChecked == true ? trueValue : falseValue);
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 3) };
        var l = Ui.Txt(label, 14, wrap: true); l.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(l);
        Grid.SetColumn(sw, 1); g.Children.Add(sw);
        return g;
    }

    static Control EnumRow(string label, string current, (string Value, string Ru, string En)[] options, Action<string> onChange)
    {
        var values = options.Select(o => o.Value).ToList();
        var items = options.Select(o => Loc.Lang == "ru" ? o.Ru : o.En).ToList();
        var idx = values.FindIndex(v => v == current);
        // текущее значение не входит в список (новая версия игры добавила вариант, которого тут ещё
        // нет, или наша догадка про один из пунктов ошибочна) — не скрываем это молча, а добавляем
        // реальное значение первым пунктом, иначе человек не поймёт, что у него выбрано на самом деле.
        // EN: the current value isn't in the list (a new game version added an option that isn't here
        // yet, or our guess about one of the items is wrong) — we don't silently hide this, we add
        // the actual value as the first item, otherwise the person won't understand what's really selected.
        if (idx < 0 && current.Length > 0) { values.Insert(0, current); items.Insert(0, current); idx = 0; }
        var combo = new ComboBox { ItemsSource = items, SelectedIndex = idx, MinWidth = 190, HorizontalAlignment = HorizontalAlignment.Right };
        combo.SelectionChanged += (_, _) => { if (combo.SelectedIndex >= 0) onChange(values[combo.SelectedIndex]); };
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 3) };
        var l = Ui.Txt(label, 14, wrap: true); l.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(l);
        Grid.SetColumn(combo, 1); g.Children.Add(combo);
        return g;
    }

    static Control TextRow(string label, string value, Action<string> onChange)
    {
        var tb = new TextBox { Text = value, Width = 220, VerticalAlignment = VerticalAlignment.Center };
        tb.LostFocus += (_, _) => { if (tb.Text != value) onChange(tb.Text ?? ""); };
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 3) };
        var l = Ui.Txt(label, 14, wrap: true); l.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(l);
        Grid.SetColumn(tb, 1); g.Children.Add(tb);
        return g;
    }

    static Control Section(string title, params Control[] items)
    {
        var p = new StackPanel { Spacing = 10 };
        p.Children.Add(Ui.Txt(title.ToUpperInvariant(), 13, Ui.Accent, bold: true));
        foreach (var i in items) p.Children.Add(i);
        return Ui.Card(p);
    }
}
