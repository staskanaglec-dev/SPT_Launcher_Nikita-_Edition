using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace SptLauncher;

/// <summary>Маленькое отдельное окошко-счётчик FPS поверх игры: без рамки, прозрачный фон, Topmost.
/// Подписывается на FpsMonitor.FpsUpdated и просто показывает число. Размер окна считается от
/// размера шрифта в ApplyStyle (не SizeToContent — так положение в углу экрана можно посчитать сразу,
/// не дожидаясь первого цикла раскладки).
///
/// Важно: это обычное окно Windows, оно может нарисоваться ПОВЕРХ другого окна, но не поверх
/// настоящего эксклюзивного полноэкранного режима DirectX — в нём ни одно стороннее окно в принципе
/// не видно (то же самое ограничение у оверлеев Steam/Discord без отдельного хука в DX; RTSS и
/// подобные обходят это не окном, а инжектом в сам рендер игры). В оконном и безрамочном
/// полноэкранном («windowed fullscreen») режиме, которым обычно играют в SPT, всё работает как
/// обычно.</summary>
public sealed class FpsOverlayWindow : Window
{
    readonly TextBlock _text;
    readonly Border _back;
    readonly FpsEdgeFxControl _edgeFx;
    readonly Image _frame;
    readonly DispatcherTimer _topmostTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    // Чуть больше, чем FpsMonitor.StartupGraceMs (45с) — за это время FpsMonitor либо получит первый
    // кадр (OnFps покажет окошко раньше), либо сам явно сообщит об ошибке прав (OnFailed). Этот
    // таймер — просто подстраховка на случай, если по какой-то причине не сработает ни то, ни другое.
    readonly DispatcherTimer _revealFallbackTimer = new() { Interval = TimeSpan.FromSeconds(50) };
    bool _shown;

    public FpsOverlayWindow()
    {
        SystemDecorations = SystemDecorations.None;
        ShowInTaskbar = false;
        Topmost = true;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Background = Brushes.Transparent;

        _text = new TextBlock
        {
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Text = "FPS: --",
        };
        _back = new Border { CornerRadius = new CornerRadius(5), Child = _text, Cursor = new Cursor(StandardCursorType.SizeAll) };
        _edgeFx = new FpsEdgeFxControl();
        // готовая декоративная рамка-картинка (см. FrameBitmap) — поверх подложки и эффекта кромки,
        // растягивается на весь размер окошка (Stretch.Fill); IsHitTestVisible=false — не мешает
        // перетаскиванию мышью за _back под собой.
        _frame = new Image { Stretch = Stretch.Fill, IsHitTestVisible = false, IsVisible = false };
        Content = new Panel { Children = { _back, _edgeFx, _frame } };

        // перетаскивание мышью за подложку — «ручное положение в любое место» (см. Настройки → Счётчик
        // FPS). BeginMoveDrag сам ведёт системный drag и возвращается только после отпускания кнопки
        // мыши, так что сразу после него положение окна уже окончательное — просто сохраняем его.
        _back.PointerPressed += OnDragStart;

        ApplyStyle(AppState.I.S);

        FpsMonitor.FpsUpdated += OnFps;
        FpsMonitor.Failed += OnFailed;
        // некоторые игры периодически перезабирают Topmost у всех чужих окон себе — раз в 2с
        // переустанавливаем Topmost заново, стандартный трюк оверлеев поверх игр.
        _topmostTimer.Tick += (_, _) => { if (IsVisible) { Topmost = false; Topmost = true; } };
        Opened += (_, _) => _topmostTimer.Start();
        _revealFallbackTimer.Tick += (_, _) => Reveal();
        Closed += (_, _) =>
        {
            _topmostTimer.Stop(); _revealFallbackTimer.Stop();
            FpsMonitor.FpsUpdated -= OnFps; FpsMonitor.Failed -= OnFailed;
        };
    }

    /// <summary>Как Show(), но не сразу — ждёт первое РЕАЛЬНОЕ значение FPS (или явную ошибку), и
    /// только тогда появляется на экране. Раньше окошко (а с ним и декоративная рамка/эффект кромки)
    /// выскакивало в тот же миг, когда Launcher запускал процесс игры — то есть за секунды-десятки
    /// секунд до того, как игра вообще успевала что-то отрисовать и PresentMon получал первый кадр;
    /// всё это время висело пустое "FPS: --", что выглядело как «рамка появилась раньше игры». На
    /// случай, если реальных данных по какой-то причине не придёт вовсе (игра зависла при загрузке,
    /// PresentMon не смог прицепиться и т.п.) — запасной таймер всё равно покажет окошко через 8с,
    /// чтобы не создавалось впечатление, что функция тихо не работает.</summary>
    public void ShowWhenReady()
    {
        _shown = false;
        _revealFallbackTimer.Start();
    }

    /// <summary>Вызывать перед Close(), если окошко ещё ни разу не показалось (ждёт ShowWhenReady) —
    /// без этого запасной таймер мог бы «воскресить» (вызвать Show()) уже закрываемое окно, если
    /// успеет сработать между Close() и фактическим уничтожением платформенного окна.</summary>
    public void CancelReveal() { _shown = true; _revealFallbackTimer.Stop(); }

    void Reveal()
    {
        if (_shown) return;
        _shown = true;
        _revealFallbackTimer.Stop();
        Show();
    }

    void OnDragStart(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_back).Properties.IsLeftButtonPressed) return;
        try { BeginMoveDrag(e); }
        catch (Exception ex) { Log.Error("FpsOverlayWindow.Drag", ex); return; }
        var s = AppState.I.S;
        s.FpsOverlayUseManualPos = true;
        s.FpsOverlayX = Position.X;
        s.FpsOverlayY = Position.Y;
        s.Save();
    }

    /// <summary>Показывает статичное демо-значение вместо реального FPS — для предпросмотра в
    /// настройках, когда игра не запущена и реальных данных ещё нет (см. MainWindow.ToggleFpsPreview).</summary>
    public void ShowDemo() => _text.Text = "FPS: 144";

    /// <summary>Применяет размер/цвет шрифта, шрифт и цвет/прозрачность подложки из настроек —
    /// вызывается в конструкторе и заново, если пользователь меняет эти настройки, пока счётчик уже
    /// показан (см. MainWindow.ApplyFpsOverlayStyle). Сама задаёт и Width/Height окна под размер
    /// шрифта — это нужно сделать ДО PlaceAt (который считает позицию по ним).</summary>
    public void ApplyStyle(Settings s)
    {
        _text.FontSize = Math.Clamp(s.FpsOverlayFontSize, 10, 60);
        _text.Foreground = Ui.B(string.IsNullOrWhiteSpace(s.FpsOverlayTextColor) ? "#00FF00" : s.FpsOverlayTextColor);
        _text.FontFamily = string.IsNullOrWhiteSpace(s.FpsOverlayFont) ? FontFamily.Default : new FontFamily(s.FpsOverlayFont);

        var bgHex = string.IsNullOrWhiteSpace(s.FpsOverlayBgColor) ? "#000000" : s.FpsOverlayBgColor;
        var c = ((SolidColorBrush)Ui.B(bgHex)).Color;
        var alpha = (byte)Math.Round(Math.Clamp(s.FpsOverlayBgOpacity, 0, 100) / 100.0 * 255);
        _back.Background = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        _back.Padding = new Thickness(_text.FontSize * 0.5, _text.FontSize * 0.25);

        // примерная ширина под "FPS: 999" при текущем размере шрифта + отступы подложки — реальный
        // текст короче в среднем, но так число никогда не обрежется даже при 3-значном FPS.
        Width = _text.FontSize * 5.6 + _back.Padding.Left + _back.Padding.Right;
        Height = _text.FontSize * 1.5 + _back.Padding.Top + _back.Padding.Bottom;

        _edgeFx.SetMode(s.FpsOverlayEdgeFx);
        var edgeHex = string.IsNullOrWhiteSpace(s.FpsOverlayEdgeColor)
            ? (string.IsNullOrWhiteSpace(s.FpsOverlayTextColor) ? "#00FF00" : s.FpsOverlayTextColor)
            : s.FpsOverlayEdgeColor;
        _edgeFx.SetColor(((SolidColorBrush)Ui.B(edgeHex)).Color);

        _frame.Source = FrameBitmap(s.FpsOverlayFrame);
        _frame.IsVisible = _frame.Source != null;
    }

    /// <summary>Готовые рамки-картинки (присланы пользователем) для подложки счётчика FPS — чисто
    /// декоративные, "none" = без рамки (значение по умолчанию).</summary>
    static Bitmap? FrameBitmap(string key) => key switch
    {
        "tech" => Assets.Get("frame_fps_tech.png"),
        "bolts" => Assets.Get("frame_fps_bolts.png"),
        "boltsGlow" => Assets.Get("frame_fps_bolts_glow.png"),
        _ => null,
    };

    void OnFps(double fps) => Dispatcher.UIThread.Post(() => { _text.Text = $"FPS: {Math.Min(fps, 999):F0}"; ToolTip.SetTip(_back, null); Reveal(); });

    /// <summary>Раньше при отказе (нет прав/завис) только проскакивал тост на 3.5с — во время боя его
    /// легко пропустить, и окошко вечно висело на "FPS: --", неотличимо от "ещё грузится". Теперь
    /// само окошко тоже явно показывает проблему — "FPS: ?" плюс полный текст во всплывающей
    /// подсказке — а не бесконечный прочерк.</summary>
    void OnFailed(string msg) => Dispatcher.UIThread.Post(() => { _text.Text = "FPS: ?"; ToolTip.SetTip(_back, msg); Reveal(); });

    /// <summary>Ставит окно в один из углов рабочей области основного экрана. Вызывать после
    /// ApplyStyle (от него зависят Width/Height) и до Show().</summary>
    public void PlaceAt(string corner)
    {
        var area = Screens.Primary?.WorkingArea ?? Screens.All.FirstOrDefault()?.WorkingArea ?? new PixelRect(0, 0, 1920, 1080);
        const int margin = 16;
        int x = corner.Contains("Right", StringComparison.Ordinal) ? area.Right - (int)Width - margin : area.X + margin;
        int y = corner.Contains("Bottom", StringComparison.Ordinal) ? area.Bottom - (int)Height - margin : area.Y + margin;
        Position = new PixelPoint(x, y);
    }

    /// <summary>Как PlaceAt, но учитывает «ручное» положение (см. Settings.FpsOverlayUseManualPos) —
    /// пользователь мог перетащить окошко мышью в прошлый раз (см. OnDragStart), тогда встаём туда же,
    /// иначе — как раньше, по выбранному углу экрана. Координаты на всякий случай поджимаются к
    /// границам рабочей области — вдруг с прошлого раза сменилось разрешение/число мониторов.</summary>
    public void PlaceFromSettings(Settings s)
    {
        if (!s.FpsOverlayUseManualPos || double.IsNaN(s.FpsOverlayX) || double.IsNaN(s.FpsOverlayY))
        {
            PlaceAt(s.FpsOverlayCorner);
            return;
        }
        var area = Screens.Primary?.WorkingArea ?? Screens.All.FirstOrDefault()?.WorkingArea ?? new PixelRect(0, 0, 1920, 1080);
        var x = (int)Math.Clamp(s.FpsOverlayX, area.X, Math.Max(area.X, area.Right - Width));
        var y = (int)Math.Clamp(s.FpsOverlayY, area.Y, Math.Max(area.Y, area.Bottom - Height));
        Position = new PixelPoint(x, y);
    }
}
