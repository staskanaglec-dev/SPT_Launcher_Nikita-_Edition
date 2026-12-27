using Avalonia.Media;

namespace SptLauncher;

/// <summary>Одна цветовая тема оформления.</summary>
/// <remarks>EN: A single visual color theme.</remarks>
public sealed class ThemeDef
{
    public string Key = "", Ru = "", En = "";
    public bool Light;
    public string BgResource = "bg_default.jpg";

    // основные
    // EN: core colors
    public IBrush Bg = Brushes.Black, Sidebar = Brushes.Black, SidebarBorder = Brushes.Black, Panel = Brushes.Black, Panel2 = Brushes.Black, Line = Brushes.Gray;
    public IBrush Accent = Brushes.White, Link = Brushes.White, Danger = Brushes.Red, Muted = Brushes.Gray, Fg = Brushes.White, Ok = Brushes.Green, Warn = Brushes.Orange, BtnText = Brushes.Black;
    public IBrush AccentGradient = Brushes.White;
    // панель, шапка, мелочи
    // EN: panel, header, misc small details
    public IBrush SideSelLine = Brushes.White, SideSelText = Brushes.White, SideText = Brushes.Gray, SideTextOff = Brushes.DimGray, Divider = Brushes.Gray, HeaderLine = Brushes.Gray;
    public IBrush TabText = Brushes.White, TabActive = Brushes.White, WinBtn = Brushes.White, WinBtnHover = Brushes.Gray, ToastOk = Brushes.Black, ToastErr = Brushes.Black;
    public IBrush Busy = Brushes.Black, AvatarBorder = Brushes.Gray, SideBtn = Brushes.Black, SideBtnSel = Brushes.Black, TabUnderline = Brushes.White;
    public IBrush Hot = new SolidColorBrush(Color.Parse("#e0703a"));   // оранжево-красные значения (Издание, Сервер)
    // EN: orange-red values (Edition, Server)
    public Color SideSelFrom, SideSelTo, Glow;
    // логотипы темы и «сеть» из связанных кнопок
    // EN: theme logos and the "network" of linked buttons
    public string LogoResource = "logo.png", GameLogoResource = "eft_logo.png";
    public double LogoWidth = 112, GameLogoWidth = 410;
    public bool NetFx, BioFx;
    // доп. элементы для отдельных тем: свои иконки сайдбара, значок снизу слева, плашка кнопки «Играть»,
    // синее свечение на всех кнопках, чёрный дым при наведении на солдата
    // EN: extra elements for individual themes: custom sidebar icons, a badge at the bottom left, a "Play" button plate,
    // a blue glow on all buttons, black smoke on hovering the soldier
    public string IconServerBase = "server", IconProfileBase = "profil", SidebarBadge = "";
    public bool PlayPlate, GlowAllButtons, SmokeFx;
    /// <summary>Дождь по всей видимой площади FrameFx-картинки (см. RainOverlay) — альтернатива SmokeFx:
    /// в отличие от дыма, не привязан к наведению на фигуру, идёт постоянно по всему окну.</summary>
    /// <remarks>EN: rain across the whole visible FrameFx picture (see RainOverlay) — an alternative to SmokeFx:
    /// unlike the smoke, it isn't hover-triggered on the figure, it runs continuously across the whole window.</remarks>
    public bool RainFx;
    // сплошная металлическая окантовка по всему периметру окна; компактные квадратные значки вместо
    // широких строк в сайдбаре; «гравированный» металлический стиль подписей вкладок; отдельный,
    // всегда видимый слой бойца на фоне (не пропадает при смене фоновой картинки в настройках)
    // EN: a solid metallic border around the whole window perimeter; compact square icons instead of
    // wide rows in the sidebar; an "engraved" metallic style for tab labels; a separate,
    // always-visible soldier background layer (doesn't disappear when the background image is changed in settings)
    public bool FrameFx, CompactSidebar, MetalLabels;
    public string TitleImage = "";
    /// <summary>Ширина и верхний отступ картинки TitleImage (см. GamePage, TitleX/TitleY) — раньше были
    /// общим литералом (330, -56), подогнанным ТОЛЬКО под пропорции title_blackdivision.png (295×160);
    /// у картинки другой темы могут быть другие пропорции/прозрачные поля, и с тем же отступом верх
    /// обрезается кромкой страницы — поэтому теперь настраиваются по теме.</summary>
    /// <remarks>EN: Width and top offset of TitleImage (see GamePage, TitleX/TitleY) — used to be a shared
    /// literal (330, -56), tuned ONLY for title_blackdivision.png's proportions (295×160); another theme's
    /// image can have different proportions/transparent padding, and with the same offset its top gets
    /// clipped by the page edge — so these are now configurable per theme.</remarks>
    public double TitleWidth = 330, TitleTop = -56, TitleLeft = 745;
    public string SidebarImage = "";
    /// <summary>Декоративная рамка+фигура для FrameFx-тем (раньше была жёстко зашита как frame_bd_soldier.png
    /// для любой FrameFx-темы) — теперь каждая FrameFx-тема может задать свою картинку.</summary>
    /// <remarks>EN: the decorative frame+figure image for FrameFx themes (previously hardcoded to
    /// frame_bd_soldier.png for any FrameFx theme) — now each FrameFx theme can set its own image.</remarks>
    public string FrameImage = "frame_bd_soldier.png";
    /// <summary>Палитра частиц испарения за бойцом (см. SmokeOverlay.BlackSmokeTones/ColdMistTones): "black" —
    /// чёрный дым (Black Division), "mist" — холодный бело-голубой пар/туман (UNTAR).</summary>
    /// <remarks>EN: particle palette for the vapor behind the soldier (see SmokeOverlay.BlackSmokeTones/ColdMistTones):
    /// "black" — black smoke (Black Division), "mist" — cold pale-blue/white vapor/mist (UNTAR).</remarks>
    public string SmokeTones = "black";
    /// <summary>Если true — значок темы внизу слева (SidebarBadge) становится кнопкой переключения языка ru/en.</summary>
    /// <remarks>EN: if true, the theme's bottom-left badge (SidebarBadge) becomes a ru/en language-toggle button.</remarks>
    public bool BadgeTogglesLanguage;
    /// <summary>Отступ GameLogoResource слева (px) — по умолчанию как раньше (37), но для FrameFx-тем с более
    /// широкой непрозрачной панелью (SidebarWidthBD) логотип нужно сдвинуть правее, иначе он окажется под рамкой.</summary>
    /// <remarks>EN: left padding of GameLogoResource (px) — defaults to the old fixed value (37), but FrameFx themes
    /// with a wider opaque panel (SidebarWidthBD) need it shifted right, otherwise it sits under the frame.</remarks>
    public double GameLogoLeft = 37;
    /// <summary>Отступ содержимого левой панели от декоративной рамки картинки (px): лого, «Серверы», «Профили» не должны стоять на кромке.</summary>
    /// <remarks>EN: Padding of the left panel's content from the decorative frame image (px): the logo, "Servers", "Profiles" must not sit on the edge.</remarks>
    public double SidebarPadLeft, SidebarPadTop, SidebarPadBottom;
    public string Banner1 = "banner_eft.jpg", Banner2 = "banner_spmod.jpg", Banner3 = "banner_profile.jpg";
    public double GameLogoTop = 484;
    public Color NetBase = Color.Parse("#8fc7d8"), NetHot = Color.Parse("#ff3d8b");
}

public static class AppTheme
{
    static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));

    static IBrush Grad(string from, string to) => new LinearGradientBrush
    {
        StartPoint = new Avalonia.RelativePoint(0, 0.5, Avalonia.RelativeUnit.Relative),
        EndPoint = new Avalonia.RelativePoint(1, 0.5, Avalonia.RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse(from), 0), new GradientStop(Color.Parse(to), 1) },
    };

    public static readonly ThemeDef[] All =
    {
        // как в лаунчере Battlestate (бирюзово-тёмный + бежевая кнопка)
        // EN: like the Battlestate launcher (teal-dark + beige button)
        new()
        {
            Key = "default", Ru = "Стандартная", En = "Default", Light = false, BgResource = "bg_default.jpg",
            Bg = B("#030708"), Sidebar = B("#16191a"), SidebarBorder = B("#2b3134"), Panel = B("#e6131516"), Panel2 = B("#1a1d1f"), Line = B("#3a4144"),
            Accent = B("#cabd97"), Link = B("#9fd0de"), Danger = B("#b8433f"), Muted = B("#8f999d"), Fg = B("#f2f5f5"), Ok = B("#6bcd0e"), Warn = B("#d29922"), BtnText = B("#4a4234"),
            AccentGradient = Grad("#c9bc96", "#efeed3"),
            SideSelLine = B("#8fc7d8"), SideSelText = B("#dff3f8"), SideText = B("#a7b0b4"), SideTextOff = B("#575f63"), Divider = B("#535a5e"), HeaderLine = B("#4a5558"),
            TabText = B("#dfe6e8"), TabActive = B("#f2f5f5"), WinBtn = B("#c9d1d4"), WinBtnHover = B("#2a3033"), ToastOk = B("#f01c2b27"), ToastErr = B("#f0451f1d"),
            Busy = B("#cc030708"), AvatarBorder = B("#5b6468"), SideBtn = B("#1a1d1f"), SideBtnSel = B("#262c2f"), TabUnderline = B("#e8f0f0"),
            SideSelFrom = Color.Parse("#2a3033"), SideSelTo = Color.Parse("#16191a"), Glow = Color.Parse("#cfeaf2"),
        },
        new()
        {
            Key = "orange", Ru = "Оранжевая", En = "Orange", Light = false, BgResource = "bg_orange.jpg",
            Bg = B("#070403"), Sidebar = B("#18120d"), SidebarBorder = B("#3a2b1d"), Panel = B("#e6150f0a"), Panel2 = B("#231a12"), Line = B("#4a3827"),
            Accent = B("#f29a3c"), Link = B("#ffb55c"), Danger = B("#c9453a"), Muted = B("#a89886"), Fg = B("#fbf3ea"), Ok = B("#7bd13a"), Warn = B("#e0a030"), BtnText = B("#2b1600"),
            AccentGradient = Grad("#ee8a22", "#ffc978"),
            SideSelLine = B("#ff9f3f"), SideSelText = B("#ffe2c0"), SideText = B("#b3a393"), SideTextOff = B("#5d5246"), Divider = B("#5a4733"), HeaderLine = B("#6a5238"),
            TabText = B("#efe0cf"), TabActive = B("#fff4e6"), WinBtn = B("#d8c7b4"), WinBtnHover = B("#2e2215"), ToastOk = B("#f0302012"), ToastErr = B("#f0501c18"),
            Busy = B("#cc070403"), AvatarBorder = B("#6e5a45"), SideBtn = B("#1f160f"), SideBtnSel = B("#2d2016"), TabUnderline = B("#ffb55c"),
            SideSelFrom = Color.Parse("#3a2818"), SideSelTo = Color.Parse("#18120d"), Glow = Color.Parse("#ffb55c"),
        },
        new()
        {
            Key = "blue", Ru = "Голубая", En = "Blue", Light = false, BgResource = "bg_blue.jpg",
            Bg = B("#03080b"), Sidebar = B("#101820"), SidebarBorder = B("#223442"), Panel = B("#e60c141b"), Panel2 = B("#16212b"), Line = B("#2f4556"),
            Accent = B("#56c4f5"), Link = B("#8ad8ff"), Danger = B("#c4453f"), Muted = B("#8ea4b3"), Fg = B("#eef7fc"), Ok = B("#52d46a"), Warn = B("#d8a23a"), BtnText = B("#062234"),
            AccentGradient = Grad("#3fb2ee", "#bfeaff"),
            SideSelLine = B("#5ccbff"), SideSelText = B("#d6f1ff"), SideText = B("#9db1be"), SideTextOff = B("#4a5b67"), Divider = B("#33495a"), HeaderLine = B("#3a566a"),
            TabText = B("#dcebf4"), TabActive = B("#f2fbff"), WinBtn = B("#c3d3dd"), WinBtnHover = B("#1a2a36"), ToastOk = B("#f012282f"), ToastErr = B("#f0481c1c"),
            Busy = B("#cc03080b"), AvatarBorder = B("#46606f"), SideBtn = B("#16212b"), SideBtnSel = B("#1e2f3c"), TabUnderline = B("#8ad8ff"),
            SideSelFrom = Color.Parse("#26405a"), SideSelTo = Color.Parse("#101820"), Glow = Color.Parse("#8ad8ff"),
        },
        new()
        {
            Key = "black", Ru = "Чёрная", En = "Black", Light = false, BgResource = "bg_black.jpg",
            Bg = B("#000000"), Sidebar = B("#0b0b0b"), SidebarBorder = B("#242424"), Panel = B("#e6101010"), Panel2 = B("#181818"), Line = B("#303030"),
            Accent = B("#dcdcdc"), Link = B("#e8e8e8"), Danger = B("#c0403c"), Muted = B("#8a8a8a"), Fg = B("#f5f5f5"), Ok = B("#5fcf3a"), Warn = B("#cfa23a"), BtnText = B("#111111"),
            AccentGradient = Grad("#b4b4b4", "#f2f2f2"),
            SideSelLine = B("#e0e0e0"), SideSelText = B("#ffffff"), SideText = B("#a0a0a0"), SideTextOff = B("#4e4e4e"), Divider = B("#383838"), HeaderLine = B("#454545"),
            TabText = B("#dedede"), TabActive = B("#ffffff"), WinBtn = B("#cccccc"), WinBtnHover = B("#262626"), ToastOk = B("#f0202020"), ToastErr = B("#f0401818"),
            Busy = B("#cc000000"), AvatarBorder = B("#555555"), SideBtn = B("#161616"), SideBtnSel = B("#222222"), TabUnderline = B("#ffffff"),
            SideSelFrom = Color.Parse("#2a2a2a"), SideSelTo = Color.Parse("#0b0b0b"), Glow = Color.Parse("#ffffff"),
        },
        new()
        {
            Key = "white", Ru = "Белая", En = "White", Light = true, BgResource = "bg_white.jpg",
            Bg = B("#f3f5f7"), Sidebar = B("#ffffff"), SidebarBorder = B("#d3d9de"), Panel = B("#ebffffff"), Panel2 = B("#eef2f5"), Line = B("#ccd4da"),
            Accent = B("#2f74c9"), Link = B("#1f6fd1"), Danger = B("#c9302c"), Muted = B("#5f6b74"), Fg = B("#151a1f"), Ok = B("#2e9e0e"), Warn = B("#b57a10"), BtnText = B("#ffffff"),
            AccentGradient = Grad("#2f74c9", "#5ea4ee"),
            SideSelLine = B("#2f74c9"), SideSelText = B("#12202e"), SideText = B("#4b5760"), SideTextOff = B("#a5adb4"), Divider = B("#cfd6db"), HeaderLine = B("#c4ccd3"),
            TabText = B("#2b3640"), TabActive = B("#0d1319"), WinBtn = B("#3d4852"), WinBtnHover = B("#dfe5ea"), ToastOk = B("#f0e1f2e6"), ToastErr = B("#f0f6dddb"),
            Busy = B("#ccf3f5f7"), AvatarBorder = B("#b9c2c9"), SideBtn = B("#eef2f5"), SideBtnSel = B("#e1e7ec"), TabUnderline = B("#2f74c9"),
            SideSelFrom = Color.Parse("#dfe8f1"), SideSelTo = Color.Parse("#ffffff"), Glow = Color.Parse("#3f86df"),
            Hot = B("#c4501a"),
        },
        // корпорация TerraGroup из Escape from Tarkov: белый/ледяной фон, глубокий синий, «сеть» из связанных кнопок
        // EN: the TerraGroup corporation from Escape from Tarkov: white/icy background, deep blue, a "network" of linked buttons
        new()
        {
            Key = "terragroup", Ru = "Terragroup", En = "Terragroup", Light = true, BgResource = "bg_terragroup.jpg",
            LogoResource = "logo_terragroup.png", LogoWidth = 150, GameLogoResource = "logo_tg_big.png", GameLogoWidth = 200,
            NetFx = true, NetBase = Color.Parse("#2a4f9f"), NetHot = Color.Parse("#1f8fe0"),
            Bg = B("#e8eef2"), Sidebar = B("#f6f9fb"), SidebarBorder = B("#c5d2dc"), Panel = B("#ebffffff"), Panel2 = B("#e9f0f5"), Line = B("#b9c8d5"),
            Accent = B("#27489a"), Link = B("#1e4fb5"), Danger = B("#bf3a32"), Muted = B("#5b6b7b"), Fg = B("#0e1d44"), Ok = B("#2f9e5a"), Warn = B("#b9790f"), BtnText = B("#ffffff"),
            AccentGradient = Grad("#243f8c", "#4a78d0"),
            SideSelLine = B("#27489a"), SideSelText = B("#0e1d44"), SideText = B("#44566b"), SideTextOff = B("#a8b6c3"), Divider = B("#c3d0da"), HeaderLine = B("#b4c4d2"),
            TabText = B("#1a2c58"), TabActive = B("#08142e"), WinBtn = B("#2b3a55"), WinBtnHover = B("#d9e4ed"), ToastOk = B("#f0dfeef6"), ToastErr = B("#f0f6dcd9"),
            Busy = B("#cceef3f7"), AvatarBorder = B("#a9bac9"), SideBtn = B("#eaf1f6"), SideBtnSel = B("#dae6ef"), TabUnderline = B("#27489a"),
            SideSelFrom = Color.Parse("#d6e3f2"), SideSelTo = Color.Parse("#f6f9fb"), Glow = Color.Parse("#3e74e0"),
            Hot = B("#1e4fb5"),
        },
        // Biohazard: токсично-зелёная слизь, стальная плита, жёлтый «знак опасности»; зелёные элементы испаряются при наведении
        // EN: Biohazard: toxic-green slime, a steel plate, a yellow "hazard sign"; green elements evaporate on hover
        new()
        {
            Key = "biohazard", Ru = "Biohazard", En = "Biohazard", Light = false, BgResource = "bg_biohazard.jpg",
            SidebarImage = "sidebar_steel.jpg",
            SidebarPadLeft = 54, SidebarPadTop = 60, SidebarPadBottom = 36,
            LogoResource = "logo_bio.png", LogoWidth = 140, GameLogoResource = "eft_logo_bio.png", GameLogoWidth = 380, GameLogoTop = 464,
            Banner1 = "banner_bio_eft.jpg", Banner2 = "banner_bio_spmod.jpg", Banner3 = "banner_bio_profile.jpg",
            BioFx = true,
            Bg = B("#050806"), Sidebar = B("#0e130f"), SidebarBorder = B("#2a3a24"), Panel = B("#e60a0f0b"), Panel2 = B("#151c15"), Line = B("#33502c"),
            Accent = B("#7ddf2f"), Link = B("#a6ff4d"), Danger = B("#d2493b"), Muted = B("#8da58a"), Fg = B("#eaf5e4"), Ok = B("#7ddf2f"), Warn = B("#e6b422"), BtnText = B("#0b1a05"),
            AccentGradient = Grad("#58b51c", "#b8ff5a"),
            SideSelLine = B("#8cf03a"), SideSelText = B("#d9ffb8"), SideText = B("#b3c4ae"), SideTextOff = B("#566452"), Divider = B("#3b5233"), HeaderLine = B("#46623a"),
            TabText = B("#dfeedb"), TabActive = B("#f4ffe8"), WinBtn = B("#cfe3c8"), WinBtnHover = B("#23321d"), ToastOk = B("#f0182a12"), ToastErr = B("#f0401a14"),
            Busy = B("#cc050806"), AvatarBorder = B("#4e6a40"), SideBtn = B("#141b13"), SideBtnSel = B("#1f2a1c"), TabUnderline = B("#8cf03a"),
            SideSelFrom = Color.Parse("#d0233b18"), SideSelTo = Color.Parse("#00233b18"), Glow = Color.Parse("#7dff3a"),
            Hot = B("#e8c52a"),
        },
        // Black Division: холодная сталь, синие акценты и подсветка, чёрный дым у фигуры бойца на фоне
        // EN: Black Division: cold steel, blue accents and highlights, black smoke by the soldier figure in the background
        new()
        {
            Key = "blackdivision", Ru = "Black Division", En = "Black Division", Light = false, BgResource = "bg_blackdivision.jpg",
            // SidebarImage больше не нужен: панель сайдбара теперь часть общей присланной рамки на всё
            // окно (MainWindow делает _sideBorder.Background прозрачным для FrameFx, чтобы она была видна).
            // EN: SidebarImage is no longer needed: the sidebar panel is now part of the overall supplied frame covering
            // the whole window (MainWindow makes _sideBorder.Background transparent for FrameFx so it's visible).
            SidebarPadLeft = 54, SidebarPadTop = 60, SidebarPadBottom = 74, // было 36 — эмблема-щит (SidebarBadge) поднята на ~1см (38px) вверх
            // EN: was 36 — the shield badge (SidebarBadge) was moved up ~1cm (38px)
            LogoResource = "logo_bd.png", LogoWidth = 132, GameLogoResource = "", GameLogoWidth = 0,
            Banner1 = "banner_bd_eft.jpg", Banner2 = "banner_bd_spmod.jpg", Banner3 = "banner_bd_profile.jpg",
            IconServerBase = "server_bd", IconProfileBase = "profi_bd", SidebarBadge = "scorpio_badge.png",
            PlayPlate = true, GlowAllButtons = true, SmokeFx = true,
            FrameFx = true, CompactSidebar = true, MetalLabels = true,
            TitleImage = "title_blackdivision.png",
            Bg = B("#07080a"), Sidebar = B("#101214"), SidebarBorder = B("#2b3136"), Panel = B("#e60b0d10"), Panel2 = B("#15181b"), Line = B("#333a40"),
            Accent = B("#3fa9f5"), Link = B("#6fc3ff"), Danger = B("#c2473d"), Muted = B("#8d969e"), Fg = B("#e8edf1"), Ok = B("#5fc96a"), Warn = B("#d2a23a"), BtnText = B("#06141f"),
            AccentGradient = Grad("#1f78c4", "#6fc3ff"),
            SideSelLine = B("#3fa9f5"), SideSelText = B("#d8eeff"), SideText = B("#9aa3aa"), SideTextOff = B("#4c545a"), Divider = B("#3a4248"), HeaderLine = B("#454d53"),
            // надписи вкладок — серые, как просили, а не цветные
            // EN: tab labels — gray, as requested, not colored
            TabText = B("#aab2b8"), TabActive = B("#e8edf1"), WinBtn = B("#c7d0d6"), WinBtnHover = B("#232a2f"), ToastOk = B("#f0142024"), ToastErr = B("#f0401c1c"),
            Busy = B("#cc07080a"), AvatarBorder = B("#4b545b"), SideBtn = B("#15181b"), SideBtnSel = B("#20262a"), TabUnderline = B("#6fc3ff"),
            SideSelFrom = Color.Parse("#203038"), SideSelTo = Color.Parse("#101214"), Glow = Color.Parse("#3fa9f5"),
            Hot = B("#6fc3ff"),
        },
        // UNTAR: визуально один в один как Black Division (те же цвета/чтение интерфейса), но другая
        // рамка/боец/баннеры/лого и другие эффекты: дождь по всей картинке внутри рамки вместо чёрного
        // дыма, значок внизу слева — кнопка переключения языка ru/en.
        // EN: UNTAR: visually identical to Black Division (same colors/UI chrome), but a different
        // frame/soldier/banners/logo and different effects: rain across the whole frame picture instead
        // of black smoke, the bottom-left badge is a ru/en language-toggle button.
        new()
        {
            Key = "untar", Ru = "UNTAR", En = "UNTAR", Light = false, BgResource = "bg_untar.jpg",
            SidebarPadLeft = 54, SidebarPadTop = 60, SidebarPadBottom = 74,
            // лого (щит слева сверху) и иконки сайдбара — как попросили, переиспользуем от BD как есть.
            // GameLogoResource оставляем пустым, как у BD: надпись "ESCAPE FROM TARKOV" уже запечена
            // в саму картинку Banner1 (banner_bd_eft.jpg, переиспользуем её же) — отдельная плавающая
            // картинка поверх была лишней и стояла не на своём месте.
            // EN: the logo (top-left shield) and sidebar icons — reused from BD as-is, per request.
            // GameLogoResource stays blank, like BD: the "ESCAPE FROM TARKOV" text is already baked into
            // the Banner1 picture itself (banner_bd_eft.jpg, reused as-is) — a separate floating image on
            // top was redundant and sat in the wrong spot.
            LogoResource = "logo_bd.png", LogoWidth = 132, GameLogoResource = "", GameLogoWidth = 0,
            Banner1 = "banner_bd_eft.jpg", Banner2 = "banner_untar_spmod.jpg", Banner3 = "banner_untar_profile.jpg",
            IconServerBase = "server_bd", IconProfileBase = "profi_bd", SidebarBadge = "badge_untar.png", BadgeTogglesLanguage = true,
            PlayPlate = true, GlowAllButtons = true, RainFx = true,
            FrameFx = true, CompactSidebar = true, MetalLabels = true, FrameImage = "frame_untar_soldier.png",
            // "ESCAPE FROM TARKOV" сверху у баннера — это TitleImage (как у BD: title_blackdivision.png),
            // а не GameLogoResource (та зона ниже и у BD тоже пустая) — ошибочно обнулил это поле раньше
            // EN: the "ESCAPE FROM TARKOV" wordmark above the banner is TitleImage (same as BD's
            // title_blackdivision.png), not GameLogoResource (that other zone lower down, also blank in
            // BD) — this field was wrongly blanked out earlier
            TitleImage = "eft_logo_untar.png",
            // eft_logo_untar.png (474×216) шире и ниже, чем title_blackdivision.png (295×160) — с теми же
            // шириной/отступом верх надписи обрезался кромкой страницы (видно на скрине); чуть уже и ниже
            // EN: eft_logo_untar.png (474×216) is wider/shorter than title_blackdivision.png (295×160) — with
            // the same width/offset the top of the text got clipped by the page edge (seen in the screenshot);
            // a bit narrower and lower
            // Промерил пикселями сам файл eft_logo_untar.png: видимый текст занимает по высоте от 20.8% до
            // 82.9% картинки (остальное — прозрачные поля), а изображение (474×216) шире, чем у BD
            // (295×160), так что Uniform подгоняет по ширине и оставляет пустые поля сверху/снизу внутри
            // бокса. Отсюда точный расчёт под эту картинку: ширина поуже, чем у BD (260 вместо 330) и свой
            // верхний отступ (-30) — чтобы видимый текст не обрезался сверху кромкой страницы (y=0) и не
            // заезжал снизу на баннер (Banner1Y=95).
            // EN: Measured the eft_logo_untar.png file itself by pixel: the visible text spans 20.8%–82.9% of
            // the image's height (the rest is transparent padding), and the image (474×216) is wider than
            // BD's (295×160), so Uniform fits it to width and leaves empty padding above/below inside the
            // box. Hence the precise numbers for this image: a narrower width than BD (260 instead of 330)
            // and its own top offset (-30) — so the visible text neither clips at the page edge (y=0) above
            // nor overlaps the banner (Banner1Y=95) below.
            // по центру баннера (Banner1X=767, ширина 296 → центр 915) минус половина ширины лого (260/2=130)
            // EN: centered over the banner (Banner1X=767, width 296 → center 915) minus half the logo's width (260/2=130)
            TitleWidth = 260, TitleTop = -30, TitleLeft = 785,
            Bg = B("#07080a"), Sidebar = B("#101214"), SidebarBorder = B("#2b3136"), Panel = B("#e60b0d10"), Panel2 = B("#15181b"), Line = B("#333a40"),
            Accent = B("#3fa9f5"), Link = B("#6fc3ff"), Danger = B("#c2473d"), Muted = B("#4a4f54"), Fg = B("#e8edf1"), Ok = B("#5fc96a"), Warn = B("#d2a23a"), BtnText = B("#06141f"),
            AccentGradient = Grad("#1f78c4", "#6fc3ff"),
            SideSelLine = B("#3fa9f5"), SideSelText = B("#d8eeff"), SideText = B("#9aa3aa"), SideTextOff = B("#4c545a"), Divider = B("#3a4248"), HeaderLine = B("#454d53"),
            TabText = B("#aab2b8"), TabActive = B("#e8edf1"), WinBtn = B("#c7d0d6"), WinBtnHover = B("#232a2f"), ToastOk = B("#f0142024"), ToastErr = B("#f0401c1c"),
            Busy = B("#cc07080a"), AvatarBorder = B("#4b545b"), SideBtn = B("#15181b"), SideBtnSel = B("#20262a"), TabUnderline = B("#6fc3ff"),
            SideSelFrom = Color.Parse("#203038"), SideSelTo = Color.Parse("#101214"), Glow = Color.Parse("#3fa9f5"),
            Hot = B("#6fc3ff"),
        },
    };

    public static ThemeDef Cur { get; private set; } = All[0];

    public static ThemeDef Find(string? key) => All.FirstOrDefault(t => t.Key == key) ?? All[0];

    public static void Set(string? key) => Cur = Find(key);
}
