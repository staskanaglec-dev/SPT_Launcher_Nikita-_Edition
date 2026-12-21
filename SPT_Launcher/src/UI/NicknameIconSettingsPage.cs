using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using System.Globalization;

namespace SptLauncher;

/// <summary>Полноценная страница настроек клиентского мода NicknameIcon (BepInEx/plugins/NicknameIcon.dll),
/// пришедшая на смену модальному окну NicknameIconSettingsDialog — братану неудобно было работать во
/// всплывающем окошке. Читает/пишет тот же .cfg (BepInEx/config/com.stas.nicknameicon.cfg, см.
/// BepInExConfig) и показывает то же живое превью (один в один формулы из Plugin.cs:
/// AnimateTrackedNicknames), но теперь как обычная вкладка контента (Navigate), с кнопкой "Назад"
/// к тому месту, откуда открыли (вкладка "Моды" или страница профиля) — см. вызовы
/// MainWindow.ShowNicknameIconSettings в ModsPage/ProfilePage.</summary>
/// <remarks>EN: Full-fledged settings page for the NicknameIcon client mod (BepInEx/plugins/NicknameIcon.dll),
/// replacing the NicknameIconSettingsDialog modal window — the bro found it inconvenient to work in a
/// popup window. Reads/writes the same .cfg (BepInEx/config/com.stas.nicknameicon.cfg, see
/// BepInExConfig) and shows the same live preview (formulas ported 1:1 from Plugin.cs:
/// AnimateTrackedNicknames), but now as an ordinary content tab (Navigate), with a "Back" button
/// to the place it was opened from (the "Mods" tab or the profile page) — see the calls to
/// MainWindow.ShowNicknameIconSettings in ModsPage/ProfilePage.</remarks>
public static class NicknameIconSettingsPage
{
    const string Guid = "com.stas.nicknameicon";

    public static Control Build(MainWindow w, string gameDir, Action back)
    {
        var path = Path.Combine(gameDir, "BepInEx", "config", Guid + ".cfg");
        if (!File.Exists(path))
        {
            return new StackPanel
            {
                Spacing = 16,
                Children =
                {
                    Ui.Title(Loc.T("niTitle"), Ui.Btn(Loc.T("back"), back)),
                    Ui.Txt(Loc.T("niCfgMissing", path), 14, Ui.Danger, wrap: true),
                },
            };
        }

        var cfg = BepInExConfig.Parse(path);

        var suffix = Dialogs.Input("", BepInExConfig.GetString(cfg, "General", "Suffix", " [TEST]"));
        // v1.10.24 — Стасян поймал баг: геттеры Nickname, которые патчит мод, глобальные —
        // срабатывают для ЛЮБОГО профиля в игре, включая ботов. Перед стартом рейда игра
        // генерирует десятки ботов подряд, и собственный ник игрока на экране на секунду
        // подменялся именем бота. Если тут вписать настоящий ник — мод сравнивает с ним и
        // больше никогда не перепутает с ботом.
        // EN: v1.10.24 — Stasyan caught a bug: the Nickname getters the mod patches are global —
        // they fire for ANY profile in the game, including bots. Before a raid starts, the game
        // generates dozens of bots in a row, and the player's own nickname on screen would briefly
        // get swapped for a bot's name. If the real nickname is entered here, the mod compares against it
        // and will never again confuse it with a bot's.
        var playerNickname = Dialogs.Input("", BepInExConfig.GetString(cfg, "General", "PlayerNickname", ""));

        // v1.9.0 — вместо двух независимых переключателей Rainbow/Pulse: отдельно РЕЖИМ ЦВЕТА
        // (один цвет / градиент / по буквам, список цветов) и отдельно СТИЛЬ АНИМАЦИИ (который
        // крутит этот цвет или размер во времени) — как на референсном скриншоте.
        // EN: v1.9.0 — instead of two independent Rainbow/Pulse toggles: a separate COLOR MODE
        // (single color / gradient / per-letter, a color list) and a separate ANIMATION STYLE (which
        // cycles that color or size over time) — as on the reference screenshot.
        var colorModeValue = BepInExConfig.GetString(cfg, "Color", "Mode", "Single");
        var colorsList = new List<Color>();
        foreach (var part in BepInExConfig.GetString(cfg, "Color", "Colors", "FFFFFF").Split(','))
        {
            var p = part.Trim();
            if (p.Length == 0) continue;
            try { colorsList.Add(Color.Parse("#" + p.TrimStart('#'))); } catch { /* пропускаем битую запись */ }
            /* EN: skip a corrupted entry */
        }
        if (colorsList.Count == 0) colorsList.Add(Colors.White);
        var selectedSwatch = 0;

        var nickColorView = new ColorView
        {
            Color = colorsList[0],
            IsAlphaVisible = false,
            IsColorPaletteVisible = true,
            IsColorComponentsVisible = true,
            IsColorSpectrumVisible = true,
            HsvColor = colorsList[0].ToHsv(),
            Width = 340,
        };

        // v1.10.33 — Стасян попросил кнопку "выключить мод полностью" прямо на этой же
        // вкладке (см. Plugin.ModEnabled — гейтит все хот-пасы мода в Plugin.cs).
        // EN: v1.10.33 — Stasyan asked for a "disable the mod entirely" button right on this same
        // tab (see Plugin.ModEnabled — gates all the mod's hot-paths in Plugin.cs).
        var modEnabledOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "General", "Enabled", true), OnContent = "", OffContent = "" };

        var animStyleValue = BepInExConfig.GetString(cfg, "Animation", "Style", "Rainbow");
        var animateOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Animation", "Animate", true), OnContent = "", OffContent = "" };
        var animSpeed = new Slider { Minimum = 0.05, Maximum = 3, Value = BepInExConfig.GetFloat(cfg, "Animation", "SpeedStepsPerSec", 0.3f), MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var reverseAnim = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Animation", "Reverse", false), OnContent = "", OffContent = "" };

        var outlineOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Outline", "Enabled", true), OnContent = "", OffContent = "" };
        var outlineWidth = new Slider { Minimum = 0, Maximum = 100, Value = BepInExConfig.GetFloat(cfg, "Outline", "Width", 0.2f) * 100, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var outlineAlpha = new Slider { Minimum = 0, Maximum = 100, Value = BepInExConfig.GetFloat(cfg, "Outline", "Alpha", 0.85f) * 100, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };

        // v1.10.0 — братан попросил "всё": добавляем оставшиеся эффекты из референса
        // (Glow/Shadow/Italic), рядом с уже существующей обводкой.
        // EN: v1.10.0 — the bro asked for "everything": adding the remaining effects from the reference
        // (Glow/Shadow/Italic), next to the outline that already existed.
        var glowOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Glow", "Enabled", false), OnContent = "", OffContent = "" };
        var glowAlpha = new Slider { Minimum = 0, Maximum = 100, Value = BepInExConfig.GetFloat(cfg, "Glow", "Alpha", 0.6f) * 100, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };

        var shadowOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Shadow", "Enabled", false), OnContent = "", OffContent = "" };
        var shadowAlpha = new Slider { Minimum = 0, Maximum = 100, Value = BepInExConfig.GetFloat(cfg, "Shadow", "Alpha", 0.6f) * 100, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var shadowOffsetX = new Slider { Minimum = -3, Maximum = 3, Value = BepInExConfig.GetFloat(cfg, "Shadow", "OffsetX", 1f), MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var shadowOffsetY = new Slider { Minimum = -3, Maximum = 3, Value = BepInExConfig.GetFloat(cfg, "Shadow", "OffsetY", -1f), MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };

        var italicOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Italic", "Enabled", false), OnContent = "", OffContent = "" };

        var iconOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Icon", "Enabled", true), OnContent = "", OffContent = "" };
        var iconSyncColor = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Icon", "SyncColorWithText", true), OnContent = "", OffContent = "" };
        // v1.9.0 — IconSize теперь абсолютный итоговый размер в пикселях (не относительный
        // множитель исходного значка) — диапазон расширен, чтобы "максимальный" реально
        // ощущался максимальным, а не упирался в размер нативного значка уровня.
        // EN: v1.9.0 — IconSize is now an absolute final size in pixels (not a relative
        // multiplier of the original icon) — the range is widened so "maximum" actually
        // feels maximum, instead of being capped by the native level icon's size.
        var iconScale = new Slider { Minimum = 50, Maximum = 300, Value = BepInExConfig.GetFloat(cfg, "Icon", "ScaleMultiplier", 1f) * 100, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var iconSize = new Slider { Minimum = 10, Maximum = 120, Value = BepInExConfig.GetFloat(cfg, "Icon", "SizePixels", 48f), MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var iconFileName = BepInExConfig.GetString(cfg, "Icon", "FileName", "6a69cb535f87600b9a0fe43f.png");
        // v1.10.3 — "эффекты как тут" (референс: кнопки None/Pulse/Glow/Flip/Float под плиткой значков).
        // EN: v1.10.3 — "effects like here" (reference: None/Pulse/Glow/Flip/Float buttons under the icon tile).
        var iconEffectValue = BepInExConfig.GetString(cfg, "Icon", "Effect", "None");
        // v1.10.19 — старый .cfg мог сохранить ещё значение "Glitch" (так эффект назывался
        // до переименования в Spin) — без этой подмены пилюля осталась бы без выделения и
        // эффект вообще бы не применялся, пока братан не перевыберет его руками.
        // EN: v1.10.19 — an old .cfg could still have the value "Glitch" saved (that's what the effect was
        // called before it was renamed to Spin) — without this substitution the pill would end up with no
        // selection highlighted, and the effect wouldn't be applied at all until the bro reselected it by hand.
        if (iconEffectValue == "Glitch") iconEffectValue = "Spin";
        // v1.10.21 — братан попросил регулировку скорости эффектов значка (Pulse/Float/Spin/Glow),
        // отдельно от скорости анимации текста.
        // EN: v1.10.21 — the bro asked for a speed control for icon effects (Pulse/Float/Spin/Glow),
        // separate from the text animation speed.
        var iconEffectSpeed = new Slider { Minimum = 0.1, Maximum = 5, Value = BepInExConfig.GetFloat(cfg, "Icon", "EffectSpeed", 1f), MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        // v1.10.17 — братан попросил добавить значки ачивок и свою картинку, не только
        // seasonal-perks. IconSource переключает, из какой папки берётся iconFileName
        // (Seasonal/Achievement — цветные папки игры, не нужно ничего докачивать) либо
        // используется своя картинка (Custom, путь — iconCustomPath, копия лежит рядом с
        // .cfg, НЕ показываем этот путь в меню — только превью и имя файла).
        // EN: v1.10.17 — the bro asked to add achievement icons and a custom image, not just
        // seasonal-perks. IconSource switches which folder iconFileName is taken from
        // (Seasonal/Achievement — the game's own colored folders, nothing extra to download) or
        // a custom image is used instead (Custom, path — iconCustomPath, a copy lives next to
        // the .cfg; we do NOT show this path in the menu — only the preview and the file name).
        var iconSourceValue = BepInExConfig.GetString(cfg, "Icon", "Source", "Seasonal");
        var iconCustomPath = BepInExConfig.GetString(cfg, "Icon", "CustomPath", "");
        bool IsTintableSource() => iconSourceValue == "Seasonal";

        // Полноценный выбор цвета (спектр + хекс + RGB), а не просто текстовое поле hex —
        // братан прислал скриншот ровно такого пикера; это он и есть (Avalonia.Controls.ColorPicker,
        // встроенный прямо в страницу, без всплывающего флайаута).
        // EN: A full-fledged color picker (spectrum + hex + RGB), not just a plain hex text field —
        // the bro sent a screenshot of exactly this kind of picker; this is it (Avalonia.Controls.ColorPicker,
        // embedded directly in the page, no popup flyout).
        var startColorHex = BepInExConfig.GetString(cfg, "Icon", "Color", "FFFFFF");
        Color startColor;
        try { startColor = Color.Parse("#" + startColorHex.TrimStart('#')); } catch { startColor = Colors.White; }
        var iconColorView = new ColorView
        {
            Color = startColor,
            IsAlphaVisible = false,
            IsColorPaletteVisible = true,
            IsColorComponentsVisible = true,
            IsColorSpectrumVisible = true,
            HsvColor = startColor.ToHsv(),
            Width = 340,
        };

        // ---------- живое превью: те же формулы, что в Plugin.AnimateTrackedNicknames/SetupOutline ----------
        // EN: ---------- live preview: the same formulas as in Plugin.AnimateTrackedNicknames/SetupOutline ----------
        var previewName = AppState.I.Active?.Nickname;
        if (string.IsNullOrWhiteSpace(previewName)) previewName = "Tutor";

        var previewHost = new Canvas { Width = 260, Height = 44, ClipToBounds = false };
        // v1.10.33 — Стасян: "эффект свечения работает ужасно, и не только в превью". Старое
        // превью рисовало "свечение" 4 диагональными копиями текста (ХАК под блюр) — грубое
        // приближение, непохожее на то, что теперь реально делает мод (см. CreateTextGlowChild
        // в Plugin.cs — один мягкий слой процедурного радиального градиента позади текста).
        // Меняю превью на тот же приём: один Border с радиальным градиентом, без резких
        // ступенек/разрывов, как у ореола значка (iconGlowOuter) — и выглядит мягко, и
        // соответствует реальному поведению мода 1:1.
        // EN: v1.10.33 — Stasyan: "the glow effect works terribly, and not just in the preview". The old
        // preview drew "glow" as 4 diagonal copies of the text (a blur hack) — a rough
        // approximation, unlike what the mod actually does now (see CreateTextGlowChild
        // in Plugin.cs — one soft layer of a procedural radial gradient behind the text).
        // Changing the preview to the same trick: a single Border with a radial gradient, with no sharp
        // steps/breaks, like the icon's halo (iconGlowOuter) — it both looks soft, and
        // matches the mod's real behavior 1:1.
        var textGlow = new Border
        {
            CornerRadius = new CornerRadius(999),
            IsHitTestVisible = false,
            IsVisible = false,
        };
        previewHost.Children.Add(textGlow);
        var shadowBlock = Ui.Txt("", 22, Brushes.Black, bold: true);
        previewHost.Children.Add(shadowBlock);
        var outlineBlocks = new TextBlock[8];
        for (var i = 0; i < 8; i++)
        {
            var tb = Ui.Txt("", 22, Brushes.Black, bold: true);
            outlineBlocks[i] = tb;
            previewHost.Children.Add(tb);
        }
        // v1.10.33 — Стасян: "окно образца некорректно показывает... в режиме глитча просто
        // моргает разными цветами". Так и было: раньше весь ник рисовался ОДНИМ TextBlock с
        // ОДНИМ Foreground на всю строку — отсюда "мигание целиком" вместо того, что реально
        // происходит в игре (см. Plugin.BuildColoredNickname: РОВНО ОДНА буква дёргается/меняет
        // цвет за раз, остальные стоят на месте). Заменяю один TextBlock на СТРОКУ отдельных
        // TextBlock-ов, по одному на букву — тогда можно красить и сдвигать (RenderTransform)
        // каждую букву отдельно, один в один как в моде.
        // EN: v1.10.33 — Stasyan: "the sample window shows it incorrectly... in glitch mode it just
        // flickers through different colors". That's exactly what was happening: previously the whole nickname
        // was drawn with ONE TextBlock with ONE Foreground for the entire line — hence "flickering as a whole"
        // instead of what actually happens in-game (see Plugin.BuildColoredNickname: EXACTLY ONE letter jitters/changes
        // color at a time, the rest stay put). Replacing the single TextBlock with a ROW of separate
        // TextBlocks, one per letter — that way each letter can be colored and shifted (RenderTransform)
        // individually, 1:1 like in the mod.
        var mainLettersPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0 };
        var mainLetterBlocks = new System.Collections.Generic.List<TextBlock>();
        var mainLetterOffsets = new System.Collections.Generic.List<TranslateTransform>();
        var mainItalic = false; // далее читается в Tick() перед первым использованием
        // EN: read later in Tick() before its first use

        void EnsureMainLetterCount(int n)
        {
            while (mainLetterBlocks.Count < n)
            {
                var off = new TranslateTransform();
                var tb = Ui.Txt("", 22, Brushes.White, bold: true);
                tb.RenderTransform = off;
                mainLetterBlocks.Add(tb);
                mainLetterOffsets.Add(off);
                mainLettersPanel.Children.Add(tb);
            }
            while (mainLetterBlocks.Count > n)
            {
                var last = mainLetterBlocks.Count - 1;
                mainLettersPanel.Children.RemoveAt(last);
                mainLetterBlocks.RemoveAt(last);
                mainLetterOffsets.RemoveAt(last);
            }
        }

        previewHost.Children.Add(mainLettersPanel);

        // Та же картинка, что реально грузит мод (seasonal-perks), тонированная через
        // OpacityMask — PNG монохромный на прозрачном фоне, так что заливка цветом поверх
        // его альфы даёт ровно тот же "тонированный значок", что и в игре.
        // EN: The same image the mod actually loads (seasonal-perks), tinted via
        // OpacityMask — the PNG is monochrome on a transparent background, so filling it with a color
        // over its alpha gives exactly the same "tinted icon" as in-game.
        var seasonalDir = Path.Combine(gameDir, "SPT_Runtime", "SPT_Data", "images", "seasonal-perks");
        // v1.10.17 — братан попросил добавить картинки ачивок: эта папка цветная (не
        // монохромная) — такие значки показываем КАК ЕСТЬ, без тонировки цветом ника.
        // EN: v1.10.17 — the bro asked to add achievement images: this folder is colored (not
        // monochrome) — such icons are shown AS-IS, without tinting them with the nickname's color.
        var achievementDir = Path.Combine(gameDir, "SPT_Runtime", "SPT_Data", "images", "achievement");

        Bitmap? LoadIconBitmap(string dir, string fileName)
        {
            try
            {
                var p = Path.Combine(dir, fileName);
                return File.Exists(p) ? new Bitmap(p) : null;
            }
            catch { return null; }
        }

        // Наибольший размер (сторона в пикселях) среди уже имеющихся в игре значков
        // (seasonal-perks + achievement) — братан попросил ограничить этим размером свою
        // загружаемую картинку. Считаем один раз лениво (там больше сотни файлов ачивок,
        // незачем сканировать диск на каждый клик).
        // EN: The largest size (side in pixels) among the icons already present in the game
        // (seasonal-perks + achievement) — the bro asked to cap his custom loaded image at this size.
        // Computed once, lazily (there are over a hundred achievement files there,
        // no point scanning the disk on every click).
        int? maxIconDimCache = null;
        int GetMaxIconDim()
        {
            if (maxIconDimCache.HasValue) return maxIconDimCache.Value;
            var max = 0;
            foreach (var dir in new[] { seasonalDir, achievementDir })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir, "*.png"))
                {
                    try
                    {
                        using var bmp = new Bitmap(f);
                        max = Math.Max(max, Math.Max(bmp.PixelSize.Width, bmp.PixelSize.Height));
                    }
                    catch { /* пропускаем битой/нечитаемый файл */ }
                    /* EN: skip a corrupted/unreadable file */
                }
            }
            maxIconDimCache = max > 0 ? max : 512;
            return maxIconDimCache.Value;
        }

        var hasIconBitmap = false;

        // Объявлено здесь (а не прямо перед Tick()), потому что SelectIcon() ниже уже вызывает
        // Tick() из лямбды tile.PointerPressed — компилятору нужно видеть startedAt
        // определённо присвоенным ДО места объявления любой функции/лямбды, которая его
        // захватывает, иначе CS0165 "использование неприсвоенной переменной".
        // EN: Declared here (rather than right before Tick()), because SelectIcon() below already calls
        // Tick() from the tile.PointerPressed lambda — the compiler needs to see startedAt
        // definitely assigned BEFORE the declaration point of any function/lambda that
        // captures it, otherwise CS0165 "use of unassigned local variable".
        var startedAt = DateTime.UtcNow;

        var iconPreview = new Border
        {
            Width = 24,
            Height = 24,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // v1.10.14 — CS0234 (Avalonia.Media.Effects не существует в этой версии Avalonia —
        // сборка братана это подтвердила). DropShadowEffect не доступен тут вообще, поэтому
        // ореол для Glow делаем руками: два круглых полупрозрачных Border'а БОЛЬШЕ самой иконки,
        // позади неё (сначала в Panel добавляются они, потом сама иконка — Panel рисует детей по
        // порядку, последний поверх). Тот же приём, что и в моде (несколько неподвижных слоёв
        // разного размера/прозрачности вместо анимации).
        // EN: v1.10.14 — CS0234 (Avalonia.Media.Effects doesn't exist in this version of Avalonia —
        // confirmed by the bro's build). DropShadowEffect isn't available here at all, so
        // the Glow halo is made by hand: two round semi-transparent Borders BIGGER than the icon itself,
        // behind it (they're added to the Panel first, then the icon itself — a Panel draws its children in
        // order, with the last one on top). The same trick as in the mod (several static layers
        // of different size/opacity instead of animation).
        var iconGlowOuter = new Border
        {
            CornerRadius = new CornerRadius(999),
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
        };
        var iconGlowInner = new Border
        {
            CornerRadius = new CornerRadius(999),
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
        };
        var iconPreviewHost = new Panel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { iconGlowOuter, iconGlowInner, iconPreview },
        };

        // Выбор КАКОЙ именно картинки использовать — братан спрашивал "где выбор иконок?":
        // раньше имя файла читалось из конфига, но нигде в лаунчере не было видно самих картинок
        // и возможности выбрать другую. Теперь — плитка превью всех PNG из выбранной папки
        // (Seasonal/Achievement), кликабельная, с подсветкой выбранной; плюс отдельный режим
        // Custom — своя картинка вместо плитки.
        // EN: Choosing WHICH specific image to use — the bro was asking "where's the icon picker?":
        // previously the file name was read from the config, but nowhere in the launcher could you see the
        // actual images or pick a different one. Now — a preview tile grid of all PNGs from the selected
        // folder (Seasonal/Achievement), clickable, with the selected one highlighted; plus a separate
        // Custom mode — a custom image instead of the tile grid.
        var galleryTiles = new System.Collections.Generic.Dictionary<string, Border>();
        var iconGallery = new WrapPanel { Orientation = Orientation.Horizontal };

        string CurrentGalleryDir() => iconSourceValue == "Achievement" ? achievementDir : seasonalDir;

        void SelectIcon(string fileName)
        {
            iconFileName = fileName;
            foreach (var (fn, tile) in galleryTiles)
            {
                tile.BorderBrush = fn == iconFileName ? Ui.Accent : Ui.Line;
                tile.BorderThickness = new Thickness(fn == iconFileName ? 2 : 1);
            }
            var bmp = LoadIconBitmap(CurrentGalleryDir(), iconFileName);
            hasIconBitmap = bmp != null;
            if (IsTintableSource())
            {
                // Seasonal — монохромная картинка: кладём её в OpacityMask, а сам цвет
                // (Background) красится каждый кадр в Tick() под цвет ника.
                // EN: Seasonal — a monochrome image: put it into OpacityMask, and the actual color
                // (Background) is painted every frame in Tick() to match the nickname's color.
                iconPreview.OpacityMask = bmp != null ? new ImageBrush(bmp) { Stretch = Stretch.Uniform } : null;
                iconPreview.Background = null;
            }
            else
            {
                // Achievement — картинка цветная сама по себе: показываем её КАК ЕСТЬ
                // через Background (не через OpacityMask+заливку, иначе без заливки
                // цветом она вообще не видна — вот этот баг братан и поймал).
                // EN: Achievement — the image is colored on its own: shown AS-IS
                // via Background (not via OpacityMask+fill, otherwise without the color fill
                // it isn't visible at all — this is the bug the bro caught).
                iconPreview.OpacityMask = null;
                iconPreview.Background = bmp != null ? new ImageBrush(bmp) { Stretch = Stretch.Uniform } : null;
            }
            Tick();
        }

        async void PickCustomIcon()
        {
            var r = await w.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                Title = Loc.T("niIconCustomPick"),
                FileTypeFilter = new[] { new FilePickerFileType(Loc.T("niIconCustomFiles")) { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.webp" } } },
            });
            var srcPath = r.FirstOrDefault()?.TryGetLocalPath();
            if (srcPath == null) return;
            try
            {
                int w1, h1;
                using (var test = new Bitmap(srcPath)) { w1 = test.PixelSize.Width; h1 = test.PixelSize.Height; }
                var maxDim = GetMaxIconDim();
                if (w1 > maxDim || h1 > maxDim)
                {
                    w.Toast(Loc.T("niIconCustomTooBig", w1, h1, maxDim), true);
                    return;
                }

                // Копия лежит рядом с .cfg (тем же путём, что и фон в общих настройках) —
                // братан просил НЕ показывать адрес картинки в меню, поэтому в интерфейсе
                // виден только превью-кружок и кнопка, без текста с путём.
                // EN: The copy lives next to the .cfg (the same approach as the background in general settings) —
                // the bro asked NOT to show the image's path in the menu, so the interface
                // only shows the preview thumbnail and a button, with no path text.
                var cfgDir = Path.GetDirectoryName(path)!;
                var dst = Path.Combine(cfgDir, "nicknameicon_custom" + Path.GetExtension(srcPath).ToLowerInvariant());
                if (!string.Equals(Path.GetFullPath(dst), Path.GetFullPath(srcPath), StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(srcPath, dst, true);
                }
                iconCustomPath = dst;
                iconSourceValue = "Custom";
                RebuildIconGallery();
                w.Toast(Loc.T("setSaved"));
            }
            catch (Exception ex) { w.Toast(Loc.T("niIconCustomErr", ex.Message), true); }
        }

        void RebuildIconGallery()
        {
            iconGallery.Children.Clear();
            galleryTiles.Clear();

            if (iconSourceValue == "Custom")
            {
                Bitmap? cbmp = null;
                if (!string.IsNullOrEmpty(iconCustomPath) && File.Exists(iconCustomPath))
                {
                    try { cbmp = new Bitmap(iconCustomPath); } catch { cbmp = null; }
                }
                hasIconBitmap = cbmp != null;

                var thumb = new Border
                {
                    Width = 44,
                    Height = 44,
                    Background = Ui.B("#1c1c1c"),
                    BorderBrush = Ui.Line,
                    BorderThickness = new Thickness(1),
                    Child = cbmp != null ? new Avalonia.Controls.Image { Source = cbmp, Width = 36, Height = 36, Stretch = Stretch.Uniform } : null,
                };
                iconGallery.Children.Add(new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { thumb, Ui.Btn(Loc.T("niIconCustomPick"), PickCustomIcon) },
                });

                iconPreview.OpacityMask = null;
                iconPreview.Background = cbmp != null ? new ImageBrush(cbmp) { Stretch = Stretch.Uniform } : null;
                Tick();
                return;
            }

            var dir = CurrentGalleryDir();
            List<string> files;
            try { files = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.png").Select(f => Path.GetFileName(f)!).OrderBy(n => n).ToList() : new(); }
            catch { files = new(); }
            if (files.Count > 0 && !files.Contains(iconFileName))
            {
                iconFileName = files[0];
            }
            foreach (var fn in files)
            {
                var bmp = LoadIconBitmap(dir, fn);
                if (bmp == null) continue;
                var isSelected = fn == iconFileName;
                var tile = new Border
                {
                    Width = 44,
                    Height = 44,
                    Margin = new Thickness(0, 0, 6, 6),
                    Background = Ui.B("#1c1c1c"),
                    BorderBrush = isSelected ? Ui.Accent : Ui.Line,
                    BorderThickness = new Thickness(isSelected ? 2 : 1),
                    Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                    Child = new Avalonia.Controls.Image { Source = bmp, Width = 30, Height = 30, Stretch = Stretch.Uniform },
                };
                tile.PointerPressed += (_, _) => SelectIcon(fn);
                galleryTiles[fn] = tile;
                iconGallery.Children.Add(tile);
            }
            SelectIcon(iconFileName);
        }

        var iconGalleryScroll = new ScrollViewer { Content = iconGallery, MaxHeight = 170 };

        // Начальное построение галереи — на уже выбранном источнике/файле из конфига.
        // EN: Initial gallery build — using the source/file already selected from the config.
        RebuildIconGallery();

        var previewRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { iconPreviewHost, previewHost },
        };

        var previewBg = Ui.Card(previewRow);
        previewBg.HorizontalAlignment = HorizontalAlignment.Stretch;

        // Раньше тут была полностью статичная заморозка (hue=0, фиксированная фаза пульса) —
        // братан правильно заметил, что так "радуга" выглядит просто одним красным цветом и
        // непонятно, что она вообще что-то делает: сама суть радуги/пульса — это движение,
        // без него эффект не продемонстрировать. Возвращаем бегущее время (DispatcherTimer)
        // для hue/фазы пульса — ОНИ должны крутиться, это и есть превью эффекта. А мгновенный
        // пересчёт по каждому изменению ползунка/галочки (см. подписки ниже) оставляем —
        // он не мешает анимации и как раз даёт видеть эффект обводки/иконки/текста без задержки.
        // EN: There used to be a completely static freeze here (hue=0, a fixed pulse phase) —
        // the bro correctly pointed out that this makes the "rainbow" look like just one solid red color,
        // with no clue that it does anything at all: the whole point of rainbow/pulse is motion —
        // without it the effect can't be demonstrated. Bringing back a running clock (DispatcherTimer)
        // for the hue/pulse phase — THEY need to keep cycling, that's what previewing the effect means. The instant
        // recompute on every slider/checkbox change (see the subscriptions below) is kept —
        // it doesn't interfere with the animation, and it's exactly what lets you see the outline/icon/text
        // effect without delay.
        void Tick()
        {
            // Превью — упрощение: настоящий мод красит КАЖДУЮ букву отдельно (см.
            // Plugin.BuildColoredNickname), а TextBlock умеет только один Foreground-брэш
            // на весь текст. Для Gradient/PerLetter используем LinearGradientBrush (похоже
            // на градиент по всему нику), для Scroll — сдвигаем точки градиента во времени.
            // Это не даёт дискретных "цвет на каждую букву", но даёт верное ощущение того,
            // что реально поменяется в игре.
            // EN: The preview is a simplification: the real mod colors EVERY letter individually (see
            // Plugin.BuildColoredNickname), while a TextBlock only supports a single Foreground brush
            // for the entire text. For Gradient/PerLetter, a LinearGradientBrush is used (resembling
            // a gradient across the whole nickname); for Scroll, the gradient stops are shifted over time.
            // This doesn't give a discrete "color per letter", but it gives a true sense of
            // what will actually change in-game.
            var t = (float)(DateTime.UtcNow - startedAt).TotalSeconds * (reverseAnim.IsChecked == true ? -1f : 1f);
            var speed = (float)animSpeed.Value;
            var animate = animateOn.IsChecked == true;
            var modEnabledPreview = modEnabledOn.IsChecked == true;
            var text = previewName + (modEnabledPreview ? (suffix.Text ?? "") : "");

            var sizePercent = 100f;
            if (animStyleValue == "Pulse" && animate)
            {
                var phase = (MathF.Sin(t * speed * 4f) + 1f) / 2f;
                sizePercent = 90f + 20f * phase;
            }

            var fontSize = 22.0 * sizePercent / 100.0;
            mainItalic = italicOn.IsChecked == true && modEnabledPreview;

            // v1.10.33 — по-буквенный рендер, 1-в-1 порт Plugin.BuildColoredNickname: раньше
            // тут считался ОДИН цвет/кисть на весь ник (отсюда жалоба "глитч просто моргает
            // разными цветами" — в игре дёргается РОВНО ОДНА буква за раз, остальные стоят).
            // EN: v1.10.33 — per-letter rendering, a 1:1 port of Plugin.BuildColoredNickname: previously
            // a SINGLE color/brush was computed for the whole nickname here (hence the complaint "glitch just
            // flickers through different colors" — in-game, EXACTLY ONE letter jitters at a time, the rest stay put).
            var n = text.Length;
            EnsureMainLetterCount(n);
            var scrollShift = animStyleValue == "Scroll" && animate ? t * speed * 0.5f : 0f;
            var repColor = colorsList[0];

            for (var i = 0; i < n; i++)
            {
                var baseColor = SampleColorLocal(colorModeValue, colorsList, i, n, scrollShift);
                var final = baseColor;
                var voffsetEm = 0f;

                if (animStyleValue == "Rainbow")
                {
                    var hue = animate
                        ? (t * speed * 0.3f + (n > 0 ? (float)i / n * 0.15f : 0f)) % 1f
                        : (n > 0 ? (float)i / n : 0f);
                    hue = ((hue % 1f) + 1f) % 1f;
                    final = HsvToColor(hue, 0.85f, 1f);
                }
                else if (animStyleValue == "Wave" && animate)
                {
                    var wave = (MathF.Sin(t * speed * 3f + i * 0.6f) + 1f) / 2f;
                    var dim = 0.55f + 0.45f * wave;
                    final = Color.FromRgb((byte)(baseColor.R * dim), (byte)(baseColor.G * dim), (byte)(baseColor.B * dim));
                }
                else if (animStyleValue == "Sparkle")
                {
                    var step = animate ? (int)MathF.Floor(t * speed * 4f) : 0;
                    var h = Hash01(i * 131 + step * 17);
                    var bright = h > 0.82f ? 1.6f : 0.75f + 0.15f * h;
                    byte Cl(byte v, float b) => (byte)Math.Clamp(v * b, 0, 255);
                    final = Color.FromRgb(Cl(baseColor.R, bright), Cl(baseColor.G, bright), Cl(baseColor.B, bright));
                    if (h > 0.82f)
                    {
                        byte Lerp255(byte v) => (byte)(v + (255 - v) * 0.6f);
                        final = Color.FromRgb(Lerp255(final.R), Lerp255(final.G), Lerp255(final.B));
                    }
                }
                else if (animStyleValue == "Glitch")
                {
                    // РОВНО одна буква за раз: активная выбирается по кругу от времени (dwellSec —
                    // сколько "глючит" одна буква), а её собственный хаотичный хэш берётся из
                    // СЫРОГО времени (не завязан на скорость/реверс) — то же самое, что в моде.
                    // EN: EXACTLY one letter at a time: the active one is chosen cyclically based on time (dwellSec —
                    // how long one letter "glitches" for), and its own chaotic hash is derived from
                    // RAW time (not tied to speed/reverse) — the same as in the mod.
                    if (animate && n > 0)
                    {
                        const float dwellSec = 0.14f;
                        var cycleStep = (int)MathF.Floor(t * speed / dwellSec);
                        var activeIndex = ((cycleStep % n) + n) % n;
                        if (i == activeIndex)
                        {
                            var rawElapsed = (float)(DateTime.UtcNow - startedAt).TotalSeconds;
                            var jitterSeed = (int)MathF.Floor(rawElapsed * 30f);
                            var glitchHue = Hash01(i * 97 + jitterSeed * 53);
                            final = HsvToColor(glitchHue, 1f, 1f);
                            var jitter = Hash01(i * 307 + jitterSeed * 71);
                            voffsetEm = (jitter - 0.5f) * 0.5f;
                        }
                    }
                }
                else if (animStyleValue == "Bounce" && animate)
                {
                    var bouncePhase = MathF.Sin(t * speed * 6f - i * 0.9f);
                    voffsetEm = Math.Max(0f, bouncePhase) * 0.18f;
                }

                // v1.10.33 — главный выключатель мода: если выключен, превью показывает ник
                // ТАК, КАК ОН БУДЕТ В ИГРЕ ПРИ ВЫКЛЮЧЕННОМ МОДЕ — обычным белым текстом,
                // без какой-либо раскраски/анимации (эффекты ниже — обводка/свечение/тень/
                // значок — тоже гасятся отдельно, см. modEnabledPreview).
                // EN: v1.10.33 — the mod's master switch: if it's off, the preview shows the nickname
                // AS IT WILL APPEAR IN-GAME WITH THE MOD DISABLED — plain white text,
                // with no coloring/animation at all (the effects below — outline/glow/shadow/
                // icon — are also muted separately, see modEnabledPreview).
                if (!modEnabledPreview)
                {
                    final = Colors.White;
                    voffsetEm = 0f;
                }

                if (i == 0) repColor = final;

                var tb = mainLetterBlocks[i];
                tb.Text = text[i].ToString();
                tb.FontSize = fontSize;
                tb.FontStyle = mainItalic ? FontStyle.Italic : FontStyle.Normal;
                tb.Foreground = new SolidColorBrush(final);
                mainLetterOffsets[i].Y = -voffsetEm * fontSize;
            }

            // Bounce-эффект обводки/тени/ореола (они остаются одним целым слоем, не по буквам —
            // в моде обводка/тень/ореол тоже красятся одним цветом на весь TMP, без по-буквенной
            // раскраски, так что это не упрощение, а точное соответствие) — используем среднюю
            // фазу (как раньше) для синхронного сдвига этих вспомогательных слоёв.
            // EN: The Bounce effect for the outline/shadow/halo (they remain a single unified layer, not per letter —
            // in the mod the outline/shadow/halo are also colored with a single color across the whole TMP, with no
            // per-letter coloring, so this is not a simplification but an exact match) — using the average
            // phase (as before) to shift these auxiliary layers in sync.
            var bounceOffsetPx = 0.0;
            if (animStyleValue == "Bounce" && animate)
            {
                var bouncePhase = MathF.Sin(t * speed * 6f);
                bounceOffsetPx = Math.Max(0f, bouncePhase) * 8.0;
            }

            var showGlow = glowOn.IsChecked == true && modEnabledPreview;
            textGlow.IsVisible = showGlow;
            if (showGlow)
            {
                var glowOpacity = (float)glowAlpha.Value / 100f;
                // v1.10.33 — тот же цвет, что мод берёт для свечения текста (iconSyncRgb —
                // цвет первой буквы как представитель всего ника).
                // EN: v1.10.33 — the same color the mod uses for the text glow (iconSyncRgb —
                // the first letter's color representing the whole nickname).
                var gColor = repColor;
                var clearG = Color.FromArgb(0, gColor.R, gColor.G, gColor.B);
                Color AtG(double a) => Color.FromArgb((byte)(255 * a), gColor.R, gColor.G, gColor.B);
                textGlow.Background = new RadialGradientBrush
                {
                    GradientStops =
                    {
                        new GradientStop(AtG(glowOpacity), 0),
                        new GradientStop(AtG(glowOpacity * 0.55), 0.45),
                        new GradientStop(AtG(glowOpacity * 0.18), 0.75),
                        new GradientStop(clearG, 1),
                    },
                };
                var measuredW = mainLettersPanel.Bounds.Width;
                var measuredH = mainLettersPanel.Bounds.Height;
                if (measuredW <= 0) measuredW = Math.Max(1, text.Length) * fontSize * 0.62;
                if (measuredH <= 0) measuredH = fontSize * 1.2;
                var pad = fontSize * 0.5;
                var glowW = measuredW + pad * 2;
                var glowH = measuredH + pad * 2;
                textGlow.Width = glowW;
                textGlow.Height = glowH;
                Canvas.SetLeft(textGlow, -(glowW - measuredW) / 2.0);
                Canvas.SetTop(textGlow, -(glowH - measuredH) / 2.0 - bounceOffsetPx);
            }

            var showShadow = shadowOn.IsChecked == true && modEnabledPreview;
            shadowBlock.Text = text;
            shadowBlock.FontSize = fontSize;
            shadowBlock.FontStyle = mainItalic ? FontStyle.Italic : FontStyle.Normal;
            shadowBlock.Opacity = showShadow ? (float)shadowAlpha.Value / 100f : 0;
            // em -> px, примерно (em в TMP ~ размер шрифта); для превью этого достаточно.
            // EN: em -> px, approximately (em in TMP ~ font size); good enough for the preview.
            Canvas.SetLeft(shadowBlock, (float)shadowOffsetX.Value * fontSize * 0.5);
            Canvas.SetTop(shadowBlock, (float)shadowOffsetY.Value * fontSize * -0.5 - bounceOffsetPx);

            var showOutline = outlineOn.IsChecked == true && modEnabledPreview;
            var offsetPx = showOutline ? (float)outlineWidth.Value / 100f * 5f : 0f;
            var outlineOpacity = (float)outlineAlpha.Value / 100f;
            var dirs = new (double dx, double dy)[] { (-1, -1), (0, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1) };
            for (var i = 0; i < 8; i++)
            {
                var ob = outlineBlocks[i];
                ob.Text = text;
                ob.FontSize = fontSize;
                ob.FontStyle = mainItalic ? FontStyle.Italic : FontStyle.Normal;
                ob.Opacity = showOutline ? outlineOpacity : 0;
                Canvas.SetLeft(ob, dirs[i].dx * offsetPx);
                Canvas.SetTop(ob, dirs[i].dy * offsetPx - bounceOffsetPx);
            }
            Canvas.SetLeft(mainLettersPanel, 0);

            // IconEffectKinds: та же логика, что в Plugin.AnimateTrackedNicknames —
            // либо цвет синхронизирован с радугой/пульсом ника, либо фиксированный из пикера.
            // EN: IconEffectKinds: same logic as in Plugin.AnimateTrackedNicknames —
            // either the color is synced to the nickname's rainbow/pulse, or it's fixed from the picker.
            if (hasIconBitmap)
            {
                var showIcon = iconOn.IsChecked == true && modEnabledPreview;
                iconPreviewHost.IsVisible = showIcon;
                iconPreview.IsVisible = showIcon;
                if (showIcon)
                {
                    var iColor = iconSyncColor.IsChecked == true ? repColor : iconColorView.Color;
                    // v1.10.17 — значки ачивок/своя картинка цветные сами по себе (не монохромные,
                    // как seasonal-perks) — заливать их сплошным цветом ника нельзя, иначе
                    // превратятся в цветное пятно. Для них Background уже выставлен (картинкой)
                    // в RebuildIconGallery и тут не трогается.
                    // EN: v1.10.17 — achievement icons/a custom image are colored on their own (not monochrome,
                    // unlike seasonal-perks) — filling them with the nickname's solid color isn't possible, or
                    // they'd turn into a colored blob. For them, Background is already set (to the image)
                    // in RebuildIconGallery and isn't touched here.
                    if (IsTintableSource())
                    {
                        iconPreview.Background = new SolidColorBrush(iColor);
                    }
                    var baseSize = (float)iconSize.Value * (float)(iconScale.Value / 100.0);
                    // v1.10.21 — скорость эффектов значка (Pulse/Float/Spin/Glow) регулируется
                    // ОТДЕЛЬНО от скорости анимации текста (animSpeed/"speed" выше).
                    // EN: v1.10.21 — the speed of icon effects (Pulse/Float/Spin/Glow) is controlled
                    // SEPARATELY from the text animation speed (animSpeed/"speed" above).
                    var effectT = t * (float)iconEffectSpeed.Value;

                    if (iconEffectValue == "Pulse")
                    {
                        baseSize *= 1f + 0.12f * MathF.Sin(effectT * 4f);
                    }
                    iconPreview.Width = baseSize;
                    iconPreview.Height = baseSize;
                    iconPreview.Opacity = 1.0;

                    // v1.10.14 — DropShadowEffect не существует в этой версии Avalonia (CS0234 —
                    // братан поймал это компилятором). Вместо него — круглый полупрозрачный
                    // Border больше самой иконки, позади неё (см. iconPreviewHost выше).
                    //
                    // v1.10.17 — братан заметил "видно ступени подсветки": это было из-за ДВУХ
                    // независимых кругов (outer+inner) с разными радиусами — там, где кончается
                    // внутренний круг, сумма их альфы делает резкий излом (глаз видит это как
                    // кольцо/ступеньку). Чиним — оставляем ОДИН слой (iconGlowOuter; inner больше
                    // не используем) с мягким градиентом НА НЕСКОЛЬКИХ точках (а не просто
                    // "центр → прозрачно", что тоже на глаз читается ступенькой), чтобы спад был
                    // плавным по всей толщине ореола, без единого разрыва.
                    // EN: v1.10.14 — DropShadowEffect doesn't exist in this version of Avalonia (CS0234 —
                    // caught by the bro's compiler). Instead — a round semi-transparent
                    // Border bigger than the icon itself, behind it (see iconPreviewHost above).
                    //
                    // v1.10.17 — the bro noticed "you can see highlight steps": this was because of TWO
                    // independent circles (outer+inner) with different radii — right where the
                    // inner circle ends, the sum of their alphas creates a sharp break (the eye reads this as a
                    // ring/step). Fixing it — keeping just ONE layer (iconGlowOuter; inner is no longer
                    // used) with a soft gradient across SEVERAL stops (not just
                    // "center → transparent", which also reads as a step to the eye), so the falloff is
                    // smooth across the whole thickness of the halo, with no single break.
                    var showIconGlow = iconEffectValue == "Glow";
                    iconGlowOuter.IsVisible = showIconGlow;
                    iconGlowInner.IsVisible = false;
                    if (showIconGlow)
                    {
                        // Пульсирует именно ОРЕОЛ (альфа), а не сама фигурка — baseSize/iconPreview
                        // тут не трогаем, только прозрачность градиента.
                        // EN: It's the HALO (alpha) that pulses, not the shape itself — baseSize/iconPreview
                        // aren't touched here, only the gradient's opacity.
                        var glowPulse = (MathF.Sin(effectT * 2.5f) + 1f) / 2f; // 0..1
                        var clear = Color.FromArgb(0, iColor.R, iColor.G, iColor.B);
                        var pulseMix = 0.5 + 0.5 * glowPulse;
                        var centerAlpha = 0.5 * pulseMix;
                        Color At(double a) => Color.FromArgb((byte)(255 * a), iColor.R, iColor.G, iColor.B);
                        var glowBrush = new RadialGradientBrush
                        {
                            GradientStops =
                            {
                                new GradientStop(At(centerAlpha), 0),
                                new GradientStop(At(centerAlpha * 0.55), 0.45),
                                new GradientStop(At(centerAlpha * 0.18), 0.75),
                                new GradientStop(clear, 1),
                            },
                        };
                        iconGlowOuter.Background = glowBrush;
                        var outerSize = baseSize * 1.6;
                        iconGlowOuter.Width = outerSize;
                        iconGlowOuter.Height = outerSize;
                    }

                    var floatY = iconEffectValue == "Float" ? MathF.Sin(effectT * 3f) * 4f : 0f;
                    // v1.10.19 — братан объяснил точнее: "крутится вокруг себя, не как колесо,
                    // а как человек поворачивается на месте" — т.е. вокруг ВЕРТИКАЛЬНОЙ (Y) оси,
                    // а не плоское вращение по Z (RotateTransform), которое выглядело как юла/
                    // монетка, крутящаяся плашмя на столе — это не то. Честного 3D у плоской
                    // картинки нет, поэтому имитируем поворот вокруг вертикальной оси классикой:
                    // масштаб по X идёт по косинусу угла — значок "сужается" в профиль (scaleX
                    // проходит через 0), затем "разворачивается" зеркально — глазами это
                    // читается как поворот значка вокруг себя, а не как плоский диск.
                    // v1.10.31 — откат клэмпа (v1.10.30), испортил вид — обратно на чистый косинус.
                    // EN: v1.10.19 — the bro explained it more precisely: "it spins in place, not like a wheel,
                    // but like a person turning in place" — i.e. around the VERTICAL (Y) axis,
                    // not a flat rotation around Z (RotateTransform), which looked like a top/
                    // a coin spinning flat on a table — that's not it. There's no real 3D for a flat
                    // image, so rotation around the vertical axis is faked with the classic trick:
                    // the X scale follows the cosine of the angle — the icon "narrows" into profile (scaleX
                    // passes through 0), then "unfolds" mirrored — to the eye this
                    // reads as the icon turning in place, not as a flat disk.
                    // EN: v1.10.31 — reverted the clamp (from v1.10.30), it ruined the look — back to a pure cosine.
                    double scaleX;
                    if (iconEffectValue == "Spin")
                    {
                        scaleX = Math.Cos(effectT * 3f);
                    }
                    else
                    {
                        scaleX = iconEffectValue == "Flip" ? -1.0 : 1.0;
                    }
                    iconPreview.RenderTransform = new TransformGroup
                    {
                        Children =
                        {
                            new ScaleTransform(scaleX, 1.0),
                            new TranslateTransform(0, floatY),
                        },
                    };
                }
            }
            iconColorView.IsEnabled = iconSyncColor.IsChecked != true;
        }
        Tick();

        var previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        previewTimer.Tick += (_, _) => Tick();
        previewTimer.Start();

        // Текст суффикса и сам пикер цвета меняются не через слайдер/тумблер (у них нет общего
        // хелпера ниже), поэтому перерисовываем превью по ним отдельно (хотя таймер и так
        // подхватит изменение в пределах ~33мс — это просто чуть более отзывчиво).
        // EN: The suffix text and the color picker itself don't change through a slider/toggle (they have no
        // shared helper below), so the preview is redrawn for them separately (although the timer would
        // pick up the change within ~33ms anyway — this is just a bit more responsive).
        suffix.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) Tick(); };
        iconColorView.PropertyChanged += (_, e) => { if (e.Property == ColorView.ColorProperty) Tick(); };

        // ---------- "пилюли"-переключатели в один клик (режим цвета / стиль анимации) ----------
        // EN: ---------- one-click "pill" switchers (color mode / animation style) ----------
        Control PillRow((string label, string value)[] options, Func<string> get, Action<string> set)
        {
            var panel = new WrapPanel { Orientation = Orientation.Horizontal };
            void Rebuild()
            {
                panel.Children.Clear();
                foreach (var (label, value) in options)
                {
                    var isSel = get() == value;
                    var btn = new Border
                    {
                        Padding = new Thickness(12, 6),
                        Margin = new Thickness(0, 0, 6, 6),
                        CornerRadius = new CornerRadius(14),
                        Background = isSel ? Ui.Accent : Ui.B("#1c1c1c"),
                        BorderBrush = isSel ? Ui.Accent : Ui.Line,
                        BorderThickness = new Thickness(1),
                        Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                        Child = Ui.Txt(label, 13, isSel ? Brushes.Black : Ui.Muted, bold: isSel),
                    };
                    btn.PointerPressed += (_, _) => { set(value); Rebuild(); RefreshSwatches(); Tick(); };
                    panel.Children.Add(btn);
                }
            }
            Rebuild();
            return panel;
        }

        // ---------- список цветов (свотчи) + добавление/удаление, для Gradient/PerLetter ----------
        // EN: ---------- color list (swatches) + add/remove, for Gradient/PerLetter ----------
        var swatchPanel = new WrapPanel { Orientation = Orientation.Horizontal };
        void RefreshSwatches()
        {
            swatchPanel.Children.Clear();
            for (var i = 0; i < colorsList.Count; i++)
            {
                var idx = i;
                var isSel = idx == selectedSwatch;
                var tile = new Border
                {
                    Width = 36,
                    Height = 36,
                    Margin = new Thickness(0, 0, 6, 6),
                    CornerRadius = new CornerRadius(6),
                    Background = new SolidColorBrush(colorsList[idx]),
                    BorderBrush = isSel ? Ui.Accent : Ui.Line,
                    BorderThickness = new Thickness(isSel ? 2 : 1),
                    Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                };
                tile.PointerPressed += (_, _) =>
                {
                    selectedSwatch = idx;
                    nickColorView.Color = colorsList[idx];
                    nickColorView.HsvColor = colorsList[idx].ToHsv();
                    RefreshSwatches();
                };
                swatchPanel.Children.Add(tile);
            }

            if (colorModeValue != "Single" && colorsList.Count < 6)
            {
                var addTile = new Border
                {
                    Width = 36,
                    Height = 36,
                    Margin = new Thickness(0, 0, 6, 6),
                    CornerRadius = new CornerRadius(6),
                    Background = Ui.B("#1c1c1c"),
                    BorderBrush = Ui.Line,
                    BorderThickness = new Thickness(1),
                    Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                    Child = Ui.Txt("+", 18, Ui.Muted, bold: true),
                };
                addTile.PointerPressed += (_, _) =>
                {
                    colorsList.Add(colorsList[^1]);
                    selectedSwatch = colorsList.Count - 1;
                    nickColorView.Color = colorsList[selectedSwatch];
                    nickColorView.HsvColor = colorsList[selectedSwatch].ToHsv();
                    RefreshSwatches();
                    Tick();
                };
                swatchPanel.Children.Add(addTile);
            }
        }
        RefreshSwatches();

        var removeColorBtn = Ui.Btn(Loc.T("niColorRemove"), () =>
        {
            if (colorsList.Count <= 1) return;
            colorsList.RemoveAt(selectedSwatch);
            selectedSwatch = Math.Clamp(selectedSwatch, 0, colorsList.Count - 1);
            nickColorView.Color = colorsList[selectedSwatch];
            nickColorView.HsvColor = colorsList[selectedSwatch].ToHsv();
            RefreshSwatches();
            Tick();
        });

        nickColorView.PropertyChanged += (_, e) =>
        {
            if (e.Property != ColorView.ColorProperty) return;
            colorsList[selectedSwatch] = nickColorView.Color;
            RefreshSwatches();
            Tick();
        };

        var colorModeRow = PillRow(new[]
        {
            (Loc.T("niColorSingle"), "Single"),
            (Loc.T("niColorGradient"), "Gradient"),
            (Loc.T("niColorPerLetter"), "PerLetter"),
        }, () => colorModeValue, v => colorModeValue = v);

        var animStyleRow = PillRow(new[]
        {
            (Loc.T("niAnimRainbow"), "Rainbow"),
            (Loc.T("niAnimPulse"), "Pulse"),
            (Loc.T("niAnimWave"), "Wave"),
            (Loc.T("niAnimScroll"), "Scroll"),
            (Loc.T("niAnimSparkle"), "Sparkle"),
            (Loc.T("niAnimGlitch"), "Glitch"),
            (Loc.T("niAnimBounce"), "Bounce"),
        }, () => animStyleValue, v => animStyleValue = v);

        var iconEffectRow = PillRow(new[]
        {
            (Loc.T("niIconEffectNone"), "None"),
            (Loc.T("niIconEffectPulse"), "Pulse"),
            (Loc.T("niIconEffectGlow"), "Glow"),
            (Loc.T("niIconEffectFlip"), "Flip"),
            (Loc.T("niIconEffectFloat"), "Float"),
            (Loc.T("niIconEffectSpin"), "Spin"),
        }, () => iconEffectValue, v => iconEffectValue = v);

        var iconSourceRow = PillRow(new[]
        {
            (Loc.T("niIconSourceSeasonal"), "Seasonal"),
            (Loc.T("niIconSourceAchievement"), "Achievement"),
            (Loc.T("niIconSourceCustom"), "Custom"),
        }, () => iconSourceValue, v => { iconSourceValue = v; RebuildIconGallery(); });

        Control SliderRow(string label, Slider s, string fmt)
        {
            var valueLabel = Ui.Txt("", 12, Ui.Muted);
            void Upd() => valueLabel.Text = string.Format(CultureInfo.InvariantCulture, fmt, s.Value);
            s.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) { Upd(); Tick(); } };
            Upd();
            var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            header.Children.Add(Ui.Txt(label, 13, Ui.Muted));
            Grid.SetColumn(valueLabel, 1);
            header.Children.Add(valueLabel);
            return new StackPanel { Spacing = 2, Children = { header, s } };
        }

        Control ToggleRow(string label, ToggleSwitch sw)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var l = Ui.Txt(label, 14, wrap: true);
            l.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(l);
            Grid.SetColumn(sw, 1);
            g.Children.Add(sw);
            sw.PropertyChanged += (_, e) => { if (e.Property == ToggleButton.IsCheckedProperty) Tick(); };
            return g;
        }

        void Save()
        {
            BepInExConfig.SetBool(path, "General", "Enabled", modEnabledOn.IsChecked == true);
            BepInExConfig.SetValue(path, "General", "Suffix", suffix.Text ?? " [TEST]");
            BepInExConfig.SetValue(path, "General", "PlayerNickname", playerNickname.Text ?? "");

            BepInExConfig.SetValue(path, "Color", "Mode", colorModeValue);
            BepInExConfig.SetValue(path, "Color", "Colors", string.Join(",", colorsList.Select(c => $"{c.R:X2}{c.G:X2}{c.B:X2}")));

            BepInExConfig.SetValue(path, "Animation", "Style", animStyleValue);
            BepInExConfig.SetBool(path, "Animation", "Animate", animateOn.IsChecked == true);
            BepInExConfig.SetFloat(path, "Animation", "SpeedStepsPerSec", (float)animSpeed.Value);
            BepInExConfig.SetBool(path, "Animation", "Reverse", reverseAnim.IsChecked == true);

            BepInExConfig.SetBool(path, "Outline", "Enabled", outlineOn.IsChecked == true);
            BepInExConfig.SetFloat(path, "Outline", "Width", (float)outlineWidth.Value / 100f);
            BepInExConfig.SetFloat(path, "Outline", "Alpha", (float)outlineAlpha.Value / 100f);

            BepInExConfig.SetBool(path, "Glow", "Enabled", glowOn.IsChecked == true);
            BepInExConfig.SetFloat(path, "Glow", "Alpha", (float)glowAlpha.Value / 100f);

            BepInExConfig.SetBool(path, "Shadow", "Enabled", shadowOn.IsChecked == true);
            BepInExConfig.SetFloat(path, "Shadow", "Alpha", (float)shadowAlpha.Value / 100f);
            BepInExConfig.SetFloat(path, "Shadow", "OffsetX", (float)shadowOffsetX.Value);
            BepInExConfig.SetFloat(path, "Shadow", "OffsetY", (float)shadowOffsetY.Value);

            BepInExConfig.SetBool(path, "Italic", "Enabled", italicOn.IsChecked == true);

            BepInExConfig.SetBool(path, "Icon", "Enabled", iconOn.IsChecked == true);
            BepInExConfig.SetValue(path, "Icon", "FileName", iconFileName);
            BepInExConfig.SetBool(path, "Icon", "SyncColorWithText", iconSyncColor.IsChecked == true);
            var c = iconColorView.Color;
            BepInExConfig.SetValue(path, "Icon", "Color", $"{c.R:X2}{c.G:X2}{c.B:X2}");
            BepInExConfig.SetFloat(path, "Icon", "ScaleMultiplier", (float)(iconScale.Value / 100.0));
            BepInExConfig.SetFloat(path, "Icon", "SizePixels", (float)iconSize.Value);
            BepInExConfig.SetValue(path, "Icon", "Effect", iconEffectValue);
            BepInExConfig.SetFloat(path, "Icon", "EffectSpeed", (float)iconEffectSpeed.Value);
            BepInExConfig.SetValue(path, "Icon", "Source", iconSourceValue);
            BepInExConfig.SetValue(path, "Icon", "CustomPath", iconCustomPath);

            w.Toast(Loc.T("setSaved"));
        }

        Control Section(string title, params Control[] items)
        {
            var p = new StackPanel { Spacing = 10 };
            p.Children.Add(Ui.Txt(title.ToUpperInvariant(), 13, Ui.Accent, bold: true));
            foreach (var i in items) p.Children.Add(i);
            return Ui.Card(p);
        }

        var scrollBody = new StackPanel
        {
            Spacing = 16,
            Children =
            {
                Section(Loc.T("niModEnabled"),
                    ToggleRow(Loc.T("niModEnabled"), modEnabledOn),
                    Ui.Txt(Loc.T("niModEnabledHint"), 12, Ui.Muted, wrap: true)),
                Section(Loc.T("niSuffix"), suffix),
                // v1.10.33 — Стасян попросил убрать это поле из интерфейса (непонятно, зачем
                // оно): мод и без него теперь сам автоматически "запоминает" твой ник с первого
                // раза и не путает с ботами (см. автозащиту в Profile_Nickname_Patch, v1.10.28).
                // Само поле/конфиг оставляю жить "по тихому" (на случай старого .cfg, где уже
                // что-то вписано) — просто больше не показываю его на странице.
                // EN: v1.10.33 — Stasyan asked to remove this field from the UI (unclear what it was
                // for): without it, the mod now automatically "remembers" your nickname from the first
                // time and doesn't confuse it with bots (see the auto-protection in Profile_Nickname_Patch, v1.10.28).
                // The field/config itself is left alive "quietly" (in case of an old .cfg where
                // something is already set) — it's just no longer shown on the page.
                Section(Loc.T("niColor"),
                    colorModeRow,
                    swatchPanel,
                    Ui.Txt(Loc.T("niColorPick"), 13, Ui.Muted),
                    nickColorView,
                    removeColorBtn),
                Section(Loc.T("niAnim"),
                    animStyleRow,
                    ToggleRow(Loc.T("niAnimAnimate"), animateOn),
                    SliderRow(Loc.T("niAnimSpeed"), animSpeed, "{0:0.00}"),
                    ToggleRow(Loc.T("niAnimReverse"), reverseAnim)),
                Section(Loc.T("niOutline"),
                    ToggleRow(Loc.T("niOutline"), outlineOn),
                    SliderRow(Loc.T("niOutlineWidth"), outlineWidth, "{0:0}%"),
                    SliderRow(Loc.T("niOutlineAlpha"), outlineAlpha, "{0:0}%"),
                    ToggleRow(Loc.T("niGlow"), glowOn),
                    SliderRow(Loc.T("niGlowAlpha"), glowAlpha, "{0:0}%"),
                    ToggleRow(Loc.T("niShadow"), shadowOn),
                    SliderRow(Loc.T("niShadowAlpha"), shadowAlpha, "{0:0}%"),
                    SliderRow(Loc.T("niShadowOffsetX"), shadowOffsetX, "{0:0.0}"),
                    SliderRow(Loc.T("niShadowOffsetY"), shadowOffsetY, "{0:0.0}"),
                    ToggleRow(Loc.T("niItalic"), italicOn)),
                Section(Loc.T("niIcon"),
                    ToggleRow(Loc.T("niIcon"), iconOn),
                    Ui.Txt(Loc.T("niIconSourcePick"), 13, Ui.Muted),
                    iconSourceRow,
                    Ui.Txt(Loc.T("niIconPick"), 13, Ui.Muted),
                    iconGalleryScroll,
                    ToggleRow(Loc.T("niIconSyncColor"), iconSyncColor),
                    Ui.Txt(Loc.T("niIconColor"), 13, Ui.Muted),
                    iconColorView,
                    SliderRow(Loc.T("niIconScale"), iconScale, "{0:0}%"),
                    SliderRow(Loc.T("niIconSize"), iconSize, "{0:0}px"),
                    Ui.Txt(Loc.T("niIconEffect"), 13, Ui.Muted),
                    iconEffectRow,
                    SliderRow(Loc.T("niIconEffectSpeed"), iconEffectSpeed, "{0:0.00}")),
                Ui.Txt(Loc.T("niRestartHint"), 12, Ui.Muted, wrap: true),
            },
        };

        // Братан жаловался, что окно с образцом "уезжает вверх" при скролле — раньше превью
        // лежало ВНУТРИ того же ScrollViewer, что и все настройки, и пропадало из виду, как
        // только скроллишь вниз. Теперь это отдельная строка Grid (Auto), закреплённая над
        // ScrollViewer (* строка) — превью всегда видно, что бы ни происходило со скроллом.
        // EN: The bro complained that the sample window "slides up" while scrolling — the preview used to
        // sit INSIDE the same ScrollViewer as all the settings, and would disappear from view as
        // soon as you scrolled down. Now it's a separate Grid row (Auto), pinned above the
        // ScrollViewer (the * row) — the preview is always visible, no matter what the scroll does.
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        var titleRow = Ui.Title(Loc.T("niTitle"), Ui.Btn(Loc.T("back"), back), Ui.Btn(Loc.T("save"), Save, accent: true));
        Grid.SetRow(titleRow, 0);
        Grid.SetRow(previewBg, 1);
        var scroll = new ScrollViewer { Content = scrollBody, Margin = new Thickness(0, 16, 0, 0) };
        Grid.SetRow(scroll, 2);
        grid.Children.Add(titleRow);
        grid.Children.Add(previewBg);
        grid.Children.Add(scroll);

        var pageRoot = new Border { Padding = new Thickness(24), Child = grid };
        pageRoot.DetachedFromVisualTree += (_, _) => previewTimer.Stop();
        return pageRoot;
    }

    /// <summary>Тот же алгоритм, что UnityEngine.Color.HSVToRGB (s=0 даёт белый, не зависящий от hue).</summary>
    /// <remarks>EN: The same algorithm as UnityEngine.Color.HSVToRGB (s=0 gives white, regardless of hue).</remarks>
    /// <summary>Тот же детерминированный хэш 0..1, что и Plugin.Hash01 в моде — нужен для
    /// приближённого превью Sparkle/Glitch (стабильное "случайное" мерцание без своего RNG-состояния).</summary>
    /// <remarks>EN: The same deterministic 0..1 hash as Plugin.Hash01 in the mod — needed for
    /// the approximate Sparkle/Glitch preview (stable "random" flicker without its own RNG state).</remarks>
    static float Hash01(int seed)
    {
        unchecked
        {
            var x = seed * 374761393;
            x = (x ^ (x >> 13)) * 1274126177;
            x ^= x >> 16;
            return (x & 0x7fffffff) / (float)int.MaxValue;
        }
    }

    static Color HsvToColor(float h, float s, float v)
    {
        if (s <= 0f)
        {
            var g = (byte)Math.Clamp(v * 255f, 0, 255);
            return Color.FromRgb(g, g, g);
        }
        h = (h % 1f + 1f) % 1f * 6f;
        var i = (int)h;
        var f = h - i;
        var p = v * (1f - s);
        var q = v * (1f - s * f);
        var t = v * (1f - s * (1f - f));
        var (r, gg, b) = i switch
        {
            0 => (v, t, p),
            1 => (q, v, p),
            2 => (p, v, t),
            3 => (p, q, v),
            4 => (t, p, v),
            _ => (v, p, q),
        };
        byte C(float x) => (byte)Math.Clamp(x * 255f, 0, 255);
        return Color.FromRgb(C(r), C(gg), C(b));
    }

    /// <summary>v1.10.33 — 1-в-1 порт Plugin.SampleColor: базовый цвет буквы по индексу для
    /// режимов "Один цвет"/"Градиент"/"По буквам", с учётом прокрутки (Scroll).</summary>
    /// <remarks>EN: v1.10.33 — a 1:1 port of Plugin.SampleColor: a letter's base color by index for
    /// the "Single color"/"Gradient"/"Per letter" modes, accounting for scrolling (Scroll).</remarks>
    static Color SampleColorLocal(string mode, System.Collections.Generic.List<Color> colors, int i, int n, float scrollShift)
    {
        if (mode == "PerLetter")
        {
            var idx = ((i + (int)MathF.Floor(scrollShift * colors.Count)) % colors.Count + colors.Count) % colors.Count;
            return colors[idx];
        }
        if (mode == "Gradient")
        {
            if (colors.Count == 1) return colors[0];
            var f = n <= 1 ? 0f : (float)i / (n - 1);
            f = (f + scrollShift) % 1f;
            if (f < 0f) f += 1f;
            var segF = f * (colors.Count - 1);
            var seg = Math.Clamp((int)MathF.Floor(segF), 0, colors.Count - 2);
            var frac = segF - seg;
            byte L(byte a, byte b2) => (byte)(a + (b2 - a) * frac);
            return Color.FromRgb(L(colors[seg].R, colors[seg + 1].R), L(colors[seg].G, colors[seg + 1].G), L(colors[seg].B, colors[seg + 1].B));
        }
        return colors[0];
    }
}
