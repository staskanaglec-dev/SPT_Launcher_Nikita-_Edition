using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace SptLauncher;

/// <summary>
/// Слой «сети» поверх окна: кнопки лаунчера — узлы графа, между ними тянутся светящиеся волокна с бегущими частицами.
/// При наведении на кнопку вспыхивают её связи, соседние узлы подсвечиваются, рядом появляется карточка.
/// По клику по узлу вдоль его связей уходит световой импульс. Рисуется только в темах с включённым NetFx.
/// </summary>
/// <remarks>EN: A "network" layer over the window: launcher buttons are graph nodes, with glowing fibers carrying
/// moving particles stretched between them. Hovering a button flares its links, highlights neighboring nodes,
/// and shows a card nearby. Clicking a node sends a light pulse along its links. Only drawn in themes with NetFx enabled.
/// </remarks>
public sealed class NetworkOverlay : Control
{
    sealed class Node
    {
        public string Id = "";
        public string Title = "";
        public Control? Anchor;
        public double Level;            // 0..1, плавная «подсвеченность»
        // EN: 0..1, smooth "highlight" amount
    }

    // Кто с кем связан (если одного из узлов сейчас нет на экране — связь пропускается)
    // EN: Who is linked to whom (if one of the nodes is not currently on screen, the link is skipped)
    static readonly (string A, string B)[] Edges =
    {
        ("servers", "profiles"), ("profiles", "player"), ("servers", "game"), ("game", "info"), ("info", "mods"),
        ("mods", "tool"), ("mods", "player"), ("game", "play"), ("player", "play"), ("play", "theme"),
        ("theme", "settings"), ("settings", "play"), ("b1", "b2"), ("b2", "b3"), ("b3", "play"),
        ("b3", "profiles"), ("b1", "game"), ("b2", "mods"), ("tool", "player"),
    };

    readonly Dictionary<string, Node> _nodes = new();
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, string> _attached = new();
    readonly Dictionary<string, double> _bursts = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(66) };
    readonly Stopwatch _clock = Stopwatch.StartNew();
    string? _hover;
    double _last;
    bool _enabled, _paused;

    public NetworkOverlay()
    {
        IsHitTestVisible = false;
        _timer.Tick += (_, _) => Tick();
    }

    /// <summary>Включается темой (NetFx).</summary>
    /// <remarks>EN: Enabled by the theme (NetFx).</remarks>
    public bool Enabled
    {
        get => _enabled;
        set { _enabled = value; Sync(); }
    }

    /// <summary>Окно скрыто или свёрнуто — не тратим процессор.</summary>
    /// <remarks>EN: The window is hidden or minimized — don't waste CPU.</remarks>
    public bool Paused
    {
        get => _paused;
        set { _paused = value; Sync(); }
    }

    void Sync()
    {
        IsVisible = _enabled;
        if (_enabled && !_paused) { _last = _clock.Elapsed.TotalSeconds; _timer.Start(); }
        else _timer.Stop();
        InvalidateVisual();
    }

    // ---------- регистрация кнопок ----------
    // EN: ---------- button registration ----------
    public void Register(string id, Control anchor, string title)
    {
        if (!_nodes.TryGetValue(id, out var node)) _nodes[id] = node = new Node { Id = id };
        node.Anchor = anchor; node.Title = title;

        if (_attached.TryGetValue(anchor, out _)) return;   // обработчики на этот элемент уже повешены
        // EN: handlers are already attached to this element
        _attached.Add(anchor, id);
        anchor.PointerEntered += (_, _) => _hover = id;
        anchor.PointerExited += (_, _) => { if (_hover == id) _hover = null; };
        anchor.PointerPressed += (_, _) => { _bursts[id] = _clock.Elapsed.TotalSeconds; };
    }

    public void Unregister(string id)
    {
        _nodes.Remove(id);
        if (_hover == id) _hover = null;
    }

    /// <summary>Уже зарегистрированные здесь кнопки (анкоры) — чтобы другим слоям-эффектам (см.
    /// ButtonFxOverlay) не нужно было заново обходить все страницы и регистрировать те же самые кнопки
    /// второй раз: они просто используют этот же список.</summary>
    /// <remarks>EN: Buttons (anchors) already registered here — so that other effect layers (see
    /// ButtonFxOverlay) don't need to walk all pages again and register the same buttons a second
    /// time: they simply reuse this same list.</remarks>
    public IEnumerable<Control> Anchors => _nodes.Values.Select(n => n.Anchor).OfType<Control>();

    // ---------- анимация ----------
    // EN: ---------- animation ----------
    void Tick()
    {
        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Min(now - _last, 0.2); _last = now;
        var busy = false;
        foreach (var n in _nodes.Values)
        {
            var target = n.Id == _hover ? 1.0 : 0.0;
            n.Level += (target - n.Level) * Math.Min(1, dt * 9);
            if (Math.Abs(target - n.Level) < 0.01) n.Level = target; else busy = true;
        }
        foreach (var k in _bursts.Where(b => now - b.Value > 0.9).Select(b => b.Key).ToList()) _bursts.Remove(k);
        // в покое рисуем реже, при взаимодействии — плавнее
        // EN: draw less often at rest, smoother during interaction
        var want = busy || _hover != null || _bursts.Count > 0 ? 28 : 66;
        if ((int)_timer.Interval.TotalMilliseconds != want) _timer.Interval = TimeSpan.FromMilliseconds(want);
        InvalidateVisual();
    }

    // ---------- геометрия ----------
    // EN: ---------- geometry ----------
    static Point Quad(Point p0, Point c, Point p1, double t)
    {
        var u = 1 - t;
        return new Point(u * u * p0.X + 2 * u * t * c.X + t * t * p1.X, u * u * p0.Y + 2 * u * t * c.Y + t * t * p1.Y);
    }

    static Point RectEdge(Rect r, Point toward, double pad)
    {
        var c = r.Center;
        double dx = toward.X - c.X, dy = toward.Y - c.Y;
        if (Math.Abs(dx) < 0.001 && Math.Abs(dy) < 0.001) return c;
        var hw = r.Width / 2 + pad; var hh = r.Height / 2 + pad;
        var sx = Math.Abs(dx) > 0.001 ? hw / Math.Abs(dx) : double.MaxValue;
        var sy = Math.Abs(dy) > 0.001 ? hh / Math.Abs(dy) : double.MaxValue;
        var s = Math.Min(sx, sy);
        return new Point(c.X + dx * s, c.Y + dy * s);
    }

    static SolidColorBrush B(Color c, double alpha) => new(Color.FromArgb((byte)Math.Clamp(alpha * 255, 0, 255), c.R, c.G, c.B));

    // ---------- отрисовка ----------
    // EN: ---------- rendering ----------
    public override void Render(DrawingContext ctx)
    {
        if (!_enabled || _nodes.Count == 0) return;
        try { Draw(ctx); }
        catch (Exception ex)
        {
            // ошибка в отрисовке не должна ронять окно: пишем в лог и выключаем слой
            // EN: a rendering error must not crash the window: log it and disable the layer
            Log.Error("NetworkOverlay", ex);
            _enabled = false; _timer.Stop();
            Dispatcher.UIThread.Post(() => IsVisible = false);
        }
    }

    void Draw(DrawingContext ctx)
    {
        var t = AppTheme.Cur;
        var baseC = t.NetBase; var hotC = t.NetHot;
        var time = _clock.Elapsed.TotalSeconds;

        // прямоугольники узлов в координатах слоя
        // EN: node rectangles in the layer's coordinates
        var rects = new Dictionary<string, Rect>();
        foreach (var n in _nodes.Values)
        {
            var a = n.Anchor;
            if (a == null || !a.IsEffectivelyVisible || a.Bounds.Width < 1 || a.Bounds.Height < 1) continue;
            var p = a.TranslatePoint(new Point(0, 0), this);
            if (p == null) continue;
            rects[n.Id] = new Rect(p.Value, a.Bounds.Size);
        }

        var hoverLinks = 0;
        var drawn = new List<(string A, string B, Point P0, Point C, Point P1, double Lvl)>();
        foreach (var (a, b) in Edges)
        {
            if (!rects.TryGetValue(a, out var ra) || !rects.TryGetValue(b, out var rb)) continue;
            var ca = ra.Center; var cb = rb.Center;
            var p0 = RectEdge(ra, cb, 3); var p1 = RectEdge(rb, ca, 3);
            double dx = p1.X - p0.X, dy = p1.Y - p0.Y; var len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 8) continue;
            var phase = ((a.GetHashCode() * 31 + b.GetHashCode()) & 0xFF) / 255.0 * Math.PI * 2;
            // провисание линии + медленное «дыхание» — как живые волокна
            // EN: line sag + slow "breathing" — like living fibers
            var sag = Math.Clamp(len * 0.16, 10, 70) * (((a.GetHashCode() ^ b.GetHashCode()) & 1) == 0 ? 1 : -1) + Math.Sin(time * 0.7 + phase) * 5;
            var ctl = new Point((p0.X + p1.X) / 2 - dy / len * sag, (p0.Y + p1.Y) / 2 + dx / len * sag);
            var lvl = Math.Max(_nodes[a].Level, _nodes[b].Level);
            if (_nodes[a].Level > 0.5 || _nodes[b].Level > 0.5) hoverLinks++;
            drawn.Add((a, b, p0, ctl, p1, lvl));
        }

        var anyHot = _nodes.Values.Any(n => n.Level > 0.02);

        // 1) волокна: тонкие пучки
        // EN: 1) fibers: thin bundles
        foreach (var e in drawn.OrderBy(d => d.Lvl))
        {
            var dim = anyHot ? 1 - e.Lvl * 0.55 : 1;                       // при наведении остальные приглушаются
            // EN: others are dimmed while one is hovered
            var col = e.Lvl > 0.02 ? hotC : baseC;
            var alpha = (0.20 + 0.70 * e.Lvl) * dim;
            for (var k = -1; k <= 1; k++)
            {
                var off = k * (2.2 + 1.5 * e.Lvl);
                var c2 = new Point(e.C.X + off, e.C.Y - off);
                var g = new StreamGeometry();
                using (var gc = g.Open())
                {
                    gc.BeginFigure(e.P0, false);
                    gc.QuadraticBezierTo(c2, e.P1);
                    gc.EndFigure(false);
                }
                var main = k == 0;
                ctx.DrawGeometry(null, new Pen(B(col, main ? alpha : alpha * 0.45), main ? 1.0 + 0.9 * e.Lvl : 0.6), g);
            }
            if (e.Lvl > 0.05)   // мягкое свечение вокруг активной связи
            // EN: soft glow around an active link
            {
                var gg = new StreamGeometry();
                using (var gc = gg.Open()) { gc.BeginFigure(e.P0, false); gc.QuadraticBezierTo(e.C, e.P1); gc.EndFigure(false); }
                ctx.DrawGeometry(null, new Pen(B(hotC, 0.16 * e.Lvl), 6), gg);
            }
        }

        // 2) частицы, бегущие по волокнам
        // EN: 2) particles running along the fibers
        var idx = 0;
        foreach (var e in drawn)
        {
            var speed = 0.07 + 0.38 * e.Lvl;
            var col = e.Lvl > 0.02 ? hotC : baseC;
            for (var i = 0; i < 3; i++)
            {
                var u = (time * speed + i / 3.0 + idx * 0.173) % 1.0;
                var pt = Quad(e.P0, e.C, e.P1, u);
                var a = (0.35 + 0.6 * e.Lvl) * Math.Sin(u * Math.PI);
                ctx.DrawEllipse(B(col, a), null, pt, 1.5 + 1.2 * e.Lvl, 1.5 + 1.2 * e.Lvl);
            }
            idx++;
        }

        // 3) импульсы по клику
        // EN: 3) pulses on click
        foreach (var (id, start) in _bursts)
        {
            var u0 = (time - start) * 1.7;
            if (u0 > 1) continue;
            foreach (var e in drawn.Where(d => d.A == id || d.B == id))
            {
                var u = e.A == id ? u0 : 1 - u0;
                for (var tr = 0; tr < 4; tr++)
                {
                    var ut = e.A == id ? Math.Max(0, u0 - tr * 0.035) : Math.Min(1, 1 - (u0 - tr * 0.035));
                    var pt = Quad(e.P0, e.C, e.P1, ut);
                    ctx.DrawEllipse(B(hotC, (1 - tr * 0.22) * (1 - u0 * 0.5)), null, pt, 3.2 - tr * 0.5, 3.2 - tr * 0.5);
                }
                _ = u;
            }
        }

        // 4) порты-узлы на краях кнопок
        // EN: 4) port-nodes at the button edges
        foreach (var e in drawn)
        {
            foreach (var (id, p) in new[] { (e.A, e.P0), (e.B, e.P1) })
            {
                var lv = _nodes[id].Level;
                var neighbor = e.Lvl > 0.02 && lv < 0.5;
                var col = lv > 0.02 || neighbor ? hotC : baseC;
                var r = 2.4 + 2.2 * lv + (neighbor ? 1.0 : 0);
                if (lv > 0.05 || neighbor)
                {
                    var pulse = 0.5 + 0.5 * Math.Sin(time * 4 + id.Length);
                    ctx.DrawEllipse(null, new Pen(B(hotC, (0.5 - 0.3 * pulse) * Math.Max(lv, 0.5)), 1.1), p, r + 3 + pulse * 3, r + 3 + pulse * 3);
                }
                ctx.DrawEllipse(B(col, 0.55 + 0.45 * Math.Max(lv, e.Lvl)), null, p, r, r);
            }
        }

        // 5) карточка у наведённого узла (как во всплывающей подписи в видео)
        // EN: 5) card near the hovered node (like the popup caption in the video)
        if (_hover != null && rects.TryGetValue(_hover, out var hr) && _nodes.TryGetValue(_hover, out var hn) && hn.Level > 0.3)
        {
            var links = drawn.Count(d => d.A == _hover || d.B == _hover);
            var mono = new Typeface("Consolas, Cascadia Mono, monospace");
            var head = new FormattedText(hn.Title.ToUpperInvariant(), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, mono, 11, B(hotC, 1));
            var body = new FormattedText($"{Loc.T("netLinks")}: {links}", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, mono, 11, t.Fg);
            // v1.10.33 — Стасян прямым текстом: "не закруглённые, не овальные — именно
            // КРУГЛЫЕ". Капсула (прошлая попытка) по бокам всё ещё прямая — это не круг.
            // Делаю настоящую окружность: ширина и высота равны (диаметр), а текст (две
            // строки) вписан в неё по диагонали прямоугольника текста — это стандартная
            // формула "прямоугольник, вписанный в круг" (радиус = половина диагонали +
            // запас), иначе буквы у боков/углов обрежутся дугой.
            // EN: v1.10.33 — Stasyan, in plain words: "not rounded, not oval — actually
            // ROUND". The capsule (a previous attempt) is still straight on the sides — that's not a circle.
            // Making an actual circle: width and height are equal (diameter), and the text (two
            // lines) is inscribed along the diagonal of the text rectangle — this is the standard
            // "rectangle inscribed in a circle" formula (radius = half the diagonal plus a
            // margin), otherwise letters near the sides/corners would get clipped by the arc.
            var innerW = Math.Max(head.Width, body.Width);
            const double lineH = 16.0;
            var innerH = lineH * 2; // две строки: заголовок + "Связи: N"
            // EN: two lines: title + "Links: N"
            var diag = Math.Sqrt(innerW * innerW + innerH * innerH);
            var diameter = diag + 26; // запас, чтобы текст не касался дуги
            // EN: margin so the text doesn't touch the arc
            var radius = diameter / 2.0;
            var w = diameter; var h = diameter;
            var x = hr.Right + 14; var y = hr.Top - h - 6;
            if (x + w > Bounds.Width - 6) x = hr.Left - w - 14;
            if (x < 6) x = Math.Clamp(hr.Center.X - w / 2, 6, Bounds.Width - w - 6);
            if (y < 6) y = hr.Bottom + 8;
            var center = new Point(x + radius, y + radius);
            var a = hn.Level;
            ctx.DrawEllipse(B(t.Light ? Colors.White : Color.Parse("#0b0f12"), 0.94 * a), new Pen(B(hotC, 0.9 * a), 1), center, radius, radius);
            ctx.DrawText(head, new Point(center.X - head.Width / 2.0, center.Y - innerH / 2.0));
            ctx.DrawText(body, new Point(center.X - body.Width / 2.0, center.Y - innerH / 2.0 + lineH));
        }
    }
}
