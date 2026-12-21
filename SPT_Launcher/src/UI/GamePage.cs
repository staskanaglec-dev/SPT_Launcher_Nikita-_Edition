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
public static class GamePage
{
    public static Control Build(MainWindow w)
    {
        var st = AppState.I;
        var t = AppTheme.Cur;
        // Black Division использует более широкую боковую планку (под присланную рамку целиком на окно,
        // см. Assets.SidebarWidthBD/MainWindow._bdFrame) — холст страницы у неё уже уже, чем у остальных тем.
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
        const double TitleX = 745, TitleY = -56;
        const double Banner1X = 767, Banner1Y = 95;    // UNTAR CONTROL — опорная колонка (escapefromtarkov_bd)
        // SP MOD и квадрат профиля выровнены ПО ЛЕВОМУ краю той же колонки, что и UNTAR CONTROL (Banner1X),
        // а не отдельно — раньше у них был свой, чуть другой X, из-за чего колонка «гуляла» по ширине.
        const double Banner2X = Banner1X, Banner2Y = 285;       // SP MOD
        const double Banner3X = Banner1X + 141 + 12, Banner3Y = 285; // квадрат с фото профиля (141 — ширина SP MOD, 12 — зазор)
        // Кнопка «Играть» выровнена по ПРАВОМУ краю той же колонки (Banner1X + 296 — ширина UNTAR CONTROL),
        // а не стоит на своём произвольном месте правее баннеров.
        const double RowPlayX = Banner1X + 296 - 190, RowPlayY = 444; // 190 — ширина картинки кнопки
        // Панель версии/издания — левее кнопки «Играть» с тем же зазором (8), чтобы они не наезжали друг на друга.
        const double RowPanelX = RowPlayX - 8 - 300, RowPanelY = 451; // 300 — ширина панели
        const double LinksX = RowPanelX, LinksY = 552;       // «Изменить тему» / «Настройки»

        // ----- баннеры: у тем с FrameFx (Black Division) — узкая колонка справа от бойца (большой
        // баннер + два маленьких квадрата, как на образце), у остальных — привычный ряд из трёх -----
        Control b1, b2, b3;
        if (t.FrameFx)
        {
            // Раскладка сверстана по образцу (обмерено по пикселям присланного скриншота obrazes_BD_2l.jpg,
            // с пересчётом его пропорций на наше окно 1426×757): на образце заголовок начинается почти от
            // самого верха окна, вровень со вкладками/иконкой игрока в шапке, а не ниже неё с большим
            // отступом — поэтому здесь он выше холста (отрицательный Y); холст это не обрезает (Canvas не
            // обрезает детей по умолчанию), просто рисует чуть выше своего начала, в зоне шапки.
            const double titleW = 330, titleH = titleW * 160 / 295; // соотношение сторон исходного логотипа (logo_EFT_BD.png, 295×160)
            const double eftW = 296, eftH = 166, sqW = 141;
            if (!string.IsNullOrEmpty(t.TitleImage))
            {
                var title = new Image { Source = Assets.Get(t.TitleImage), Width = titleW, Height = titleH, Stretch = Stretch.Uniform, IsHitTestVisible = false };
                Put(c, title, TitleX, TitleY);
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
        w.Network.Register("b1", b1, "Escape from Tarkov");
        w.Bio.Register(b1); w.Bio.Register(b2); w.Bio.Register(b3);
        w.Network.Register("b2", b2, "SP-MOD");
        w.Network.Register("b3", b3, Loc.T("navProfiles"));

        // ----- свечение под кнопкой «Играть» -----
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
        if (!string.IsNullOrEmpty(t.GameLogoResource))
        {
            var gameLogo = new Image { Source = Assets.Get(t.GameLogoResource) ?? Assets.Get("eft_logo.png"), Width = t.GameLogoWidth, Stretch = Stretch.Uniform };
            Put(c, gameLogo, 37, t.GameLogoTop);
            w.Bio.Register(gameLogo);
        }

        // ----- «Изменить тему» и «Настройки» -----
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
        var giniBtn = LinkButton(Icons.Sliders(muted), Loc.T("gameIniSettings"), muted, true);
        giniBtn.PointerPressed += (_, _) => w.ShowGameIniSettings();
        Put(c, giniBtn, t.FrameFx ? LinksX + 280 : 829, t.FrameFx ? LinksY : 487);
        w.Network.Register("ginisettings", giniBtn, Loc.T("gameIniSettings"));
        w.Bio.Register(giniBtn);

        // ----- панель: информация + кнопка -----
        // кнопка «Играть» у Black Division — присланная картинка 190×105 (используется как есть, без
        // растягивания — см. ниже), поэтому ширина панели рядом с ней тоже фиксированная, не производная.
        const double BdPanelW = 300, BdPlayW = 190, BdPlayH = 105;
        var panel = new Border
        {
            Width = t.FrameFx ? BdPanelW : 682, Height = t.FrameFx ? 90 : 101, Background = t.Panel, BorderBrush = t.Divider, BorderThickness = new Thickness(1),
        };
        Put(c, panel, t.FrameFx ? RowPanelX : 483, t.FrameFx ? RowPanelY : 525);

        var version = GameService.GetGameVersion(st.S) ?? Loc.T("gameVersionNone");
        var serverRow = InfoRow(Loc.T("gameServer"), "Live", t.Hot, true);
        serverRow.Cursor = new Cursor(StandardCursorType.Hand);
        serverRow.Background = Brushes.Transparent;
        serverRow.PointerEntered += (_, _) => Sfx.Hover();
        serverRow.PointerPressed += (_, _) => w.ShowServers();

        var info = new StackPanel
        {
            Children =
            {
                InfoRow(Loc.T("gameVersion"), version, Ui.Muted, false),
                InfoRow(Loc.T("gameEdition"), st.S.EditionLabel, t.Hot, false),
                serverRow,
            },
        };
        Put(c, info, t.FrameFx ? RowPanelX + 18 : 501, t.FrameFx ? RowPanelY + 10 : 537);

        // ----- кнопка «Играть» -----
        var play = Ui.Btn("", () => _ = w.PlayFromGameAsync(), accent: true, hoverSound: false);
        play.Width = t.FrameFx ? BdPlayW : 293; play.Height = t.FrameFx ? BdPlayH : 67; play.Padding = new Thickness(0);
        play.VerticalContentAlignment = VerticalAlignment.Center;

        // Пока запущен процесс игры (MainWindow.GameRunning) кнопка показывает «Запущено»/«Launched»
        // и становится неактивной (повторный клик недоступен) — возвращается в обычное состояние,
        // когда игра закрывается (MainWindow.GameRunningChanged).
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
                var res = running
                    ? (Loc.Lang == "ru" ? "launched_ru.jpg" : "launched_en.jpg")
                    : (Loc.Lang == "ru" ? "play_ru.jpg" : "play_en.jpg");
                var plate = new ImageBrush(Assets.Get(res)) { Stretch = Stretch.UniformToFill };
                play.Background = plate;
                play.Content = null;
                // Ui.Btn уже прописал для hover/pressed обычный градиент — подменяем его на ту же плашку,
                // иначе при наведении слово «Играть»/«Play» на миг пропадёт и сменится плоским цветом
                play.Resources["ButtonBackgroundPointerOver"] = plate;
                play.Resources["ButtonBackgroundPressed"] = plate;
                play.Resources["ButtonBackgroundDisabled"] = plate;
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
            }
        }
        UpdatePlayVisual();
        void OnGameRunningChanged() => Dispatcher.UIThread.Post(UpdatePlayVisual);
        w.GameRunningChanged += OnGameRunningChanged;
        play.DetachedFromVisualTree += (_, _) => w.GameRunningChanged -= OnGameRunningChanged;

        // отступ справа = отступу сверху и снизу (панель 682×101 с рамкой 1 px, кнопка 293×67 → 16 px со всех сторон)
        HoverGlow.Attach(play, () => AppTheme.Cur.Glow);
        Put(c, play, t.FrameFx ? RowPlayX : 855, t.FrameFx ? RowPlayY : 542);
        w.Network.Register("play", play, Loc.T("startGame"));

        return c;
    }

    static void Put(Canvas c, Control child, double x, double y)
    {
        Canvas.SetLeft(child, x); Canvas.SetTop(child, y);
        c.Children.Add(child);
    }

    // ---------- баннер ----------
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
    static Border InfoRow(string label, string value, IBrush valueBrush, bool chevron)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new TextBlock { Text = label, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Ui.Fg, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = value, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = valueBrush, VerticalAlignment = VerticalAlignment.Center });
        if (chevron) row.Children.Add(Icons.Chevron(valueBrush));
        return new Border { Height = 25, Child = row, HorizontalAlignment = HorizontalAlignment.Left };
    }
}
