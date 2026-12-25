using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace SptLauncher;

/// <summary>
/// Визуальный редактор Сервисного режима: полупрозрачный баннер сверху + пунктирные рамки-ручки вокруг
/// элементов, зарегистрированных в LayoutService. Рамку можно перетащить мышью (смещение), потянуть за
/// жёлтый уголок (масштаб) и — если у элемента есть подменяемый файл — заменить его своей картинкой/
/// звуком строго того же формата и размера (кнопка ⟳, см. AssetReplaceService). Сам оверлей не трогает
/// обычную раскладку окна: он прозрачен и не ловит мышь, пока Сервисный режим выключен.
/// </summary>
/// <remarks>
/// EN: Service Mode's visual editor: a translucent banner on top + dashed handle frames around elements
/// registered in LayoutService. A frame can be dragged with the mouse (offset), its yellow corner dragged
/// (scale), and — if the element has a replaceable file — its image/sound replaced with the user's own
/// file strictly matching the format and size (the ⟳ button, see AssetReplaceService). The overlay itself
/// doesn't touch the window's normal layout: it's transparent and doesn't catch the mouse while Service
/// Mode is off.
/// </remarks>
public sealed class ServiceModeOverlay : Canvas
{
    readonly MainWindow _owner;
    readonly TextBlock _bannerText;
    readonly Border _soundsHost = new();
    readonly Border _banner;
    readonly List<Control> _handles = new();

    public bool Active { get; private set; }

    public ServiceModeOverlay(MainWindow owner)
    {
        _owner = owner;
        IsVisible = false;
        IsHitTestVisible = false;
        // Background НЕ задаём (остаётся null): Canvas с заданным Background (даже прозрачным!) сам
        // становится целью попадания мыши по всей своей площади и глушит клики по всему, что под ним —
        // поэтому пустые места оверлея (где нет ручки) должны пропускать клик насквозь, к обычным
        // кнопкам/вкладкам лаунчера под ними (иначе в Сервисном режиме невозможно переключиться на
        // другую страницу). Сами ручки (ниже) НАРОЧНО задают себе непрозрачный/прозрачный Background,
        // чтобы ловить клик только в своих малых размерах.
        // EN: Background is deliberately left unset (null): a Canvas with a Background set (even a
        // transparent one!) becomes a hit-test target across its entire area and swallows clicks on
        // anything underneath it — so empty spots on the overlay (where there's no handle) must let the
        // click pass straight through to the launcher's normal buttons/tabs below (otherwise you couldn't
        // switch to another page while in Service Mode). The handles themselves (below) deliberately set
        // their own Background, to catch a click only within their own small size.

        _bannerText = Ui.Txt("", 12, Ui.B("#ffe08a"), wrap: true);

        var saveBtn = Ui.Btn(Loc.T("svcSaveAll"), () => { LayoutService.I.Save(); _owner.Toast(Loc.T("svcSaved")); }, accent: true);
        var resetBtn = Ui.Btn(Loc.T("svcResetAll"), async () =>
        {
            if (!await Dialogs.Confirm(_owner, Loc.T("setServiceMode"), Loc.T("svcResetAllConfirm"), Loc.T("svcResetAll"), Loc.T("cancel"), danger: true)) return;
            LayoutService.I.ResetAll();
            LayoutService.I.Save();
            SetLeft(_banner, 0); SetTop(_banner, 0); // сброс позиции и самой панели Сервисного режима
            Rebuild();
        }, danger: true);
        var exitBtn = Ui.Btn(Loc.T("svcExit"), Stop);

        // красная точка-ручка — сама панель Сервисного режима тоже можно перетащить (например, если
        // она закрывает собой вкладки «Игра»/«Инфо» и т.п. сверху окна); КРАСНЫЙ цвет специально
        // отличает её от жёлтых ручек обычных элементов, чтобы не перепутать «подвинуть саму панель»
        // с «подвинуть элемент лаунчера».
        // EN: a red dot-handle — the Service Mode panel itself can also be dragged (e.g. if it covers
        // the "Game"/"Info" etc. tabs at the top of the window); RED is deliberately different from the
        // yellow element handles, so "move the panel itself" isn't confused with "move a launcher element".
        var bannerGrip = new Border
        {
            Width = 16, Height = 16, Background = Brushes.Red, CornerRadius = new CornerRadius(8),
            Cursor = new Cursor(StandardCursorType.SizeAll), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "✥", FontSize = 10, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };

        _banner = new Border
        {
            Width = Assets.WindowWidth,
            Background = Ui.B("#e6161a12"),
            BorderBrush = Ui.B("#ffb020"),
            BorderThickness = new Thickness(0, 0, 0, 2),
            Padding = new Thickness(18, 10),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal, Spacing = 14, VerticalAlignment = VerticalAlignment.Center,
                        Children = { bannerGrip, Ui.Txt(Loc.T("setServiceMode").ToUpperInvariant(), 15, Ui.B("#ffb020"), bold: true), saveBtn, resetBtn, exitBtn },
                    },
                    _bannerText,
                    _soundsHost,
                },
            },
        };

        var bp = LayoutService.I.Get("svc.banner");
        SetLeft(_banner, bp.OffsetX); SetTop(_banner, bp.OffsetY);

        Point? bannerDragStart = null; double bannerStartX = 0, bannerStartY = 0;
        bannerGrip.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            e.Handled = true;
            bannerDragStart = e.GetPosition(this);
            var l = LayoutService.I.Get("svc.banner");
            bannerStartX = l.OffsetX; bannerStartY = l.OffsetY;
            e.Pointer.Capture(bannerGrip);
        };
        bannerGrip.PointerMoved += (_, e) =>
        {
            if (bannerDragStart == null) return;
            var p = e.GetPosition(this);
            var nx = bannerStartX + (p.X - bannerDragStart.Value.X);
            var ny = bannerStartY + (p.Y - bannerDragStart.Value.Y);
            LayoutService.I.SetOffset("svc.banner", nx, ny);
            SetLeft(_banner, nx); SetTop(_banner, ny);
        };
        bannerGrip.PointerReleased += (_, e) => { bannerDragStart = null; e.Pointer.Capture(null); LayoutService.I.Save(); };
        bannerGrip.PointerCaptureLost += (_, _) => bannerDragStart = null;

        Children.Add(_banner);
    }

    // ---------- вход: пароль задаётся при первом входе, дальше спрашивается при каждом открытии ----------
    // EN: ---------- entry: the password is set on first entry, then asked on every open ----------
    public async Task RequestToggleAsync()
    {
        if (Active) { Stop(); return; }

        var data = LayoutService.I.Data;
        if (!data.HasPassword)
        {
            var pw1 = Dialogs.Input(""); pw1.PasswordChar = '•';
            var pw2 = Dialogs.Input(""); pw2.PasswordChar = '•';
            var body = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    Ui.Txt(Loc.T("svcSetPwText"), 13, Ui.Muted, wrap: true),
                    Dialogs.Labeled(Loc.T("svcPwNew"), pw1),
                    Dialogs.Labeled(Loc.T("svcPwRepeat"), pw2),
                },
            };
            var ok = await Dialogs.Form(_owner, Loc.T("svcSetPwTitle"), body, Loc.T("svcOpen"), Loc.T("cancel"), validate: () =>
            {
                if (string.IsNullOrEmpty(pw1.Text)) return Loc.T("svcPwEmpty");
                if (pw1.Text != pw2.Text) return Loc.T("svcPwWrong");
                return null;
            });
            if (!ok) return;
            data.SetPassword(pw1.Text!);
            Start();
            return;
        }

        var input = Dialogs.Input(""); input.PasswordChar = '•';
        var ok2 = await Dialogs.Form(_owner, Loc.T("svcEnterPwTitle"),
            new StackPanel { Spacing = 10, Children = { Ui.Txt(Loc.T("svcEnterPwText"), 13, Ui.Muted, wrap: true), input } },
            Loc.T("svcOpen"), Loc.T("cancel"),
            validate: () => data.CheckPassword(input.Text ?? "") ? null : Loc.T("svcPwWrong"));
        if (!ok2) return;
        Start();
    }

    void Start()
    {
        Active = true;
        IsVisible = true;
        IsHitTestVisible = true;
        _bannerText.Text = Loc.T("svcBanner");
        Rebuild();
        // если сейчас открыта страница «Настройки», у её разделов должны сразу появиться ручки
        // перетаскивания (см. SettingsPage.Reorderable) — без этого они бы появились только после
        // ухода со страницы и возврата на неё.
        // EN: if the "Settings" page is currently open, its sections should immediately get drag
        // handles (see SettingsPage.Reorderable) — without this they'd only appear after leaving the
        // page and coming back to it.
        _owner.Navigate(() => SettingsPage.Build(_owner));
    }

    void Stop()
    {
        if (!Active) return;
        Active = false;
        LayoutService.I.Save();
        IsVisible = false;
        IsHitTestVisible = false;
        // убираем ручки перетаскивания разделов настроек сразу, а не только после ухода со страницы
        // и возврата на неё
        // EN: remove the settings-section drag handles right away, not only after leaving the page and
        // coming back to it
        _owner.Navigate(() => SettingsPage.Build(_owner));
    }

    /// <summary>Перестраивает ручки — вызывается явно (а не по таймеру: периодическая пересборка рвала
    /// захват мыши прямо во время перетаскивания, из-за чего курсор мигал, а само перетаскивание не
    /// работало) после любого события, которое могло заменить/пересоздать зарегистрированные элементы —
    /// смена страницы/вкладки (см. MainWindow.Navigate), сброс, подмена файла.</summary>
    /// <remarks>EN: Rebuilds the handles — called explicitly (not on a timer: a periodic rebuild broke
    /// mouse capture mid-drag, which is why the cursor flickered and dragging didn't work at all) after any
    /// event that could have replaced/recreated the registered elements — a page/tab change (see
    /// MainWindow.Navigate), a reset, a file replacement.</remarks>
    public void Refresh()
    {
        if (!Active) return;
        Rebuild();
        // сразу после смены страницы (например, при переходе на «Игра» с её большими баннерами)
        // Avalonia ещё не успела посчитать размеры/позиции новых элементов — на этот момент ручки могли
        // бы посчитаться по нулевым размерам и вообще не появиться. Поэтому пересчитываем ручки ещё раз
        // на следующем кадре, когда раскладка уже точно готова.
        // EN: right after a page change (e.g. navigating to "Game" with its big banners) Avalonia hasn't
        // measured/arranged the new elements yet — at that moment handles could be computed against
        // zero sizes and simply not show up at all. So we recompute the handles again on the next frame,
        // once layout is definitely done.
        Dispatcher.UIThread.Post(() => { if (Active) Rebuild(); }, DispatcherPriority.Loaded);
    }

    // ---------- на время перетаскивания/изменения размера прячем всю разметку Сервисного режима ----------
    // EN: ---------- hide the whole Service Mode overlay while a drag/resize gesture is in progress ----------
    /// <summary>Счётчик вложенности — на случай если вдруг окажется активен больше одного жеста
    /// одновременно (не должно случаться с одной мышью, но так безопаснее, чем просто bool).</summary>
    /// <remarks>EN: A nesting counter — in case more than one gesture is ever active at once (shouldn't
    /// happen with a single mouse, but this is safer than a plain bool).</remarks>
    int _dragHideDepth;

    /// <summary>Прячет баннер и все пунктирные рамки/ручки (но НЕ сами элементы лаунчера под ними —
    /// только оформление Сервисного режима), чтобы было видно, как кнопка/вкладка/баннер будет
    /// выглядеть по-настоящему, без разметки поверх неё.</summary>
    /// <remarks>EN: Hides the banner and every dashed frame/handle (but NOT the launcher elements
    /// underneath — only Service Mode's own decoration), so it's clear how the button/tab/banner will
    /// actually look, without the overlay drawn over it.</remarks>
    void BeginDragHide()
    {
        _dragHideDepth++;
        Opacity = 0;
    }

    void EndDragHide()
    {
        _dragHideDepth = Math.Max(0, _dragHideDepth - 1);
        if (_dragHideDepth == 0) Opacity = 1;
    }

    // ---------- перестройка ручек поверх текущих зарегистрированных элементов ----------
    // EN: ---------- rebuilding the handles over the currently registered elements ----------
    void Rebuild()
    {
        foreach (var h in _handles) Children.Remove(h);
        _handles.Clear();
        _soundsHost.Child = BuildSoundsRow();

        foreach (var (id, control, asset) in LayoutService.I.Snapshot())
        {
            if (!control.IsEffectivelyVisible) continue;
            var topLeft = control.TranslatePoint(new Point(0, 0), this) ?? new Point(0, 0);
            var layout = LayoutService.I.Get(id);
            var scale = layout.Scale <= 0.1 ? 1.0 : layout.Scale;
            var w = Math.Max(18, control.Bounds.Width * scale);
            var h = Math.Max(18, control.Bounds.Height * scale);
            var frame = BuildHandle(id, control, asset, w, h);
            SetLeft(frame, topLeft.X); SetTop(frame, topLeft.Y);
            Children.Add(frame);
            _handles.Add(frame);
        }
    }

    Control BuildHandle(string id, Control target, string? asset, double w, double h)
    {
        var grid = new Grid { Width = w, Height = h };

        // пунктирная рамка — только для вида, клик сквозь неё проходит к обычной кнопке под ней
        // EN: the dashed outline — visual only, a click passes straight through it to the normal button underneath
        grid.Children.Add(new Avalonia.Controls.Shapes.Rectangle
        {
            Stroke = Ui.B("#ffb020"), StrokeThickness = 2,
            StrokeDashArray = new AvaloniaList<double> { 4, 3 },
            Fill = Brushes.Transparent, IsHitTestVisible = false,
        });

        // маленькая «ручка» перемещения сверху по центру — специально НЕ на весь элемент: если
        // накрыть перетаскиванием всю площадь целиком, обычный клик по кнопке/вкладке под ней вообще
        // перестаёт работать, и из Сервисного режима некуда будет перейти на другую страницу.
        // EN: a small "move" grip at the top-center — deliberately NOT covering the whole element: if
        // dragging covered the entire area, an ordinary click on the button/tab underneath would stop
        // working altogether, and there'd be nowhere to navigate to from inside Service Mode.
        var grip = new Border
        {
            Width = 16, Height = 16, Background = Ui.B("#ffb020"), CornerRadius = new CornerRadius(3),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -18, 0, 0), Cursor = new Cursor(StandardCursorType.SizeAll),
            Child = new TextBlock { Text = "✥", FontSize = 11, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        Point? dragStart = null; double startOx = 0, startOy = 0;
        grip.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            e.Handled = true;
            dragStart = e.GetPosition(this);
            var l = LayoutService.I.Get(id);
            startOx = l.OffsetX; startOy = l.OffsetY;
            e.Pointer.Capture(grip);
            BeginDragHide();
        };
        grip.PointerMoved += (_, e) =>
        {
            if (dragStart == null) return;
            var p = e.GetPosition(this);
            LayoutService.I.SetOffset(id, startOx + (p.X - dragStart.Value.X), startOy + (p.Y - dragStart.Value.Y));
            var np = target.TranslatePoint(new Point(0, 0), this) ?? new Point(0, 0);
            SetLeft(grid, np.X); SetTop(grid, np.Y);
        };
        grip.PointerReleased += (_, e) => { dragStart = null; e.Pointer.Capture(null); EndDragHide(); };
        // если захват мыши прервался как-то иначе (например, окно потеряло фокус посреди
        // перетаскивания) — всё равно обязательно вернуть разметку Сервисного режима, иначе она
        // останется невидимой навсегда.
        // EN: if the mouse capture is lost some other way (e.g. the window loses focus mid-drag) —
        // still make sure the Service Mode overlay comes back, otherwise it would stay invisible forever.
        grip.PointerCaptureLost += (_, _) => { if (dragStart != null) { dragStart = null; EndDragHide(); } };
        grid.Children.Add(grip);

        // жёлтый уголок снизу справа — масштаб
        // EN: the yellow bottom-right corner — scale
        var corner = new Border
        {
            Width = 14, Height = 14, Background = Ui.B("#ffb020"), CornerRadius = new CornerRadius(3),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, -6, -6), Cursor = new Cursor(StandardCursorType.BottomRightCorner),
        };
        Point? scaleStart = null; double startScale = 1, startDist = 1;
        corner.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            e.Handled = true;
            scaleStart = e.GetPosition(this);
            startScale = LayoutService.I.Get(id).Scale <= 0.1 ? 1.0 : LayoutService.I.Get(id).Scale;
            startDist = Math.Max(40, w + h);
            e.Pointer.Capture(corner);
            BeginDragHide();
        };
        corner.PointerMoved += (_, e) =>
        {
            if (scaleStart == null) return;
            var p = e.GetPosition(this);
            var delta = (p.X - scaleStart.Value.X) + (p.Y - scaleStart.Value.Y);
            LayoutService.I.SetScale(id, startScale + delta / startDist);
        };
        corner.PointerReleased += (_, e) => { scaleStart = null; e.Pointer.Capture(null); EndDragHide(); };
        corner.PointerCaptureLost += (_, _) => { if (scaleStart != null) { scaleStart = null; EndDragHide(); } };
        grid.Children.Add(corner);

        // маленькая кнопка сброса именно этого элемента
        // EN: a small reset button for just this element
        var reset = Ui.Btn("×", () => { LayoutService.I.ResetOne(id); Rebuild(); });
        reset.FontSize = 11; reset.Padding = new Thickness(6, 1); reset.MinWidth = 0;
        reset.HorizontalAlignment = HorizontalAlignment.Left; reset.VerticalAlignment = VerticalAlignment.Top;
        reset.Margin = new Thickness(-10, -16, 0, 0);
        grid.Children.Add(reset);

        // если у элемента есть подменяемый файл — кнопка «заменить» в правом верхнем углу
        // EN: if the element has a replaceable file — a "replace" button in the top-right corner
        if (asset != null)
        {
            var swap = Ui.Btn("⟳", () => _ = ReplaceAssetAsync(asset));
            swap.FontSize = 11; swap.Padding = new Thickness(6, 1); swap.MinWidth = 0;
            swap.HorizontalAlignment = HorizontalAlignment.Right; swap.VerticalAlignment = VerticalAlignment.Top;
            swap.Margin = new Thickness(0, -16, -10, 0);
            grid.Children.Add(swap);
        }

        return grid;
    }

    // ---------- звуки (глобальные, не привязаны к одному элементу — отдельная строка в баннере) ----------
    // EN: ---------- sounds (global, not tied to a single element — a separate row in the banner) ----------
    Control BuildSoundsRow()
    {
        Control Row(string label, string resource)
        {
            var replaced = AssetOverrides.Has(resource);
            var status = Ui.Txt(replaced ? "✓" : "—", 12, replaced ? Ui.B("#7ddf2f") : Ui.Muted);
            var replaceBtn = Ui.Btn(Loc.T("svcReplace"), () => _ = ReplaceAssetAsync(resource));
            var resetBtn = Ui.Btn(Loc.T("svcResetOne"), () =>
            {
                AssetReplaceService.Reset(resource);
                _owner.Toast(Loc.T("svcReplaceReset"));
                Rebuild();
            });
            return new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center,
                Children = { Ui.Txt(label, 13, Ui.Fg), status, replaceBtn, resetBtn },
            };
        }
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 24,
            Children =
            {
                Ui.Txt(Loc.T("svcSoundsSection") + ":", 13, Ui.B("#ffb020"), bold: true),
                Row(Loc.T("svcSoundStart"), "queue_ready.wav"),
                Row(Loc.T("svcSoundHover"), "volume_check.wav"),
            },
        };
    }

    // ---------- замена файла: выбор с диска → строгая проверка размера/формата → подмена ----------
    // EN: ---------- replacing a file: pick from disk → strict size/format check → swap ----------
    async Task ReplaceAssetAsync(string resourceName)
    {
        var ext = Path.GetExtension(resourceName);
        var r = await _owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            Title = Loc.T("svcReplaceTitle", resourceName),
            FileTypeFilter = new[] { new FilePickerFileType(Loc.T("svcReplace")) { Patterns = new[] { "*" + ext } } },
        });
        var path = r.FirstOrDefault()?.TryGetLocalPath();
        if (path == null) return;

        var err = AssetReplaceService.Validate(resourceName, path);
        if (err != null) { await Dialogs.Error(_owner, Loc.T("svcReplaceHint") + "\n\n" + err); return; }

        AssetReplaceService.Apply(resourceName, path);
        _owner.RefreshUi();
        _owner.Toast(Loc.T("svcReplaceOk"));
        Rebuild();
    }
}
