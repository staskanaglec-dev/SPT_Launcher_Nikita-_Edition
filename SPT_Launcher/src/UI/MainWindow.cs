using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;

namespace SptLauncher;

public sealed class MainWindow : Window
{
    readonly AppState _st = AppState.I;
    readonly ContentControl _content = new();
    readonly StackPanel _sideRows = new() { Margin = new Thickness(0, 14, 0, 0) };
    readonly Grid _tabs = new() { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,Auto,Auto"), VerticalAlignment = VerticalAlignment.Stretch };
    readonly Border _bgLayer = new();
    readonly Border _dim = new() { Background = Brushes.Black, IsHitTestVisible = false, Opacity = 0 };
    readonly Border _userBox = new() { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 24, 0) };
    // держатель подписей вкладок — обычный отступ слева (26), а у Black Division ещё и сдвиг вниз, чтобы
    // подписи не налезали на верхнюю полосу заклёпок рамки (её нижний край — y≈60 в её координатах окна)
    // EN: tab labels holder — a regular left margin (26), plus for Black Division a downward shift so that
    // the labels don't overlap the frame's top rivet strip (its bottom edge is y≈60 in the frame's own window coordinates)
    readonly Border _tabsHolder = new() { Margin = new Thickness(26, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly Border _sideBottom = new() { Margin = new Thickness(28, 0, 28, 22), VerticalAlignment = VerticalAlignment.Bottom };
    readonly Border _busy = new() { Background = AppTheme.Cur.Busy, IsVisible = false };
    readonly Border _sideBorder = new();
    readonly Border _sidePad = new();
    readonly Border _divider = new() { Height = 1, Margin = new Thickness(28, 0), VerticalAlignment = VerticalAlignment.Top };
    readonly Border _headerLine = new() { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0.7 };
    readonly Border _winButtons = new() { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
    // Black Division: присланная картинка — это рамка на ВСЁ ОКНО целиком (сайдбар + шапка + контент
    // одним куском), а не только на игровой холст: внутри самой картинки уже есть отдельная непрозрачная
    // панель слева (под кнопки «Серверы/Профили» сайдбара) и прозрачная зона справа (под бойца/баннеры),
    // ровно как на образце пользователя. Поэтому рамка — слой уровня ВСЕГО окна (добавляется в host, а не
    // внутрь «right» после сайдбара — см. конструктор), а не декорация одной игровой страницы. Картинка
    // сделана пользователем почти точно под размер окна — используется БЕЗ масштабирования, 1:1.
    // EN: Black Division: the supplied image is a frame covering the WHOLE WINDOW (sidebar + header + content
    // as one piece), not just the game canvas: the image itself already has a separate opaque
    // panel on the left (for the sidebar's "Servers/Profiles" buttons) and a transparent zone on the right (for the soldier/banners),
    // exactly as in the user's sample. So the frame is a layer at the level of the WHOLE window (added to host, not
    // inside "right" after the sidebar — see the constructor), not a decoration of a single game page. The image
    // was made by the user almost exactly matching the window size — it's used WITHOUT scaling, 1:1.
    readonly Image _bdFrame = new() { IsVisible = false, IsHitTestVisible = false, Stretch = Stretch.None,
        Width = Assets.BdFrameW, Height = Assets.BdFrameH,
        Margin = new Thickness(Assets.BdFrameOffX, Assets.BdFrameOffY, 0, 0),
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    // зона наведения для дыма — там, где на картинке стоит боец (между панелью сайдбара и правой
    // безопасной колонкой баннеров/кнопки); дым рисуется ПОД рамкой, виден только в прозрачных местах.
    // По вертикали начинается НИЖЕ шапки (105), а не с самого верха прозрачной зоны рамки (60) — иначе
    // верхние ~45 px зоны налезали бы на подписи вкладок «ИГРА/ИНФО/...» и перехватывали клики по ним.
    // EN: the hover zone for smoke — where the soldier stands in the image (between the sidebar panel and the right
    // safe column of banners/button); the smoke is drawn UNDER the frame, only visible through the transparent areas.
    // Vertically it starts BELOW the header (105), not at the very top of the frame's transparent zone (60) — otherwise
    // the top ~45 px of the zone would overlap the "GAME/INFO/..." tab labels and intercept clicks on them.
    readonly Border _bdSmokeHotspot = new() { IsVisible = false, Background = Brushes.Transparent, Width = 452, Height = 586, Margin = new Thickness(Assets.SidebarWidthBD, 105, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    TextBlock _busyText = Ui.Txt("", 16);
    Image? _logoImg;
    readonly Border _toast = new() { IsVisible = false, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, MaxWidth = 520, Margin = new Thickness(20), Padding = new Thickness(14, 10), BorderThickness = new Thickness(1), BorderBrush = Ui.Line };
    readonly TextBlock _toastText = Ui.Txt("", 13, wrap: true);
    readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(3.5) };
    Func<Control> _page = () => new Border();
    string _tab = "servers";
    CancellationTokenSource? _connectCts;
    bool _gameRunning;
    /// <summary>true, пока запущен процесс игры (между StartGameAsync и его выходом) — читает кнопка
    /// «Играть» на главном экране, чтобы показать «Запущено»/«Launched» и стать неактивной.</summary>
    /// <remarks>EN: true while the game process is running (between StartGameAsync and its exit) — read by the
    /// "Play" button on the main screen to show "Launched" and become inactive.</remarks>
    public bool GameRunning => _gameRunning;
    /// <summary>Срабатывает при каждом изменении <see cref="GameRunning"/> — на него подписывается
    /// GamePage, пока она на экране, чтобы вживую обновить кнопку «Играть».</summary>
    /// <remarks>EN: Fires on every change of <see cref="GameRunning"/> — GamePage subscribes to it
    /// while it's on screen, to update the "Play" button live.</remarks>
    public event Action? GameRunningChanged;
    void SetGameRunning(bool v) { _gameRunning = v; GameRunningChanged?.Invoke(); }

    // ---------- счётчик FPS (Настройки → Счётчик FPS) ----------
    // EN: ---------- FPS counter (Settings → FPS Counter) ----------
    FpsOverlayWindow? _fpsOverlay;
    FpsOverlayWindow? _fpsPreview;

    void StartFpsOverlay(int gamePid)
    {
        if (!_st.S.FpsOverlayEnabled) return;
        StopFpsOverlay();
        ToggleFpsPreview(false); // окошко-предпросмотр из настроек больше не нужно — сейчас покажется настоящее
        // EN: the settings preview window is no longer needed — the real one is about to be shown
        FpsMonitor.Failed += OnFpsFailed;
        // окошко создаём и подписываем ДО FpsMonitor.Start — иначе при немедленном (синхронном)
        // отказе внутри Start (например, не смог извлечь/запустить сам PresentMon.exe) это
        // единственное событие Failed проскакивает мимо ещё не созданного окошка, и оно виснет на
        // "--" навсегда, никак не показывая, что что-то пошло не так.
        // EN: the window is created and subscribed BEFORE FpsMonitor.Start — otherwise, on an immediate (synchronous)
        // failure inside Start (e.g. couldn't extract/launch PresentMon.exe itself), that
        // single Failed event would slip past the not-yet-created window, and it would hang at
        // "--" forever, with no indication that something went wrong.
        _fpsOverlay = new FpsOverlayWindow();
        _fpsOverlay.PlaceFromSettings(_st.S);
        // ShowWhenReady, а не Show() — ждёт первое реальное значение FPS (или ошибку), чтобы окошко и
        // его рамка/эффект кромки не выскакивали на экран за десятки секунд до того, как игра вообще
        // успеет что-то отрисовать (см. FpsOverlayWindow.ShowWhenReady).
        // EN: ShowWhenReady, not Show() — waits for the first real FPS value (or an error), so the window and
        // its frame/edge effect don't pop up on screen tens of seconds before the game has even
        // managed to render anything (see FpsOverlayWindow.ShowWhenReady).
        _fpsOverlay.ShowWhenReady();
        FpsMonitor.Start(gamePid);
    }

    void OnFpsFailed(string msg) => Dispatcher.UIThread.Post(() => Toast(msg, true));

    /// <summary>Вызывается со страницы настроек при изменении размера/цвета/шрифта/подложки/эффекта
    /// кромки, чтобы применить их сразу же, если счётчик (или его предпросмотр) уже показан — а не
    /// только со следующего запуска игры.</summary>
    /// <remarks>EN: Called from the settings page when the size/color/font/backing panel/edge effect
    /// changes, to apply it immediately if the counter (or its preview) is already shown — not
    /// only starting from the next game launch.</remarks>
    public void ApplyFpsOverlayStyle()
    {
        if (_fpsOverlay != null) { _fpsOverlay.ApplyStyle(_st.S); _fpsOverlay.PlaceFromSettings(_st.S); }
        if (_fpsPreview != null) { _fpsPreview.ApplyStyle(_st.S); _fpsPreview.PlaceFromSettings(_st.S); }
    }

    /// <summary>Настройки → Счётчик FPS → «Показать окошко для перетаскивания»: отдельное окошко с
    /// демо-значением (см. FpsOverlayWindow.ShowDemo), которое можно перетащить мышью, чтобы задать
    /// ручное положение, не дожидаясь запуска игры. Если настоящий счётчик уже показан поверх игры —
    /// предпросмотр не нужен, двигать нужно именно его, об этом и говорим тостом.</summary>
    /// <remarks>EN: Settings → FPS Counter → "Show a draggable preview window": a separate window with a
    /// demo value (see FpsOverlayWindow.ShowDemo), which can be dragged with the mouse to set a
    /// manual position without waiting for the game to launch. If the real counter is already shown over the game —
    /// the preview isn't needed, it's the real one that should be moved, which is what the toast tells the user.</remarks>
    public void ToggleFpsPreview(bool show)
    {
        if (show)
        {
            if (_fpsOverlay != null) { Toast(Loc.T("fpsPreviewAlready")); return; }
            if (_fpsPreview != null) return;
            _fpsPreview = new FpsOverlayWindow();
            _fpsPreview.ApplyStyle(_st.S);
            _fpsPreview.ShowDemo();
            _fpsPreview.PlaceFromSettings(_st.S);
            _fpsPreview.Show();
        }
        else
        {
            try { _fpsPreview?.Close(); } catch { }
            _fpsPreview = null;
        }
    }

    // ---------- время года (Настройки → Время года) ----------
    // EN: ---------- season (Settings → Season) ----------
    /// <summary>Перезапускает локальный сервер, чтобы он перечитал configs/weather.json с новым
    /// overrideSeason (см. SeasonService) — сервер читает этот файл только при старте, поэтому
    /// простая правка файла на лету ничего не меняет, пока процесс уже запущен.</summary>
    /// <remarks>EN: Restarts the local server so it re-reads configs/weather.json with the new
    /// overrideSeason (see SeasonService) — the server reads this file only on startup, so
    /// simply editing the file on the fly changes nothing while the process is already running.</remarks>
    public async Task RestartLocalServerAsync()
    {
        if (!ServerManager.IsRunning) { Toast(Loc.T("seasonRestartNotRunning"), true); return; }
        Busy(Loc.T("seasonRestarting"));
        ServerManager.Stop();
        var local = _st.S.Servers.First(x => x.Id == Settings.LocalServerId);
        var api = _st.Api ?? new SptApi(local);
        var progress = new Progress<string>(t => Busy(t));
        string? err;
        try { err = await ServerManager.EnsureRunningAsync(_st.S, api, progress, CancellationToken.None); }
        catch (Exception ex) { err = ex.Message; }
        Busy(null);
        Toast(err == null ? Loc.T("seasonRestartOk") : Loc.T("seasonRestartErr", err), err != null);
    }

    void StopFpsOverlay()
    {
        FpsMonitor.Failed -= OnFpsFailed;
        FpsMonitor.Stop();
        try { _fpsOverlay?.CancelReveal(); _fpsOverlay?.Close(); } catch { }
        _fpsOverlay = null;
    }

    public NetworkOverlay Network { get; } = new();
    public BioOverlay Bio { get; } = new();
    public SmokeOverlay Smoke { get; } = new();
    public RainOverlay Rain { get; } = new();
    public SnowOverlay Snow { get; } = new();
    // использует уже зарегистрированные в Network кнопки (см. NetworkOverlay.Anchors) — отдельная
    // регистрация кнопок для этого слоя не нужна, см. ButtonFxOverlay.
    // EN: uses the buttons already registered in Network (see NetworkOverlay.Anchors) — a separate
    // registration of buttons for this layer isn't needed, see ButtonFxOverlay.
    public ButtonFxOverlay ButtonFx { get; }
    /// <summary>Сервисный режим: визуальный редактор расположения/размера/файлов элементов интерфейса,
    /// см. ServiceModeOverlay. Скрыт и не перехватывает мышь, пока не включён через Настройки.</summary>
    /// <remarks>EN: Service Mode: the visual editor for positioning/sizing/replacing UI element files, see
    /// ServiceModeOverlay. Hidden and doesn't intercept the mouse until enabled from Settings.</remarks>
    public ServiceModeOverlay ServiceMode { get; }
    Border? _logoBox;
    public bool RealExit;
    public TrayService? Tray;

    public MainWindow()
    {
        ButtonFx = new ButtonFxOverlay(() => Network.Anchors);
        ServiceMode = new ServiceModeOverlay(this);
        // капли/хлопья разлетаются по ВСЕЙ безопасной зоне рамки (как и дым у BD — та же зона, просто у
        // дыма источник — наведённый бойец, а тут равномерно по площади), наведение на бойца (см.
        // _bdSmokeHotspot/Register ниже) остаётся только триггером запуска/остановки
        // EN: drops/flakes spawn across the WHOLE safe zone of the frame (same zone the BD smoke uses — just
        // smoke originates from the hovered fighter, this spreads evenly across the area); hovering the
        // fighter (see _bdSmokeHotspot/Register below) stays only the start/stop trigger
        Rain.Zone = new Rect(Assets.SidebarWidthBD, Assets.BdFrameInnerTopY, Assets.ContentSafeWidthBD, Assets.BdFrameInnerBottomY - Assets.BdFrameInnerTopY);
        Snow.Zone = Rain.Zone;
        Title = "SPT Launcher";
        Background = Ui.Bg;
        FontFamily = new FontFamily("Bahnschrift, Segoe UI, Arial");
        Icon = Assets.WindowIcon();
        var s = _st.S;
        // размер как у оригинального лаунчера, менять нельзя
        // EN: the size matches the original launcher, must not be changed
        Width = Assets.WindowWidth; Height = Assets.WindowHeight;
        CanResize = false;
        SystemDecorations = SystemDecorations.None; // без системной синей полосы, свои кнопки и перетаскивание
        // EN: no system title bar, custom buttons and dragging
        Topmost = s.AlwaysOnTop;
        if (!double.IsNaN(s.WindowX) && !double.IsNaN(s.WindowY))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint((int)s.WindowX, (int)s.WindowY);
        }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _toastTimer.Tick += (_, _) => { _toast.IsVisible = false; _toastTimer.Stop(); };
        _toast.Child = _toastText;

        { var bz = (StackPanel)BuildBusy(); _busyText = (TextBlock)bz.Children[1]; _busy.Child = bz; }

        // ----- левая панель -----
        // EN: ----- left panel -----
        var logo = new Image { Source = Assets.Logo, Width = 112, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var logoBox = new Border { Height = 104, Background = Brushes.Transparent, Child = logo, Cursor = new Cursor(StandardCursorType.Hand) };
        _logoImg = logo;
        logo.Opacity = 0.92;
        logoBox.PointerEntered += (_, _) =>
        {
            // лёгкое свечение по контуру логотипа
            // EN: a light glow around the logo's outline
            logo.Effect = new DropShadowEffect { Color = AppTheme.Cur.Glow, BlurRadius = 18, OffsetX = 0, OffsetY = 0, Opacity = 0.75 };
            logo.Opacity = 1;
        };
        logoBox.PointerExited += (_, _) => { SetLogoRest(); logo.Opacity = 0.92; };
        logoBox.PointerPressed += OnDragPressed;
        Bio.Register(logoBox);
        _logoBox = logoBox;
        LayoutService.I.Register("sidebar.logo", logoBox, AppTheme.Cur.LogoResource);
        var sideTop = new StackPanel { Children = { logoBox, _divider, _sideRows } };
        _sidePad.Child = sideTop;
        var side = new Grid { Children = { _sidePad, _sideBottom } };
        _sideBorder.Width = Assets.SidebarWidth; _sideBorder.BorderThickness = new Thickness(0, 0, 1, 0); _sideBorder.Child = side;

        // ----- правая часть: фон + шапка + страница -----
        // EN: ----- right side: background + header + page -----
        var header = new Grid { Height = 105, ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        _tabsHolder.Child = _tabs;
        header.Children.Add(_tabsHolder);
        Grid.SetColumn(_userBox, 2);
        header.Children.Add(_userBox);
        header.Children.Add(_headerLine);

        header.Background = Brushes.Transparent;
        header.PointerPressed += OnDragPressed;

        var rightGrid = new Grid { RowDefinitions = new RowDefinitions("105,*") };
        rightGrid.Children.Add(header);
        Grid.SetRow(_content, 1);
        rightGrid.Children.Add(_content);

        var right = new Grid();
        right.Children.Add(rightGrid);
        _winButtons.Child = WindowButtons();
        right.Children.Add(_winButtons);

        var main = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        main.Children.Add(_sideBorder);
        Grid.SetColumn(right, 1);
        main.Children.Add(right);

        var host = new Grid();
        // Фоновая картинка контента (_bgLayer/_dim) и дым — на уровне ВСЕГО окна, ПОД рамкой+main, а не
        // внутри «right», как раньше: у Black Division рамка теперь перекрывает весь сайдбар тоже (см.
        // комментарий у _bdFrame выше), и если бы фон контента лежал внутри main (а значит — выше рамки
        // по z-order), он бы закрашивал рамку поверх себя. Сайдбар у остальных тем по-прежнему полностью
        // непрозрачен и рисуется поверх этого слоя как раньше — для них ничего визуально не меняется.
        // EN: The content's background image (_bgLayer/_dim) and smoke — at the level of the WHOLE window, UNDER the
        // frame+main, not inside "right" as before: for Black Division the frame now also covers the whole sidebar (see
        // the comment on _bdFrame above), and if the content background were inside main (and thus above the frame
        // in z-order), it would paint over the frame. The sidebar for the other themes is still fully
        // opaque and drawn over this layer as before — nothing changes visually for them.
        host.Children.Add(_bgLayer);
        host.Children.Add(_dim);
        host.Children.Add(Smoke);
        host.Children.Add(Rain);
        host.Children.Add(Snow);
        host.Children.Add(_bdFrame);
        host.Children.Add(main);
        host.Children.Add(_bdSmokeHotspot);
        host.Children.Add(Network);   // «сеть» связанных кнопок (только в темах с NetFx)
        // EN: the "network" of linked buttons (only for themes with NetFx)
        host.Children.Add(Bio);       // зелёная слизь и испарения (только в теме Biohazard)
        // EN: green slime and vapor (only for the Biohazard theme)
        host.Children.Add(ButtonFx);  // волна/глитч/молния на кнопках — включаются в Настройки → Эффекты
        // EN: wave/glitch/lightning on buttons — enabled in Settings → Effects
        host.Children.Add(_toast);
        host.Children.Add(_busy);
        host.Children.Add(ServiceMode); // самый верхний слой — рисуется и ловит мышь поверх всего остального
        // EN: the topmost layer — drawn and catches mouse input over everything else
        Content = host;
        Smoke.Register(_bdSmokeHotspot);
        Rain.Register(_bdSmokeHotspot);
        Snow.Register(_bdSmokeHotspot);
        // клик по самой фигуре (а не наведение) переключает "погода постоянно / только при наведении" —
        // применяется сразу ко всем трём эффектам сразу (активен из них всегда только один, см. ApplyThemeColors)
        // EN: clicking the figure itself (not hovering) toggles "weather continuously / only on hover" —
        // applied at once to all three effects (only one of them is ever active, see ApplyThemeColors)
        _bdSmokeHotspot.PointerPressed += (_, _) => ToggleWeatherAlwaysOn();

        // курсор «сметает» налипший снег с кнопок/панели/бойца — координата переводится в систему Snow
        // (тот же host-слой, что и у остальных эффектов), сам Sweep() ничего не делает, если снег выключен
        // EN: the cursor "sweeps" caked-on snow off buttons/the panel/the fighter — the coordinate is
        // translated into Snow's own space (the same host layer as the other effects); Sweep() itself is a
        // no-op when snow is off
        PointerMoved += (_, e) => Snow.Sweep(e.GetPosition(Snow));

        // накопление снега на бойце (плечи/голова) убрали по просьбе — оставили только на кнопках/баннерах
        // (регистрация RegisterAccumOnControl — см. GamePage.cs/SideBadge ниже)
        // EN: snow accumulation on the fighter (shoulders/head) removed per request — kept only on
        // buttons/banners (RegisterAccumOnControl registration — see GamePage.cs/SideBadge below)

        LayoutService.I.Register("header.user", _userBox);
        LayoutService.I.Register("window.buttons", _winButtons);
        LayoutService.I.Register("sidebar.divider", _divider);

        ApplyThemeColors();
        ApplyBackground();
        BuildNav();
        _st.Changed += () => Dispatcher.UIThread.Post(() => { BuildNav(); Tray?.Rebuild(); ServiceMode.Refresh(); });
        _userBox.Background = Brushes.Transparent;
        _userBox.Cursor = new Cursor(StandardCursorType.Hand);
        _userBox.PointerEntered += (_, _) => Sfx.Hover();
        _userBox.PointerPressed += (_, e) => { e.Handled = true; OpenPlayer(); };
        Closing += OnClosing;

        // подробная хроника окна: что с ним происходило перед пропажей
        // EN: a detailed window log: what happened to it before it disappeared
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty || e.Property == IsVisibleProperty)
                { Network.Paused = !IsVisible || WindowState == WindowState.Minimized; Bio.Paused = Network.Paused; Smoke.Paused = Network.Paused; Rain.Paused = Network.Paused; Snow.Paused = Network.Paused; ButtonFx.Paused = Network.Paused; }
            if (e.Property == WindowStateProperty || e.Property == IsVisibleProperty)
                Log.Note($"Окно: {e.Property.Name}: {e.OldValue} → {e.NewValue}");
        };
        Opened += (_, _) => Log.Note("Окно открыто.");
        Closed += (_, _) => Log.Note("Окно закрыто (Closed).");
        var beat = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        beat.Tick += (_, _) => Alive.UiBeat($"{(IsVisible ? "видно" : "скрыто")}/{WindowState}");
        beat.Start();

        ShowGame();
    }

    // ---------- тема ----------
    // EN: ---------- theme ----------
    Control BuildBusy() => new StackPanel
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Spacing = 14,
        Children =
        {
            new ProgressBar { IsIndeterminate = true, Width = 280, Foreground = Ui.Accent },
            Ui.Txt("", 16),
            Ui.Btn(Loc.T("cancel"), () => _connectCts?.Cancel()),
        },
    };

    /// <summary>Перекрашивает «статичные» части окна под текущую тему.</summary>
    /// <remarks>EN: Recolors the window's "static" parts to match the current theme.</remarks>
    /// <summary>Клик по фигуре бойца (см. _bdSmokeHotspot.PointerPressed в конструкторе): переключает, идёт
    /// ли выбранная погода постоянно или только при наведении курсора — сохраняется и действует во всех
    /// темах с FrameFx, пока явно не переключат обратно.</summary>
    /// <remarks>EN: Clicking the fighter figure (see _bdSmokeHotspot.PointerPressed in the constructor):
    /// toggles whether the chosen weather runs continuously or only while hovering — saved and applies across
    /// all FrameFx themes until explicitly switched back.</remarks>
    public void ToggleWeatherAlwaysOn()
    {
        _st.S.WeatherAlwaysOn = !_st.S.WeatherAlwaysOn;
        _st.S.Save();
        Smoke.AlwaysOn = Rain.AlwaysOn = Snow.AlwaysOn = _st.S.WeatherAlwaysOn;
        Toast(_st.S.WeatherAlwaysOn
            ? (Loc.Lang == "ru" ? "Погода: идёт постоянно" : "Weather: running continuously")
            : (Loc.Lang == "ru" ? "Погода: только при наведении" : "Weather: only while hovering"));
    }

    public void ApplyThemeColors()
    {
        var t = AppTheme.Cur;
        var s = _st.S;
        if (Application.Current != null)
        {
            Application.Current.RequestedThemeVariant = t.Light ? ThemeVariant.Light : ThemeVariant.Dark;
            Application.Current.Resources["SystemAccentColor"] = ((ISolidColorBrush)t.Accent).Color;
        }
        Background = t.Bg;
        var sideImg = string.IsNullOrEmpty(t.SidebarImage) ? null : Assets.Get(t.SidebarImage);
        _sideBorder.Background = sideImg != null ? new ImageBrush(sideImg) { Stretch = Stretch.Fill } : t.Sidebar;
        _sideBorder.BorderBrush = t.SidebarBorder;
        // Black Division: рамка — это общая картинка на ВСЁ окно (см. _bdFrame), и в её левой части уже
        // нарисована собственная металлическая панель под «Серверы/Профили» — поэтому у сайдбара здесь
        // своя (более широкая, под присланный файл) ширина и прозрачный фон, чтобы была видна рамка под
        // ним, а не плоский цвет темы поверх неё.
        // EN: Black Division: the frame is one shared image covering the WHOLE window (see _bdFrame), and its left part
        // already has a drawn-in metallic panel for "Servers/Profiles" — so here the sidebar has its
        // own (wider, matching the supplied file) width and a transparent background, so the frame underneath
        // it is visible, rather than the theme's flat color over it.
        _sideBorder.Width = t.FrameFx ? Assets.SidebarWidthBD : Assets.SidebarWidth;
        if (t.FrameFx) _sideBorder.Background = Brushes.Transparent;
        // _bgLayer/_dim теперь на уровне всего окна (см. конструктор), а не внутри «right» — подвигаем их
        // правее на ширину текущего сайдбара вручную, чтобы картинка фона растягивалась ровно в старую
        // видимую область (как раньше), а не на всю ширину окна, включая скрытый под сайдбаром кусок.
        // EN: _bgLayer/_dim are now at the whole-window level (see the constructor), not inside "right" — we move them
        // right manually by the current sidebar's width, so the background image stretches exactly into the old
        // visible area (as before), rather than across the full window width, including the piece hidden under the sidebar.
        var sbw = t.FrameFx ? Assets.SidebarWidthBD : Assets.SidebarWidth;
        _bgLayer.Margin = _dim.Margin = new Thickness(sbw, 0, 0, 0);
        // Black Division: вся область страницы (_content) шире безопасной зоны рамки — справа от
        // неё начинается непрозрачная декоративная полоса с заклёпками (см. Assets.ContentSafeWidthBD),
        // и любая страница, растягивающая свой контент на всю ширину (список модов, список серверов,
        // настройки — все они внутри ScrollViewer, который по умолчанию заполняет родителя целиком),
        // заезжала бы под неё. Ограничиваем саму _content, а не правим каждую страницу по отдельности —
        // GamePage рисует Canvas фиксированной ширины и её это не сжимает (у Canvas явный Width, не Auto).
        // EN: Black Division: the whole page area (_content) is wider than the frame's safe zone — to the right of
        // it starts the opaque decorative strip with rivets (see Assets.ContentSafeWidthBD),
        // and any page that stretches its content across the full width (the mod list, the server list,
        // settings — all of them are inside a ScrollViewer, which fills its parent entirely by default)
        // would go under it. We constrain _content itself rather than fix each page separately —
        // GamePage draws a Canvas of fixed width and that isn't shrunk by this (Canvas has an explicit Width, not Auto).
        _content.HorizontalAlignment = t.FrameFx ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        _content.MaxWidth = t.FrameFx ? Assets.ContentSafeWidthBD : double.PositiveInfinity;
        // то же самое, но снизу — под нижней полосой рамки с заклёпками (симметрично правой, см. выше):
        // страница не должна прокручиваться ниже этой границы, иначе последние строки/кнопки оказываются
        // под заклёпками (пользователь увидел это внизу «Настроек» — «такая же история», что и справа).
        // EN: the same, but at the bottom — under the frame's bottom rivet strip (symmetric to the right one, see above):
        // the page must not scroll past this boundary, otherwise the last rows/buttons end up
        // under the rivets (the user saw this at the bottom of "Settings" — "the same story" as on the right).
        _content.VerticalAlignment = t.FrameFx ? VerticalAlignment.Top : VerticalAlignment.Stretch;
        _content.MaxHeight = t.FrameFx ? Assets.ContentSafeHeightBD : double.PositiveInfinity;
        // Black Division: подписи вкладок должны быть НИЖЕ верхней полосы заклёпок рамки (её нижний край —
        // y≈60), а не по центру всей шапки (y≈52 — налезало бы на заклёпки); а иконка игрока в шапке —
        // левее правой полосы заклёпок рамки (та начинается на x≈1363 от левого края окна), а не вплотную
        // к правому краю окна, как у обычных тем — иначе она частично рисуется поверх рамки.
        // Координаты сняты по пикселям образца obrazes_BD_2l.jpg (см. подробный расчёт в GamePage.cs):
        // на образце подписи вкладок прижаты почти вплотную к левому краю внутренней области рамки (а
        // не отступают от него на 26px, как у остальных тем), а иконка игрока с ником стоит СРАЗУ ПОСЛЕ
        // вкладок — в середине шапки, а не у самого правого края окна (там теперь заголовок игры).
        // EN: Black Division: tab labels must be BELOW the frame's top rivet strip (its bottom edge is
        // y≈60), not centered on the whole header (y≈52 — would overlap the rivets); and the player icon in the header is
        // to the left of the frame's right rivet strip (it starts at x≈1363 from the window's left edge), not right up
        // against the window's right edge as in the regular themes — otherwise it would be partially drawn over the frame.
        // The coordinates were taken pixel by pixel from the sample obrazes_BD_2l.jpg (see the detailed calculation in GamePage.cs):
        // in the sample the tab labels are pressed almost right up to the left edge of the frame's interior area (rather
        // than offset from it by 26px as in the other themes), and the player icon with the nickname sits RIGHT AFTER
        // the tabs — in the middle of the header, not at the window's very right edge (where the game's title now is).
        if (t.FrameFx)
        {
            _tabsHolder.VerticalAlignment = VerticalAlignment.Top; _tabsHolder.Margin = new Thickness(14, 68, 0, 0);
            _userBox.VerticalAlignment = VerticalAlignment.Top; _userBox.Margin = new Thickness(0, 78, 415, 0);
        }
        else
        {
            _tabsHolder.VerticalAlignment = VerticalAlignment.Center; _tabsHolder.Margin = new Thickness(26, 0, 0, 0);
            _userBox.VerticalAlignment = VerticalAlignment.Center; _userBox.Margin = new Thickness(0, 0, 24, 0);
        }
        // У Black Division центр панели — НЕ центр всей её ширины (277px): пользователь отметил зелёной
        // линией на скрине, что геометрический центр 277-пиксельной полосы (≈138) заметно левее того места,
        // где реально должны стоять кнопки/логотип, потому что крайние ~47px слева — это декоративная
        // клёпаная рама (нарисована внутри той же картинки), а не часть "полезной" панели. Настоящий
        // видимый центр — у отметки пользователя, то есть у середины зоны [47..277] = 162. Поэтому здесь не
        // зеркалим отступ (это давало центр по ВСЕЙ ширине, 138 — пользователь это как раз и забраковал),
        // а просто исключаем те 47px рамки из левого отступа, оставляя правый нулевым.
        // EN: For Black Division the panel's center is NOT the center of its whole width (277px): the user marked with a green
        // line on a screenshot that the geometric center of the 277-pixel strip (≈138) is noticeably left of where the
        // buttons/logo actually need to sit, because the outer ~47px on the left are the decorative
        // riveted frame (drawn inside the same image), not part of the "usable" panel. The actual
        // visible center is at the user's mark, that is, at the middle of the [47..277] zone = 162. So here we don't
        // mirror the margin (that would give the center of the WHOLE width, 138 — which the user specifically rejected),
        // we simply exclude those 47px of the frame from the left margin, leaving the right one at zero.
        const double BdRailWidth = 47;
        _sidePad.Margin = new Thickness(t.FrameFx ? BdRailWidth : t.SidebarPadLeft, t.SidebarPadTop, 0, 0);
        _sideBottom.Margin = new Thickness(t.FrameFx ? BdRailWidth : 28, 0, t.FrameFx ? 0 : 28, 22 + t.SidebarPadBottom);
        _divider.Background = t.Divider; _headerLine.Background = t.HeaderLine;
        _busy.Background = t.Busy; _toast.BorderBrush = t.Line; _toastText.Foreground = t.Fg;
        var busy = (StackPanel)BuildBusy();
        _busyText = (TextBlock)busy.Children[1];
        _busy.Child = busy;
        _winButtons.Child = WindowButtons();
        if (_logoImg != null) { _logoImg.Source = Assets.Get(t.LogoResource) ?? Assets.Logo; _logoImg.Width = t.LogoWidth; }
        // Сервисный режим: логотип — единственная строго определённая подменяемая картинка у этого
        // элемента (иконки сайдбара/аватара зависят от темы и состояния наведения, см. SideRow/SideBadge,
        // и в первой версии Сервисного режима не подменяются) — перепривязываем имя файла при каждой
        // смене темы, чтобы подмена всегда шла строго под картинку текущей темы, а не чужой.
        // EN: Service Mode: the logo is the one strictly well-defined replaceable image for this element
        // (the sidebar/avatar icons depend on the theme and hover state, see SideRow/SideBadge, and aren't
        // replaceable in Service Mode's first version) — we rebind the file name on every theme change, so a
        // replacement always targets the current theme's own image, never another theme's.
        if (_logoBox != null) LayoutService.I.Register("sidebar.logo", _logoBox, t.LogoResource);
        // глобальный выключатель (Настройки → Эффекты → «Отключить все эффекты») гасит все эти слои
        // разом, во всех темах — личные настройки FxWave/FxGlitch/FxLightning/HoverStyle при этом не
        // трогаются и сбрасываются (см. Settings.EffectsAllOff), просто подавляются, пока флажок включён
        // EN: the global toggle (Settings → Effects → "Disable all effects") turns off all these layers
        // at once, in every theme — the individual FxWave/FxGlitch/FxLightning/HoverStyle settings are not
        // touched or reset by this (see Settings.EffectsAllOff), they're simply suppressed while the flag is on
        Network.Enabled = t.NetFx && !s.EffectsAllOff;
        Bio.Enabled = t.BioFx && !s.EffectsAllOff;
        // Погода на фигуре бойца: "auto" — как задано темой (дым у BD, дождь у UNTAR), иначе — то, что
        // выбрано в Настройки → Эффекты → «Погода», независимо от темы (нужен только FrameFx, чтобы был
        // хотспот/безопасная зона для спавна частиц). AlwaysOn (клик по фигуре) применяется ко всем трём
        // сразу — реально работает только у активного из них.
        // EN: Weather on the fighter figure: "auto" — whatever the theme sets (smoke for BD, rain for
        // UNTAR), otherwise whatever is picked in Settings → Effects → "Weather", regardless of theme (only
        // needs FrameFx, for the hotspot/safe zone to spawn particles in). AlwaysOn (clicking the figure) is
        // applied to all three at once — it only actually does anything for whichever one is active.
        var weather = s.Weather == "auto" ? (t.RainFx ? "rain" : t.SmokeFx ? "smoke" : "none") : s.Weather;
        Smoke.Enabled = t.FrameFx && weather == "smoke" && !s.EffectsAllOff;
        Rain.Enabled = t.FrameFx && weather == "rain" && !s.EffectsAllOff;
        Snow.Enabled = t.FrameFx && weather == "snow" && !s.EffectsAllOff;
        Smoke.AlwaysOn = Rain.AlwaysOn = Snow.AlwaysOn = s.WeatherAlwaysOn;
        ApplyButtonFx();

        // Black Division: готовая рамка+боец (одна картинка, без искажений) — видна на любой странице,
        // не зависит от выбранной фоновой картинки в настройках
        // EN: Black Division: the ready-made frame+soldier (one image, undistorted) — visible on any page,
        // independent of the background image chosen in settings
        _bdFrame.IsVisible = t.FrameFx;
        if (t.FrameFx) _bdFrame.Source = Assets.Get(t.FrameImage);
        UpdateSmokeHotspot();

        SetLogoRest();
    }

    // БАГ (найден по жалобе пользователя: на странице «Настройки» и других не работали выпадающие
    // списки/ползунки/колесо мыши — то в одном месте экрана, то в другом): у _bdSmokeHotspot не было
    // IsHitTestVisible=false, а стоит он на уровне host — ВЫШЕ main (и значит выше вообще любой
    // страницы: Настроек, Серверов, Профилей, а не только «Игры»), поэтому его прямоугольник
    // (452×586, см. поле выше) глушил клики/скролл по всему, что оказывалось под ним, на ЛЮБОЙ
    // странице, пока была включена тема Black Division — а не только на странице «Игра», где он вообще
    // нужен (там дым должен появляться при наведении на силуэт бойца). Фикс: зона наведения активна
    // (видима и кликабельна) только когда реально открыта страница «Игра» — и обновляется при каждой
    // навигации (Navigate), а не только при смене темы.
    // EN: BUG (found from a user complaint: on the "Settings" page and others, dropdown
    // lists/sliders/mouse wheel didn't work — sometimes in one spot on screen, sometimes another): _bdSmokeHotspot lacked
    // IsHitTestVisible=false, and it sits at the host level — ABOVE main (and thus above any
    // page at all: Settings, Servers, Profiles, not just "Game"), so its rectangle
    // (452×586, see the field above) was swallowing clicks/scroll on anything under it, on ANY
    // page, while the Black Division theme was enabled — not only on the "Game" page, where it's actually
    // needed (there smoke should appear when hovering the soldier's silhouette). Fix: the hover zone is active
    // (visible and clickable) only when the "Game" page is actually open — and it's refreshed on every
    // navigation (Navigate), not only when the theme changes.
    void UpdateSmokeHotspot()
    {
        var active = AppTheme.Cur.FrameFx && _tab == "game";
        _bdSmokeHotspot.IsVisible = active;
        _bdSmokeHotspot.IsHitTestVisible = active;
    }

    /// <summary>Логотип в покое: на светлой теме добавляем тёмную тень, чтобы серебристый логотип не терялся на белом.</summary>
    /// <remarks>EN: The logo at rest: on the light theme we add a dark shadow so the silvery logo doesn't get lost on white.</remarks>
    void SetLogoRest()
    {
        if (_logoImg == null) return;
        _logoImg.Effect = AppTheme.Cur.Light
            ? new DropShadowEffect { Color = Colors.Black, BlurRadius = 6, OffsetX = 0, OffsetY = 1, Opacity = 0.55 }
            : null;
    }

    /// <summary>Смена темы на лету: перекрасить окно, фон, меню и текущую страницу.</summary>
    /// <remarks>EN: Changing the theme on the fly: recolor the window, background, menu and current page.</remarks>
    public void ApplyTheme()
    {
        ApplyThemeColors();
        ApplyBackground();
        BuildNav();
        Navigate(_page);
    }

    // ---------- свои кнопки окна и перетаскивание ----------
    // EN: ---------- custom window buttons and dragging ----------
    void OnDragPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
    }

    Control WindowButtons()
    {
        Control Btn(string geometry, IBrush hover, Action click)
        {
            var icon = new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse(geometry), Stroke = AppTheme.Cur.WinBtn, StrokeThickness = 1.3, Width = 10, Height = 10,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            var b = new Border { Width = 32, Height = 24, Background = Brushes.Transparent, Child = icon, Cursor = new Cursor(StandardCursorType.Hand) };
            b.PointerEntered += (_, _) => { b.Background = hover; Sfx.Hover(); };
            b.PointerExited += (_, _) => b.Background = Brushes.Transparent;
            b.PointerPressed += (_, e) => { e.Handled = true; click(); };
            if (AppTheme.Cur.GlowAllButtons) HoverGlow.Attach(b, () => AppTheme.Cur.Glow);
            return b;
        }

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 4, 6, 0),
            Children =
            {
                Btn("M0,5 L10,5", AppTheme.Cur.WinBtnHover, () => WindowState = WindowState.Minimized),
                Btn("M0,0 L10,10 M10,0 L0,10", Ui.B("#c42b1c"), () => Close()),
            },
        };
    }

    // ---------- фон ----------
    // EN: ---------- background ----------
    /// <summary>Применяет фон из настроек (свой файл или встроенный) и затемнение.</summary>
    /// <remarks>EN: Applies the background from settings (a custom file or embedded one) and the dimming.</remarks>
    string? _bgKey;
    Bitmap? _bgCustom;

    public void ApplyBackground()
    {
        var s = _st.S;
        Bitmap? custom = null;
        var customKey = "";
        if (!string.IsNullOrWhiteSpace(s.BackgroundPath) && File.Exists(s.BackgroundPath))
            customKey = s.BackgroundPath + "|" + File.GetLastWriteTimeUtc(s.BackgroundPath).Ticks;
        var key = customKey + "||" + AppTheme.Cur.BgResource;

        // картинка не перечитывается и не декодируется заново, если ничего не поменялось
        // EN: the image isn't re-read or re-decoded if nothing changed
        if (key != _bgKey)
        {
            if (customKey != "")
            {
                try
                {
                    var b = new Bitmap(s.BackgroundPath);
                    // другой размер не принимаем: картинка не должна заходить под левую планку
                    // EN: we don't accept a different size: the image must not extend under the left bar
                    if (b.PixelSize.Width == Assets.BgWidth && b.PixelSize.Height == Assets.BgHeight) custom = b;
                    else b.Dispose();
                }
                catch (Exception ex) { Log.Error("Background", ex); }
            }
            var bmp = custom ?? Assets.Get(AppTheme.Cur.BgResource) ?? Assets.DefaultBackground;
            _bgLayer.Background = bmp == null ? Ui.Bg : new ImageBrush(bmp) { Stretch = Stretch.Fill };
            _bgCustom?.Dispose();   // освобождаем прежнюю пользовательскую картинку
            // EN: release the previous custom image
            _bgCustom = custom;
            _bgKey = key;
        }
        ApplyDim();
    }

    /// <summary>Только затемнение — дёшево, вызывается при движении ползунка.</summary>
    /// <remarks>EN: Only the dimming — cheap, called while dragging the slider.</remarks>
    public void ApplyDim() => _dim.Opacity = Math.Clamp(_st.S.BackgroundDim, 0, 0.85);

    /// <summary>Настройки → Эффекты: включение волны/глитча/молнии на кнопках и их цвет.
    /// Вызывается при смене темы (ApplyThemeColors) и сразу при переключении тумблеров/цвета в настройках,
    /// чтобы не требовалось перезапускать лаунчер.</summary>
    /// <remarks>EN: Settings → Effects: turning the wave/glitch/lightning on buttons on and their color.
    /// Called when the theme changes (ApplyThemeColors) and immediately when toggles/color are switched in settings,
    /// so the launcher doesn't need to be restarted.</remarks>
    public void ApplyButtonFx()
    {
        var s = _st.S;
        ButtonFx.WaveEnabled = s.FxWave && !s.EffectsAllOff;
        ButtonFx.GlitchEnabled = s.FxGlitch && !s.EffectsAllOff;
        ButtonFx.LightningEnabled = s.FxLightning && !s.EffectsAllOff;
        // свой цвет из настроек, если задан и разбирается как цвет; иначе — акцент текущей темы
        // EN: a custom color from settings, if set and parses as a color; otherwise — the current theme's accent
        var custom = s.FxColor;
        ButtonFx.SetColor(() =>
        {
            if (!string.IsNullOrWhiteSpace(custom) && Color.TryParse(custom, out var c)) return c;
            return AppTheme.Cur.Glow;
        });
    }

    // ---------- навигация ----------
    // EN: ---------- navigation ----------
    public void Navigate(Func<Control> f)
    {
        _page = f; _content.Content = f(); BuildNav(); UpdateSmokeHotspot();
        // BuildNav() пересоздаёт строки меню/вкладки заново (новые Border/Grid) — если включён
        // Сервисный режим, его ручки у старых (уже выброшенных) элементов надо перестроить на новые.
        // EN: BuildNav() recreates the menu rows/tabs from scratch (new Border/Grid instances) — if
        // Service Mode is on, its handles for the old (now discarded) elements need to be rebuilt onto the new ones.
        ServiceMode.Refresh();
    }
    public void ShowServers() { _tab = "servers"; Navigate(() => ServersPage.Build(this)); }
    public void ShowProfiles() { _tab = "profiles"; Navigate(() => _st.Connected ? ProfilesPage.Build(this) : ServersPage.Build(this)); }
    public void ShowProfile() { _tab = "player"; Navigate(() => ProfilePage.Build(this)); }
    public void ShowSettings() { _tab = "settings"; Navigate(() => SettingsPage.Build(this)); }
    /// <summary>Настройки самой игры (Graphics/Sound/PostFx/Game/Control.ini) — отдельно от настроек
    /// лаунчера, кнопка рядом с «Изменить тему»/«Настройки» на главном экране.</summary>
    /// <remarks>EN: Settings of the game itself (Graphics/Sound/PostFx/Game/Control.ini) — separate from the launcher's
    /// settings, a button next to "Change theme"/"Settings" on the main screen.</remarks>
    public void ShowGameIniSettings() { _tab = "gameini"; Navigate(() => GameSettingsPage.Build(this)); }
    public void ShowInfo() { _tab = "info"; Navigate(() => InfoPage.Build(this)); }
    public void ShowGame() { _tab = "game"; Navigate(() => GamePage.Build(this)); }
    public void ShowServerLog() { _tab = "server"; ServerManager.ClearError(); Navigate(() => ServerLogPage.Build(this)); }

    /// <summary>Настройки клиентского мода NicknameIcon — отдельная страница (не всплывающее окно,
    /// им было неудобно пользоваться), открывается из вкладки "Моды" или со страницы профиля; back —
    /// куда вернуться (на то же место, откуда открыли), см. вызовы в ModsPage/ProfilePage.</summary>
    /// <remarks>EN: Settings for the client mod NicknameIcon — a separate page (not a popup window,
    /// which was awkward to use), opened from the "Mods" tab or from the profile page; back —
    /// where to return (to the same place it was opened from), see the calls in ModsPage/ProfilePage.</remarks>
    public void ShowNicknameIconSettings(string gameDir, Action back) => Navigate(() => NicknameIconSettingsPage.Build(this, gameDir, back));

    /// <summary>Настройки клиентского мода BD-Scourge sound detected (бывш. BossSense) — та же схема,
    /// что и ShowNicknameIconSettings: отдельная страница, открывается из вкладки "Моды", back — куда
    /// вернуться (см. вызов в ModsPage).</summary>
    public void ShowBossSenseSettings(string gameDir, Action back) => Navigate(() => BossSenseSettingsPage.Build(this, gameDir, back));

    /// <summary>Выбор профиля: если нет подключения — сначала подключаемся к последнему (или первому) серверу.</summary>
    /// <remarks>EN: Profile selection: if not connected — first connect to the last (or first) server.</remarks>
    public async Task OpenProfileSelectionAsync()
    {
        if (_st.Connected) { ShowProfiles(); return; }
        var s = _st.S;
        var server = s.Servers.FirstOrDefault(x => x.Id == s.PreferredServerId) ?? s.Servers.FirstOrDefault();
        if (server == null) { ShowServers(); return; }
        await ConnectAsync(server); // при успехе сам откроет выбор профиля
        // EN: on success it opens the profile selection itself
    }

    /// <summary>Кнопка «Играть» на главном экране.</summary>
    /// <remarks>EN: The "Play" button on the main screen.</remarks>
    public async Task PlayFromGameAsync()
    {
        if (!_st.Connected || _st.Active == null)
        {
            Toast(Loc.T("pickProfileHint"));
            await OpenProfileSelectionAsync();
            return;
        }
        Sfx.PlayStart();
        await StartGameAsync(false);
    }

    /// <summary>Клик по аватару справа вверху: информация об игроке (или выбор профиля).</summary>
    /// <remarks>EN: Clicking the avatar at the top right: player info (or profile selection).</remarks>
    void OpenPlayer()
    {
        if (_st.Connected && _st.Active != null) ShowProfile();
        else _ = OpenProfileSelectionAsync();
    }

    public async Task StartToolAsync()
    {
        var err = ToolService.Start(_st.S);
        if (err != null) { await Dialogs.Error(this, err); return; }
        Toast(Loc.T("toolStarted", ToolService.DisplayName(_st.S)));
    }

    /// <summary>«Страницы модов»: открывает адрес сервера в браузере.</summary>
    /// <remarks>EN: "Mod pages": opens the server's address in the browser.</remarks>
    public void OpenModPages()
    {
        var s = _st.S;
        var server = _st.Server
            ?? s.Servers.FirstOrDefault(x => x.Id == s.PreferredServerId)
            ?? s.Servers.FirstOrDefault();
        if (server == null) { Toast(Loc.T("modsNotConnected"), true); return; }
        GameService.OpenUrl(server.BaseUrl);
    }

    void BuildNav()
    {
        // левые пункты
        // EN: left-hand items
        _sideRows.Children.Clear();
        _sideRows.Children.Add(SideRow(Loc.T("navServers"), "servers", ShowServers, true, AppTheme.Cur.IconServerBase));
        _sideRows.Children.Add(SideRow(Loc.T("navProfiles"), "profiles", () => { if (_st.Active != null) ShowProfile(); else ShowProfiles(); }, _st.Connected, AppTheme.Cur.IconProfileBase));

        // значок темы снизу слева (например, эмблема Black Division), если тема его задаёт
        // EN: the theme's badge at the bottom left (e.g. the Black Division emblem), if the theme provides one
        if (!string.IsNullOrEmpty(AppTheme.Cur.SidebarBadge))
        {
            var badge = new Image { Source = Assets.Get(AppTheme.Cur.SidebarBadge), Stretch = Stretch.Uniform, MaxWidth = 150, HorizontalAlignment = HorizontalAlignment.Center };
            if (AppTheme.Cur.BadgeTogglesLanguage)
            {
                // значок темы одновременно служит кнопкой переключения языка ru/en (см. ToggleLanguage)
                // EN: the theme badge doubles as the ru/en language-toggle button (see ToggleLanguage)
                var badgeBtn = new Border { Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand), Child = badge };
                badgeBtn.PointerPressed += (_, _) => ToggleLanguage();
                _sideBottom.Child = badgeBtn;
            }
            else _sideBottom.Child = badge;
        }
        else _sideBottom.Child = null; // настройки теперь рядом с кнопкой «Играть» на главном экране
        // EN: settings are now next to the "Play" button on the main screen

        // верхние вкладки
        // EN: top tabs
        _tabs.Children.Clear();
        AddTab(0, Loc.T("navGame"), "game", ShowGame, false);
        AddTab(1, Loc.T("navInfo"), "info", ShowInfo, false);
        AddTab(2, Loc.T("navMods"), "mods", OpenModPages, true);
        AddTab(3, Loc.T("navServerLog"), "server", ShowServerLog, false);
        if (ToolService.IsConfigured(_st.S)) AddTab(4, ToolService.DisplayName(_st.S), "tool", () => _ = StartToolAsync(), false);

        // пользователь справа
        // EN: the user on the right
        var p = _st.Active;
        var name = p == null ? (_st.Connected ? _st.Server!.Name : "SPT") : (p.HasCharacter ? p.Nickname : p.Username);
        var online = _st.Connected;
        var avatar = new Border
        {
            Width = 50, Height = 50, BorderBrush = AppTheme.Cur.AvatarBorder, BorderThickness = new Thickness(1), Background = Ui.Sidebar,
            Child = new Image { Source = PlayerIcon.GetLatest(_st.S) ?? Assets.Icon, Stretch = Stretch.UniformToFill },
        };
        var info = new StackPanel
        {
            Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Spacing = 3,
            Children =
            {
                Ui.Txt(name, 16, bold: true),
                Ui.Row(6, Ui.Dot(online ? Ui.Ok : Ui.Muted), Ui.Txt(online ? Loc.T("statusOnline") : Loc.T("statusNotConnected"), 13, Ui.Fg, bold: true), Icons.Chevron(Ui.Fg)),
            },
        };
        _userBox.Child = Ui.Row(0, avatar, info);
        Network.Register("player", _userBox, name);
    }

    Control SideRow(string text, string key, Action onClick, bool enabled, string icon)
    {
        // Black Division: вместо широкой строки с подписью — компактный квадратный значок, как на образце
        // EN: Black Division: instead of a wide labeled row — a compact square icon, as in the sample
        if (AppTheme.Cur.CompactSidebar) return SideBadge(text, key, onClick, enabled, icon);

        var selected = _tab == key;
        var g = new Grid { Height = 76, ColumnDefinitions = new ColumnDefinitions("3,Auto,*") };
        g.Children.Add(new Border { Background = selected ? AppTheme.Cur.SideSelLine : Brushes.Transparent });

        // иконка слева от надписи: обычная, а при наведении — «горящая»
        // EN: the icon to the left of the label: regular, and "lit up" on hover
        var pic = new Image
        {
            Source = Assets.Get(icon + "_off.jpg"), Width = 50, Height = 50, Stretch = Stretch.Uniform,
            Margin = new Thickness(26, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            Opacity = enabled ? 1 : 0.35,
        };
        Grid.SetColumn(pic, 1);
        g.Children.Add(pic);

        var label = Ui.Txt(text, 17, selected ? AppTheme.Cur.SideSelText : (enabled ? AppTheme.Cur.SideText : AppTheme.Cur.SideTextOff));
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness(16, 0, 0, 0);
        Grid.SetColumn(label, 2);
        g.Children.Add(label);

        var row = new Border
        {
            Child = g,
            Margin = new Thickness(0, 0, 0, 4),
            Background = selected
                ? new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(AppTheme.Cur.SideSelFrom, 0), new GradientStop(AppTheme.Cur.SideSelTo, 1) },
                }
                : Brushes.Transparent,
            Cursor = enabled ? new Cursor(StandardCursorType.Hand) : Cursor.Default,
        };
        if (enabled) { Network.Register(key, row, text); Bio.Register(row); LayoutService.I.Register("nav." + key, row); } else Network.Unregister(key);
        if (enabled && AppTheme.Cur.GlowAllButtons) HoverGlow.Attach(row, () => AppTheme.Cur.Glow);
        if (enabled)
        {
            row.PointerPressed += (_, _) => onClick();
            row.PointerEntered += (_, _) => { pic.Source = Assets.Get(icon + "_on.jpg"); Sfx.Hover(); };
            row.PointerExited += (_, _) => pic.Source = Assets.Get(icon + "_off.jpg");
        }
        return row;
    }

    /// <summary>Компактный квадратный значок сайдбара для тем с CompactSidebar (Black Division):
    /// рамка-плашка с иконкой по центру, без широкой строки и подписи, синее свечение по наведению
    /// (через общий механизм GlowAllButtons).</summary>
    /// <remarks>EN: A compact square sidebar icon for themes with CompactSidebar (Black Division):
    /// a plate-frame with a centered icon, no wide row or label, a blue glow on hover
    /// (via the shared GlowAllButtons mechanism).</remarks>
    Control SideBadge(string text, string key, Action onClick, bool enabled, string icon)
    {
        var t = AppTheme.Cur;
        var selected = _tab == key;
        var pic = new Image
        {
            Source = Assets.Get(icon + "_off.jpg"), Width = 46, Height = 46, Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Opacity = enabled ? 1 : 0.35,
        };
        var badge = new Border
        {
            Width = 52, Height = 52,
            Background = t.SideBtn,
            BorderBrush = selected ? t.SideSelLine : t.SidebarBorder,
            BorderThickness = new Thickness(selected ? 2 : 1),
            Child = pic,
        };
        // снег накапливается на квадратных кнопках сайдбара (Серверы/Профили) — только у тем с рамкой
        // (CompactSidebar — это только они), тонким слоем сверху
        // EN: snow piles on the sidebar's square buttons (Servers/Profiles) — only for framed themes
        // (CompactSidebar is only them), a thin layer on top
        if (t.FrameFx) Snow.RegisterAccumOnControl(badge, maxDepth: 5, growPerSec: 0.9);
        var label = Ui.Txt(text, 14, selected ? t.TabActive : t.Muted);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness(10, 0, 0, 0);
        label.Opacity = enabled ? 1 : 0.35;
        // компактный квадратный значок + короткая подпись рядом, как на образце — не голый значок без слов
        // EN: a compact square icon + a short label next to it, as in the sample — not a bare icon without words
        var row = new Border
        {
            Height = 64, Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(6, 0, 10, 0),
            // Center, а не Left: эта раскладка используется только у тем с CompactSidebar (Black Division),
            // чья панель шире обычной — значок+подпись должны стоять по центру панели, как логотип
            // «SINGLE PLAYER TARKOV» над ними, а не прижиматься к левому краю.
            // EN: Center, not Left: this layout is only used for themes with CompactSidebar (Black Division),
            // whose panel is wider than usual — the icon+label must sit centered on the panel, like the
            // "SINGLE PLAYER TARKOV" logo above them, not pressed against the left edge.
            HorizontalAlignment = HorizontalAlignment.Center,
            Background = Brushes.Transparent,
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { badge, label } },
            Cursor = enabled ? new Cursor(StandardCursorType.Hand) : Cursor.Default,
        };
        if (enabled) { Network.Register(key, row, text); Bio.Register(row); LayoutService.I.Register("nav." + key, row); } else Network.Unregister(key);
        if (enabled && t.GlowAllButtons) HoverGlow.Attach(badge, () => t.Glow);
        if (enabled)
        {
            row.PointerPressed += (_, _) => onClick();
            row.PointerEntered += (_, _) => { pic.Source = Assets.Get(icon + "_on.jpg"); badge.BorderBrush = t.SideSelLine; label.Foreground = t.TabActive; Sfx.Hover(); };
            row.PointerExited += (_, _) => { pic.Source = Assets.Get(icon + "_off.jpg"); badge.BorderBrush = selected ? t.SideSelLine : t.SidebarBorder; label.Foreground = selected ? t.TabActive : t.Muted; };
        }
        return row;
    }

    void AddTab(int col, string text, string key, Action onClick, bool external)
    {
        var selected = _tab == key;
        var label = Ui.Txt(text.ToUpperInvariant(), 26, selected ? AppTheme.Cur.TabActive : AppTheme.Cur.TabText);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.FontWeight = FontWeight.Light;
        if (AppTheme.Cur.MetalLabels)
        {
            // «гравированные» металлические подписи вкладок — серебристый градиент вместо плоского цвета,
            // надписи остаются как просили, только стилизованы под металл
            // EN: "engraved" metallic tab labels — a silvery gradient instead of a flat color,
            // the labels stay as requested, just styled to look metallic
            label.FontWeight = FontWeight.SemiBold;
            label.Foreground = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = selected
                    ? new GradientStops { new GradientStop(Color.Parse("#f3f7fa"), 0), new GradientStop(Color.Parse("#9fb4c0"), 0.5), new GradientStop(Color.Parse("#e6edf1"), 1) }
                    : new GradientStops { new GradientStop(Color.Parse("#c3cbd1"), 0), new GradientStop(Color.Parse("#747f86"), 0.5), new GradientStop(Color.Parse("#a9b2b8"), 1) },
            };
            label.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 2, OffsetX = 0, OffsetY = 1, Opacity = 0.6 };
        }
        // справа у подписи резервируем место под значок внешней ссылки, но только у этой вкладки
        // EN: we reserve space on the right of the label for an external-link icon, but only for this tab
        var holder = new Border { Padding = new Thickness(8, 0, external ? 26 : 8, 0), Child = label };
        var underline = new Border
        {
            Height = 3, VerticalAlignment = VerticalAlignment.Bottom, IsVisible = selected,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Colors.Transparent, 0), new GradientStop(((ISolidColorBrush)AppTheme.Cur.TabUnderline).Color, 0.5), new GradientStop(Colors.Transparent, 1) },
            },
        };
        // красное свечение на вкладке «Сервер», пока в логе сервера не замечена ошибка, которую
        // пользователь ещё не видел (см. ServerManager.HasError/ClearError). Эффект вешаем на сам
        // holder (рамку вокруг подписи «СЕРВЕР») — у него есть реальные пиксели текста, от которых
        // DropShadowEffect действительно отбрасывает видимую тень; отдельный пустой прозрачный слой
        // (как было раньше) ничего не рисует — Avalonia не от чего строить тень, свечения не видно.
        // cell.Effect при этом трогает только HoverGlow (на наведении) — holder им не используется,
        // так что два эффекта друг другу не мешают и могут гореть одновременно.
        // EN: a red glow on the "Server" tab while there's an error in the server log that the
        // user hasn't seen yet (see ServerManager.HasError/ClearError). We attach the effect to the
        // holder itself (the frame around the "SERVER" label) — it has actual text pixels, from which
        // DropShadowEffect actually casts a visible shadow; a separate empty transparent layer
        // (as it was before) draws nothing — Avalonia has nothing to build a shadow from, no glow is visible.
        // cell.Effect, meanwhile, is only touched by HoverGlow (on hover) — holder doesn't use it,
        // so the two effects don't interfere with each other and can both be active at once.
        if (key == "server") AttachErrorGlow(holder);
        var cell = new Grid { Margin = new Thickness(0, 0, 4, 0), Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand) };
        cell.Children.Add(holder);
        cell.Children.Add(underline);
        if (external)
        {
            // маленький значок «открывается в браузере» в правом верхнем углу слова, как в оригинале
            // EN: a small "opens in browser" icon in the top-right corner of the word, as in the original
            var icon = new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse("M0,3 L0,10 L7,10 L7,6 M4,0 L10,0 L10,6 M10,0 L4,6"),
                Stroke = AppTheme.Cur.TabText, StrokeThickness = 1.2, Width = 11, Height = 11,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 28),
            };
            cell.Children.Add(icon);
        }
        cell.PointerPressed += (_, e) => { e.Handled = true; onClick(); }; // не даём шапке начать перетаскивание
        // EN: don't let the header start a window drag
        cell.PointerEntered += (_, _) => { if (!AppTheme.Cur.MetalLabels) label.Foreground = AppTheme.Cur.TabActive; Sfx.Hover(); };
        cell.PointerExited += (_, _) => { if (!AppTheme.Cur.MetalLabels) label.Foreground = selected ? AppTheme.Cur.TabActive : AppTheme.Cur.TabText; };
        if (AppTheme.Cur.GlowAllButtons) HoverGlow.Attach(cell, () => AppTheme.Cur.Glow);
        Network.Register(key, cell, text);
        Bio.Register(cell);
        LayoutService.I.Register("tab." + key, cell);
        Grid.SetColumn(cell, col);
        _tabs.Children.Add(cell);
    }

    /// <summary>Дышащее красное свечение вокруг подписи вкладки «Сервер» — включается, пока
    /// ServerManager.HasError true, гасится сразу при ClearError() (пользователь открыл вкладку).
    /// Обновляется по тому же LogChanged, что и сам лог — отдельного события не нужно. target — сама
    /// рамка с текстом (holder), а не пустой слой: только так Avalonia есть от чего рисовать тень.</summary>
    /// <remarks>EN: A breathing red glow around the "Server" tab label — turned on while
    /// ServerManager.HasError is true, turned off immediately on ClearError() (the user opened the tab).
    /// Updated by the same LogChanged event as the log itself — no separate event is needed. target is the
    /// actual frame with the text (holder), not an empty layer: only that way does Avalonia have something to draw a shadow from.</remarks>
    static void AttachErrorGlow(Border target)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        var clock = Stopwatch.StartNew();
        timer.Tick += (_, _) =>
        {
            var pulse = 0.55 + 0.45 * Math.Sin(clock.Elapsed.TotalSeconds * 2 * Math.PI * 1.1);
            target.Effect = new DropShadowEffect { Color = Colors.Red, BlurRadius = 10 + 10 * pulse, OffsetX = 0, OffsetY = 0, Opacity = 0.75 + 0.25 * pulse };
        };
        void Sync()
        {
            if (ServerManager.HasError) { if (!timer.IsEnabled) timer.Start(); }
            else { timer.Stop(); target.Effect = null; }
        }
        void OnLogChanged() => Dispatcher.UIThread.Post(Sync);
        ServerManager.LogChanged += OnLogChanged;
        target.DetachedFromVisualTree += (_, _) => { timer.Stop(); ServerManager.LogChanged -= OnLogChanged; };
        Sync();
    }

    // ---------- уведомления ----------
    // EN: ---------- notifications ----------
    public void Toast(string text, bool error = false)
    {
        _toastText.Text = text;
        _toast.Background = error ? AppTheme.Cur.ToastErr : AppTheme.Cur.ToastOk;
        _toast.IsVisible = true;
        _toastTimer.Stop(); _toastTimer.Start();
    }

    void Busy(string? text)
    {
        _busy.IsVisible = text != null;
        if (text != null) _busyText.Text = text;
    }

    // ---------- подключение ----------
    // EN: ---------- connection ----------
    public async Task ConnectAsync(ServerEntry server)
    {
        _connectCts?.Dispose();
        _connectCts = new CancellationTokenSource();
        var progress = new Progress<string>(t => Busy(t));
        Busy(Loc.T("connecting"));
        try
        {
            var err = await _st.ConnectAsync(server, progress, _connectCts.Token);
            Busy(null);
            if (err != null) { await Dialogs.Error(this, err); return; }
            _st.S.Save();
            ShowProfiles();
        }
        catch (OperationCanceledException) { Busy(null); }
    }

    public async Task LoginAsync(MiniProfile p)
    {
        Busy(Loc.T("connecting"));
        try
        {
            if (!await _st.Api!.LoginAsync(p.Username)) { Busy(null); await Dialogs.Error(this, Loc.T("errLogin")); return; }
            var full = await _st.Api.ProfileAsync(p.Username) ?? p;
            if (string.IsNullOrWhiteSpace(full.ProfileId)) full.ProfileId = p.ProfileId;
            _st.Active = full;
            _st.S.PreferredServerId = _st.Server!.Id;
            _st.S.PreferredProfile = p.Username;
            _st.S.Save();
            Busy(null);
            _st.Notify();
            ShowGame();
        }
        catch (Exception ex) { Busy(null); Log.Error("Login", ex); await Dialogs.Error(this, ex.Message); }
    }

    public async Task ReloadActiveAsync()
    {
        if (_st.Active == null || _st.Api == null) return;
        try
        {
            var id = _st.Active.ProfileId;
            _st.Active = await _st.Api.ProfileAsync(_st.Active.Username) ?? _st.Active;
            if (string.IsNullOrWhiteSpace(_st.Active.ProfileId)) _st.Active.ProfileId = id;
            if (_tab == "player") ShowProfile(); else { BuildNav(); Tray?.Rebuild(); ServiceMode.Refresh(); }
        }
        catch (Exception ex) { await Dialogs.Error(this, ex.Message); }
    }

    /// <summary>Автоподключение к последнему профилю (если включено в настройках).</summary>
    /// <remarks>EN: Auto-connect to the last profile (if enabled in settings).</remarks>
    public async Task AutoConnectAsync()
    {
        var s = _st.S;
        if (!s.AutoConnectLastProfile || s.PreferredServerId == 0 || string.IsNullOrEmpty(s.PreferredProfile)) return;
        var server = s.Servers.FirstOrDefault(x => x.Id == s.PreferredServerId);
        if (server == null) return;

        _connectCts = new CancellationTokenSource();
        Busy(Loc.T("connecting"));
        try
        {
            var err = await _st.ConnectAsync(server, new Progress<string>(t => Busy(t)), _connectCts.Token);
            if (err != null) { Busy(null); Toast(Loc.T("autoConnectFail", err), true); return; }
            var p = _st.Profiles.FirstOrDefault(x => x.Username == s.PreferredProfile);
            Busy(null);
            if (p == null) { Toast(Loc.T("autoProfileMissing"), true); ShowProfiles(); return; }
            await LoginAsync(p);
        }
        catch (OperationCanceledException) { Busy(null); }
    }

    // ---------- игра ----------
    // EN: ---------- game ----------
    public async Task StartGameAsync(bool wipe)
    {
        var p = _st.Active;
        if (p == null || _st.Api == null || _st.Server == null || _gameRunning) return;

        if (wipe)
        {
            if (!await Dialogs.Confirm(this, Loc.T("wipeTitle"), Loc.T("wipeWarn", p.HasCharacter ? p.Nickname : p.Username), Loc.T("wipeConfirm"), Loc.T("cancel"), danger: true)) return;
            Busy(Loc.T("wipeTitle"));
            try
            {
                var ok = await _st.Api.WipeAsync(p.Username, p.Edition);
                Busy(null);
                if (!ok) { await Dialogs.Error(this, Loc.T("errWipe")); return; }
                var id = p.ProfileId;
                _st.Active = await _st.Api.ProfileAsync(p.Username) ?? p;
                if (string.IsNullOrWhiteSpace(_st.Active.ProfileId)) _st.Active.ProfileId = id;
            }
            catch (Exception ex) { Busy(null); await Dialogs.Error(this, ex.Message); return; }
        }

        if (_st.S.ToolMode == ToolService.ModeBeforeGame && ToolService.IsConfigured(_st.S))
        {
            var terr = ToolService.Start(_st.S);
            if (terr != null) Toast(Loc.T("toolErr", ToolService.DisplayName(_st.S), terr), true);
        }

        var (error, proc, warning) = GameService.Start(_st.S, _st.Server, string.IsNullOrWhiteSpace(p.ProfileId) ? p.Username : p.ProfileId, _st.SptVersion);
        if (error != null || proc == null) { await Dialogs.Error(this, error ?? "?"); return; }

        if (warning != null) Toast(warning, true);
        Log.Note($"Игра запущена (pid {proc.Id}); свернуть лаунчер: {_st.S.MinimizeOnLaunch}; закрыть лаунчер: {_st.S.CloseOnGameStart}.");
        var startedAt = DateTime.Now;
        SetGameRunning(true);
        if (_st.S.CloseOnGameStart) { ExitApp(); return; }
        if (_st.S.MinimizeOnLaunch) WindowState = WindowState.Minimized;
        if (warning == null) Toast(Loc.T("gameRunning"));
        StartFpsOverlay(proc.Id);
        await Task.Run(() => { try { proc.WaitForExit(); } catch { } });
        StopFpsOverlay();
        SetGameRunning(false);
        Log.Note($"Игра завершилась через {(DateTime.Now - startedAt).TotalSeconds:F0} с; окно лаунчера возвращено.");
        if (_st.S.ToolMode == ToolService.ModeBeforeGame && _st.S.ToolCloseWithGame) ToolService.Stop();
        WindowState = WindowState.Normal;
        Show(); Activate();
        await ReloadActiveAsync(); // подтянуть новый уровень/статистику
        // EN: pull in the new level/stats
    }

    // ---------- язык / трей / выход ----------
    // EN: ---------- language / tray / exit ----------
    public void ApplyLanguage()
    {
        BuildNav();
        Tray?.Rebuild();
        Navigate(_page);
    }

    /// <summary>Переключает язык интерфейса ru↔en (вызывается кнопкой-значком темы, см. BadgeTogglesLanguage)
    /// и сохраняет выбор — так же, как переключатель языка в Настройках.</summary>
    /// <remarks>EN: toggles the UI language ru↔en (called by the theme badge button, see BadgeTogglesLanguage)
    /// and persists the choice — same as the language switch in Settings.</remarks>
    public void ToggleLanguage()
    {
        var next = Loc.Lang == "ru" ? "en" : "ru";
        _st.S.Language = next;
        Loc.Lang = next;
        _st.S.Save();
        ApplyLanguage();
    }

    /// <summary>Перерисовывает тему/навигацию/текущую страницу — вызывается Сервисным режимом сразу
    /// после подмены картинки/звука, чтобы новый файл стало видно/слышно без перезапуска лаунчера.</summary>
    /// <remarks>EN: Redraws the theme/navigation/current page — called by Service Mode right after an
    /// image/sound is replaced, so the new file is visible/audible without restarting the launcher.</remarks>
    public void RefreshUi()
    {
        ApplyThemeColors();
        BuildNav();
        Navigate(_page);
    }

    public void ShowFromTray()
    {
        Log.Note("Окно показано (трей или повторный запуск).");
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    public void ExitApp() { RealExit = true; Close(); }

    void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        var s = _st.S;
        if (!RealExit && s.CloseToTray && !_gameRunning)
        {
            Log.Note("Окно скрыто в трей (закрытие окна при включённом «Крестик сворачивает в трей»).");
            e.Cancel = true;
            Hide();
            return;
        }
        Log.Note($"Закрытие окна: выход (RealExit={RealExit}).");
        if (WindowState == WindowState.Normal)
        {
            s.WindowX = Position.X; s.WindowY = Position.Y;
        }
        s.Save();
        Tray?.Dispose();
        if (s.StopServerOnExit) ServerManager.Stop();
        // «перед игрой» привязана к игре, остальные режимы — к лаунчеру
        // EN: "before the game" is tied to the game, the other modes are tied to the launcher
        if (s.ToolCloseWithGame && s.ToolMode != ToolService.ModeBeforeGame) ToolService.Stop();
        StopFpsOverlay(); // на случай если лаунчер закрыли, пока игра (и счётчик FPS) ещё работает
        // EN: in case the launcher was closed while the game (and the FPS counter) was still running
    }
}
