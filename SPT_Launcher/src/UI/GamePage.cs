using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace SptLauncher;

/// <summary>
/// Главный экран «Игра» по раскладке лаунчера BSG (окно 1426×757, область страницы 1198×652, либо
/// 1162×652 у Black Division — у неё более широкая боковая планка под присланную рамку, см. ниже):
/// три баннера, логотип, «Изменить тему» + «Настройки», панель с версией/изданием/сервером и кнопка «Играть».
/// </summary>
/// <remarks>
/// EN: The main "Game" screen following the BSG launcher layout (window 1426×757, page area 1198×652, or
/// 1162×652 for Black Division — it has a wider side bar for the supplied frame, see below):
/// three banners, the logo, "Change theme" + "Settings", a panel with version/edition/server, and a "Play" button.
/// </remarks>
public static class GamePage
{
    public static Control Build(MainWindow w)
    {
        var st = AppState.I;
        var t = AppTheme.Cur;
        // Black Division использует более широкую боковую планку (под присланную рамку целиком на окно,
        // см. Assets.SidebarWidthBD/MainWindow._bdFrame) — холст страницы у неё уже уже, чем у остальных тем.
        // EN: Black Division uses a wider side bar (for the supplied frame covering the whole window,
        // see Assets.SidebarWidthBD/MainWindow._bdFrame) — its page canvas is narrower than for the other themes.
        double PageW = t.FrameFx ? Assets.WindowWidth - Assets.SidebarWidthBD : Assets.BgWidth;
        double PageH = Assets.WindowHeight - 105;
        var c = new Canvas { Width = PageW, Height = PageH, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };

        // ----- боец и рамка (Black Division) — одна готовая картинка пользователя на ВСЁ ОКНО целиком
        // (см. MainWindow._bdFrame, используется 1:1 без масштабирования). Баннеры и кнопка «Играть» —
        // присланные пользователем картинки конкретного размера, используются как есть, БЕЗ растягивания
        // (по его явной просьбе).
        //
        // Все координаты ниже сняты ПОПИКСЕЛЬНО с образца obrazes_BD_2l.jpg (1440×804) и пересчитаны в
        // масштаб нашей рамки по формуле: canvasX = (абсX_в_образце − 277) × 0.9775,
        // canvasY = (абсY_в_образце − 58) × 0.9107 − 45, где 277/58 — левый/верхний край внутренней
        // (небезельной) области образца, а 0.9775/0.9107 — отношение ширины/высоты внутренней области
        // НАШЕЙ рамки (1086×632 нативных px) к внутренней области образца (1111×694 px). Из-за этого
        // всё правое содержимое (заголовок/баннеры/панель/кнопка) сдвинуто далеко вправо и выше, чем
        // было раньше (BdX=460) — на образце оно прижато к правому краю рамки, а не к бойцу.
        // EN: ----- the soldier and the frame (Black Division) — one ready-made image supplied by the user covering the WHOLE WINDOW
        // (see MainWindow._bdFrame, used 1:1 without scaling). The banners and the "Play" button are
        // user-supplied images of a specific size, used as-is, WITHOUT stretching
        // (per their explicit request).
        //
        // All coordinates below were taken PIXEL BY PIXEL from the sample obrazes_BD_2l.jpg (1440×804) and recalculated to
        // our frame's scale with the formula: canvasX = (absX_in_sample − 277) × 0.9775,
        // canvasY = (absY_in_sample − 58) × 0.9107 − 45, where 277/58 are the left/top edge of the sample's
        // interior (bezel-less) area, and 0.9775/0.9107 is the ratio of our frame's interior area width/height
        // (1086×632 native px) to the sample's interior area (1111×694 px). Because of this
        // all the right-side content (title/banners/panel/button) is shifted much further right and up than
        // it was before (BdX=460) — in the sample it's pressed against the frame's right edge, not the soldier.
        const double TitleX = 745, TitleY = -56;
        const double Banner1X = 767, Banner1Y = 95;    // UNTAR CONTROL — опорная колонка (escapefromtarkov_bd)
        // EN: UNTAR CONTROL — the reference column (escapefromtarkov_bd)
        // SP MOD и квадрат профиля выровнены ПО ЛЕВОМУ краю той же колонки, что и UNTAR CONTROL (Banner1X),
        // а не отдельно — раньше у них был свой, чуть другой X, из-за чего колонка «гуляла» по ширине.
        // EN: SP MOD and the profile square are aligned to the LEFT edge of the same column as UNTAR CONTROL (Banner1X),
        // not separately — previously they had their own, slightly different X, which made the column "wander" in width.
        const double Banner2X = Banner1X, Banner2Y = 285;       // SP MOD
        const double Banner3X = Banner1X + 141 + 12, Banner3Y = 285; // квадрат с фото профиля (141 — ширина SP MOD, 12 — зазор)
        // EN: the profile photo square (141 — SP MOD width, 12 — gap)
        // Кнопка «Играть» выровнена по ПРАВОМУ краю той же колонки (Banner1X + 296 — ширина UNTAR CONTROL),
        // а не стоит на своём произвольном месте правее баннеров.
        // EN: the "Play" button is aligned to the RIGHT edge of the same column (Banner1X + 296 — UNTAR CONTROL width),
        // rather than sitting at some arbitrary spot to the right of the banners.
        const double RowPlayX = Banner1X + 296 - 190, RowPlayY = 444; // 190 — ширина картинки кнопки
        // EN: 190 — the button image's width
        // Панель версии/издания — левее кнопки «Играть» с тем же зазором (8), чтобы они не наезжали друг на друга.
        // EN: the version/edition panel — to the left of the "Play" button with the same gap (8), so they don't overlap.
        const double RowPanelX = RowPlayX - 8 - 300, RowPanelY = 451; // 300 — ширина панели
        // EN: 300 — the panel's width
        const double LinksX = RowPanelX, LinksY = 552;       // «Изменить тему» / «Настройки»
        // EN: "Change theme" / "Settings"

        // ----- баннеры: у тем с FrameFx (Black Division) — узкая колонка справа от бойца (большой
        // баннер + два маленьких квадрата, как на образце), у остальных — привычный ряд из трёх -----
        // EN: ----- banners: for themes with FrameFx (Black Division) — a narrow column to the right of the soldier (a big
        // banner + two small squares, as in the sample), for the rest — the usual row of three -----
        Control b1, b2, b3;
        if (t.FrameFx)
        {
            // Раскладка сверстана по образцу (обмерено по пикселям присланного скриншота obrazes_BD_2l.jpg,
            // с пересчётом его пропорций на наше окно 1426×757): на образце заголовок начинается почти от
            // самого верха окна, вровень со вкладками/иконкой игрока в шапке, а не ниже неё с большим
            // отступом — поэтому здесь он выше холста (отрицательный Y); холст это не обрезает (Canvas не
            // обрезает детей по умолчанию), просто рисует чуть выше своего начала, в зоне шапки.
            // EN: The layout was built to match the sample (measured pixel by pixel from the supplied screenshot obrazes_BD_2l.jpg,
            // with its proportions recalculated for our 1426×757 window): in the sample the title starts almost at
            // the very top of the window, level with the tabs/player icon in the header, not below it with a big
            // margin — so here it's above the canvas (negative Y); the canvas doesn't clip it (Canvas doesn't
            // clip children by default), it just draws a bit above its own start, in the header zone.
            // ширина/отступ — по теме (t.TitleWidth/TitleTop), соотношение сторон как у исходного логотипа
            // Black Division (logo_EFT_BD.png, 295×160) — другие темы задают свою ширину/отступ, если
            // пропорции их картинки отличаются (см. комментарий у TitleWidth/TitleTop в AppTheme.cs)
            // EN: width/offset come from the theme (t.TitleWidth/TitleTop), aspect ratio as in Black
            // Division's original logo (logo_EFT_BD.png, 295×160) — other themes set their own width/offset
            // if their image's proportions differ (see the TitleWidth/TitleTop comment in AppTheme.cs)
            double titleW = t.TitleWidth, titleH = titleW * 160 / 295;
            const double eftW = 296, eftH = 166, sqW = 141;
            if (!string.IsNullOrEmpty(t.TitleImage))
            {
                var title = new Image { Source = Assets.Get(t.TitleImage), Width = titleW, Height = titleH, Stretch = Stretch.Uniform, IsHitTestVisible = false };
                Put(c, title, t.TitleLeft, t.TitleTop);
                LayoutService.I.Register("game.title", title, t.TitleImage);
            }
            b1 = Banner(t.Banner1, eftW, eftH, () => GameService.OpenUrl("https://www.escapefromtarkov.com"));
            b2 = Banner(t.Banner2, sqW, sqW, () => GameService.OpenUrl("https://sp-mod.com"));
            b3 = Banner(t.Banner3, sqW, sqW, () => _ = w.OpenProfileSelectionAsync());
            Put(c, b1, Banner1X, Banner1Y); Put(c, b2, Banner2X, Banner2Y); Put(c, b3, Banner3X, Banner3Y);
        }
        else
        {
            b1 = Banner(t.Banner1, 478, 269, () => GameService.OpenUrl("https://www.escapefromtarkov.com"));
            b2 = Banner(t.Banner2, 283, 269, () => GameService.OpenUrl("https://sp-mod.com"));
            b3 = Banner(t.Banner3, 283, 269, () => _ = w.OpenProfileSelectionAsync());
            Put(c, b1, 54, 173); Put(c, b2, 554, 173); Put(c, b3, 859, 173);
        }
        // снег копится сверху и на баннерах — тем же бугристым слоем, что на кнопках, только у тем с рамкой
        // EN: snow also piles on top of the banners — the same bumpy layer as on the buttons, only for
        // framed themes
        if (t.FrameFx)
        {
            w.Snow.RegisterAccumOnControl(b1, maxDepth: 6, growPerSec: 0.9);
            w.Snow.RegisterAccumOnControl(b2, maxDepth: 6, growPerSec: 0.9);
            w.Snow.RegisterAccumOnControl(b3, maxDepth: 6, growPerSec: 0.9);
        }
        w.Network.Register("b1", b1, "Escape from Tarkov");
        w.Bio.Register(b1); w.Bio.Register(b2); w.Bio.Register(b3);
        w.Network.Register("b2", b2, "SP-MOD");
        w.Network.Register("b3", b3, Loc.T("navProfiles"));
        // Сервисный режим: баннеры — на странице «Игра» (та, что с кнопкой «Играть»), а НЕ в разделе
        // «Игра» на странице «Настройки» (там только путь/версия сборки) — это две разные страницы с
        // похожими названиями.
        // EN: Service Mode: the banners live on the "Game" page (the one with the "Play" button), NOT
        // on the "Game" section of the "Settings" page (that one only has the build path/version) —
        // these are two different pages with similar names.
        LayoutService.I.Register("game.banner1", b1, t.Banner1);
        LayoutService.I.Register("game.banner2", b2, t.Banner2);
        LayoutService.I.Register("game.banner3", b3, t.Banner3);

        // ----- свечение под кнопкой «Играть» -----
        // EN: ----- glow under the "Play" button -----
        var glowColor = t.Glow;
        Put(c, new Border
        {
            Width = 560, Height = 240, IsHitTestVisible = false,
            Background = new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(0x55, glowColor.R, glowColor.G, glowColor.B), 0),
                    new GradientStop(Color.FromArgb(0x00, glowColor.R, glowColor.G, glowColor.B), 1),
                },
            },
        }, t.FrameFx ? RowPanelX - 28 : 770, t.FrameFx ? RowPanelY - 11 : 470);

        // ----- логотип Escape from Tarkov (пропускаем, если тема явно просит пустой — например, Black Division) -----
        // EN: ----- Escape from Tarkov logo (skipped if the theme explicitly asks for none — e.g. Black Division) -----
        if (!string.IsNullOrEmpty(t.GameLogoResource))
        {
            var gameLogo = new Image { Source = Assets.Get(t.GameLogoResource) ?? Assets.Get("eft_logo.png"), Width = t.GameLogoWidth, Stretch = Stretch.Uniform };
            Put(c, gameLogo, t.GameLogoLeft, t.GameLogoTop);
            w.Bio.Register(gameLogo);
            LayoutService.I.Register("game.logo", gameLogo, t.GameLogoResource);
        }

        // ----- «Изменить тему» и «Настройки» -----
        // EN: ----- "Change theme" and "Settings" -----
        var muted = Ui.B("#a7b0b4");
        if (t.Light) muted = Ui.B("#4b5760");
        var themeBtn = LinkButton(Icons.Palette(muted), Loc.T("changeTheme"), muted, false);
        var flyout = new Flyout { Content = new Border { Padding = new Thickness(14, 14, 4, 4), Child = ThemePicker.Build(w) }, Placement = PlacementMode.Top };
        FlyoutBase.SetAttachedFlyout(themeBtn, flyout);
        themeBtn.PointerPressed += (_, _) => FlyoutBase.ShowAttachedFlyout(themeBtn);
        Put(c, themeBtn, t.FrameFx ? LinksX : 501, t.FrameFx ? LinksY : 487);
        w.Network.Register("theme", themeBtn, Loc.T("changeTheme"));
        w.Bio.Register(themeBtn);

        var settingsBtn = LinkButton(Icons.Gear(muted), Loc.T("gameSettings"), muted, true);
        settingsBtn.PointerPressed += (_, _) => w.ShowSettings();
        Put(c, settingsBtn, t.FrameFx ? LinksX + 140 : 665, t.FrameFx ? LinksY : 487);
        w.Network.Register("settings", settingsBtn, Loc.T("gameSettings"));
        w.Bio.Register(settingsBtn);

        // «Настройки игры» — третья ссылка рядом с темой/настройками, в той же строке. Вертикально там
        // места больше не осталось (сразу под строкой уже начинается нижняя декоративная полоса рамки —
        // см. Assets.ContentSafeHeightBD), а вот по горизонтали запас большой: сама строка не прижата к
        // ширине узкой панели (300px) — под ней открытый холст аж до безопасного правого края
        // (Assets.ContentSafeWidthBD), поэтому третья ссылка спокойно встаёт правее первых двух.
        // EN: "Game settings" — a third link next to theme/settings, on the same row. Vertically there's
        // no room left (right below the row the frame's bottom decorative strip already starts —
        // see Assets.ContentSafeHeightBD), but horizontally there's plenty of room: the row itself isn't confined to
        // the narrow panel's width (300px) — below it the canvas is open all the way to the safe right edge
        // (Assets.ContentSafeWidthBD), so the third link comfortably fits to the right of the first two.
        var giniBtn = LinkButton(Icons.Sliders(muted), Loc.T("gameIniSettings"), muted, true);
        giniBtn.PointerPressed += (_, _) => w.ShowGameIniSettings();
        Put(c, giniBtn, t.FrameFx ? LinksX + 280 : 829, t.FrameFx ? LinksY : 487);
        w.Network.Register("ginisettings", giniBtn, Loc.T("gameIniSettings"));
        w.Bio.Register(giniBtn);

        // ----- панель: информация + кнопка -----
        // EN: ----- panel: info + button -----
        // кнопка «Играть» у Black Division — присланная картинка 190×105 (используется как есть, без
        // растягивания — см. ниже), поэтому ширина панели рядом с ней тоже фиксированная, не производная.
        // EN: the "Play" button for Black Division is a supplied image 190×105 (used as-is, without
        // stretching — see below), so the width of the panel next to it is also fixed, not derived.
        const double BdPanelW = 300, BdPlayW = 190, BdPlayH = 105;
        var panel = new Border
        {
            Width = t.FrameFx ? BdPanelW : 682, Height = t.FrameFx ? 90 : 101, Background = t.Panel, BorderBrush = t.Divider, BorderThickness = new Thickness(1),
        };
        Put(c, panel, t.FrameFx ? RowPanelX : 483, t.FrameFx ? RowPanelY : 525);
        LayoutService.I.Register("game.panel", panel);
        // снег копится на верхнем крае нижней панели (версия/издание/сервер) — тонким слоем, только у тем
        // с рамкой
        // EN: snow piles on the top edge of the bottom panel (version/edition/server) — a thin layer, only
        // for framed themes
        if (t.FrameFx) w.Snow.RegisterAccumOnControl(panel, maxDepth: 6, growPerSec: 0.9);

        var version = GameService.GetGameVersion(st.S) ?? Loc.T("gameVersionNone");
        var serverRow = InfoRow(Loc.T("gameServer"), "Live", t.Hot, true);
        serverRow.Cursor = new Cursor(StandardCursorType.Hand);
        serverRow.Background = Brushes.Transparent;
        serverRow.PointerEntered += (_, _) => Sfx.Hover();
        serverRow.PointerPressed += (_, _) => w.ShowServers();

        var info = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(18, t.FrameFx ? 10 : 12, 0, 0),
            Children =
            {
                InfoRow(Loc.T("gameVersion"), version, Ui.Muted, false),
                InfoRow(Loc.T("gameEdition"), st.S.EditionLabel, t.Hot, false),
                serverRow,
            },
        };
        // надписи «Версия игры/Издание/Сервер» кладём ВНУТРЬ самой подложки (panel.Child), а не отдельным
        // элементом канвы рядом с ней — так в Сервисном режиме, когда подложку двигают или меняют её
        // размер, текст едет и масштабируется вместе с ней, а не остаётся висеть отдельно на старом месте.
        // EN: put the "Version/Edition/Server" labels INSIDE the backing plate itself (panel.Child), not
        // as a separate canvas element next to it — so in Service Mode, when the plate is dragged or
        // resized, the text moves and scales along with it instead of staying behind in its old spot.
        panel.Child = info;

        // ----- кнопка «Играть» -----
        // EN: ----- "Play" button -----
        var play = Ui.Btn("", () => _ = w.PlayFromGameAsync(), accent: true, hoverSound: false);
        play.Width = t.FrameFx ? BdPlayW : 293; play.Height = t.FrameFx ? BdPlayH : 67; play.Padding = new Thickness(0);
        play.VerticalContentAlignment = VerticalAlignment.Center;

        // Пока запущен процесс игры (MainWindow.GameRunning) кнопка показывает «Запущено»/«Launched»
        // и становится неактивной (повторный клик недоступен) — возвращается в обычное состояние,
        // когда игра закрывается (MainWindow.GameRunningChanged).
        // EN: While the game process is running (MainWindow.GameRunning) the button shows "Launched"/"Launched"
        // and becomes inactive (a repeat click isn't possible) — it returns to its normal state
        // when the game closes (MainWindow.GameRunningChanged).
        void UpdatePlayVisual()
        {
            var running = w.GameRunning;
            play.IsEnabled = !running;
            play.Opacity = running ? 0.6 : 1.0;
            play.Cursor = new Cursor(running ? StandardCursorType.Arrow : StandardCursorType.Hand);
            if (t.PlayPlate)
            {
                // своя металлическая плашка со словом «Играть»/«Play» (или «Запущено»/«Launched»,
                // пока игра работает) вместо обычного градиента — слово уже на картинке
                // EN: a custom metallic plate with the word "Play" (or "Launched"
                // while the game is running) instead of a regular gradient — the word is already baked into the image
                var res = running
                    ? (Loc.Lang == "ru" ? "launched_ru.jpg" : "launched_en.jpg")
                    : (Loc.Lang == "ru" ? "play_ru.jpg" : "play_en.jpg");
                var plate = new ImageBrush(Assets.Get(res)) { Stretch = Stretch.UniformToFill };
                play.Background = plate;
                play.Content = null;
                // Ui.Btn уже прописал для hover/pressed обычный градиент — подменяем его на ту же плашку,
                // иначе при наведении слово «Играть»/«Play» на миг пропадёт и сменится плоским цветом
                // EN: Ui.Btn already set a regular gradient for hover/pressed — we override it with the same plate,
                // otherwise on hover the word "Play" would momentarily disappear and be replaced with a flat color
                play.Resources["ButtonBackgroundPointerOver"] = plate;
                play.Resources["ButtonBackgroundPressed"] = plate;
                play.Resources["ButtonBackgroundDisabled"] = plate;
                // у кнопки «Играть» на такой картинке-плашке есть файл, который можно заменить (⟳) —
                // регистрируем именно ТЕКУЩУЮ картинку (их четыре — играть/запущено × ru/en), чтобы
                // замена строго проверялась по размеру и формату именно этого файла.
                // EN: a "Play" button with such a plate image has a file that can be replaced (⟳) — we
                // register exactly the CURRENT image (there are four — play/launched × ru/en), so the
                // replacement is strictly validated against that exact file's size and format.
                LayoutService.I.Register("game.play", play, res);
            }
            else
            {
                play.Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        Icons.PlayTriangle(Ui.BtnText),
                        new TextBlock { Text = (running ? Loc.T("gameLaunched") : Loc.T("startGame")).ToUpperInvariant(), FontSize = 28, Foreground = Ui.BtnText, VerticalAlignment = VerticalAlignment.Center },
                    },
                };
                // без плашки это обычная кнопка с градиентом и текстом — заменяемого файла у неё нет,
                // только положение/размер.
                // EN: without a plate it's a regular gradient-and-text button — it has no replaceable
                // file, only position/size.
                LayoutService.I.Register("game.play", play);
            }
        }
        UpdatePlayVisual();
        void OnGameRunningChanged() => Dispatcher.UIThread.Post(UpdatePlayVisual);
        w.GameRunningChanged += OnGameRunningChanged;
        play.DetachedFromVisualTree += (_, _) => w.GameRunningChanged -= OnGameRunningChanged;

        // отступ справа = отступу сверху и снизу (панель 682×101 с рамкой 1 px, кнопка 293×67 → 16 px со всех сторон)
        // EN: the right margin = the top/bottom margin (panel 682×101 with a 1px border, button 293×67 → 16px on all sides)
        HoverGlow.Attach(play, () => AppTheme.Cur.Glow);
        // снег копится сверху на самой кнопке «Играть» — тонким слоем, только у тем с рамкой
        // EN: snow piles on top of the "Play" button itself — a thin layer, only for framed themes
        if (t.FrameFx) w.Snow.RegisterAccumOnControl(play, maxDepth: 6, growPerSec: 1.0);
        Put(c, play, t.FrameFx ? RowPlayX : 855, t.FrameFx ? RowPlayY : 542);
        w.Network.Register("play", play, Loc.T("startGame"));
        // регистрация game.play уже сделана внутри UpdatePlayVisual() (с нужным файлом-картинкой,
        // если он есть у текущей темы) — здесь её не дублируем, чтобы не затереть assetResource.
        // EN: game.play is already registered inside UpdatePlayVisual() (with the right image file, if
        // the current theme has one) — not duplicated here, so as not to wipe out its assetResource.

        return c;
    }

    static void Put(Canvas c, Control child, double x, double y)
    {
        Canvas.SetLeft(child, x); Canvas.SetTop(child, y);
        c.Children.Add(child);
    }

    // ---------- баннер ----------
    // EN: ---------- banner ----------
    static Control Banner(string resource, double width, double height, Action click)
    {
        var t = AppTheme.Cur;
        var overlay = new Border { Background = Brushes.Transparent, IsHitTestVisible = false };
        var frame = new Border
        {
            Width = width, Height = height, Background = Brushes.Black, ClipToBounds = true,
            BorderBrush = t.Divider, BorderThickness = new Thickness(1), Cursor = new Cursor(StandardCursorType.Hand),
            Child = new Grid
            {
                Children = { new Image { Source = Assets.Get(resource), Stretch = Stretch.UniformToFill }, overlay },
            },
        };
        frame.PointerEntered += (_, _) =>
        {
            if (!AppState.I.S.EffectsAllOff) { frame.BorderBrush = t.Link; overlay.Background = Ui.B("#1affffff"); }
            Sfx.Hover();
        };
        frame.PointerExited += (_, _) => { frame.BorderBrush = t.Divider; overlay.Background = Brushes.Transparent; };
        frame.PointerPressed += (_, _) => click();
        if (t.GlowAllButtons) HoverGlow.Attach(frame, () => t.Glow);
        return frame;
    }

    // ---------- плоская кнопка «значок + текст» ----------
    // EN: ---------- flat "icon + text" button ----------
    static Border LinkButton(Control icon, string text, IBrush fg, bool chevron)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(icon);
        row.Children.Add(new TextBlock { Text = text, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = fg, VerticalAlignment = VerticalAlignment.Center });
        if (chevron) row.Children.Add(Icons.Chevron(fg));
        var b = new Border { Height = 24, Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand), Child = row, Opacity = 0.8 };
        b.PointerEntered += (_, _) => { b.Opacity = 1; Sfx.Hover(); };
        b.PointerExited += (_, _) => b.Opacity = 0.8;
        return b;
    }

    // ---------- строка «Подпись: значение» ----------
    // EN: ---------- "Label: value" row ----------
    static Border InfoRow(string label, string value, IBrush valueBrush, bool chevron)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new TextBlock { Text = label, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Ui.Fg, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = value, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = valueBrush, VerticalAlignment = VerticalAlignment.Center });
        if (chevron) row.Children.Add(Icons.Chevron(valueBrush));
        return new Border { Height = 25, Child = row, HorizontalAlignment = HorizontalAlignment.Left };
    }
}
