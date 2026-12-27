using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace SptLauncher;

/// <summary>Снегопад — ещё один погодный эффект на фигуре бойца, устроен один в один как RainOverlay/SmokeOverlay
/// (та же регистрация области наведения, тот же таймер), срабатывает только при наведении. В отличие от
/// дождя — хлопья падают медленно, покачиваясь из стороны в сторону и слегка вращаясь (крутятся не сами
/// хлопья — иллюзия вращения через переменную яркость/размер), с разным размером и скоростью для глубины
/// (крупные ближе/быстрее, мелкие дальше/медленнее/бледнее).</summary>
/// <remarks>EN: Snowfall — another weather effect on the fighter figure, built the same way as
/// RainOverlay/SmokeOverlay (same hover-area registration, same timer), triggers only on hover. Unlike rain,
/// flakes fall slowly, swaying side to side with a slight twinkle (not literal rotation — an illusion of it via
/// varying brightness/size), with varying size and speed for depth (bigger = closer/faster, smaller =
/// farther/slower/dimmer).</remarks>
public sealed class SnowOverlay : Control
{
    struct Flake { public double X, Y, Vy, Sway, SwayPhase, R, Opacity, Seed; }

    /// <summary>Налипший снег — тонкая «шапка», копится сверху на кнопке/панели/части бойца, пока идёт
    /// снег, и стирается курсором (см. Sweep). Host — если задан, верхний край берётся с реального контрола
    /// (кнопки/панели) каждый кадр (подстраивается, если его двигают/меняют размер); иначе область берётся
    /// как смещение от Zone (для частей бойца — плеч/головы, у которых нет своего контрола).</summary>
    /// <remarks>EN: Caked-on snow — a thin "cap" that piles up on top of a button/panel/part of the fighter
    /// while it's snowing, and gets wiped off by the cursor (see Sweep). Host — if set, the top edge is read
    /// from the real control (button/panel) every frame (adapts if it's moved/resized); otherwise the area is
    /// taken as an offset from Zone (for parts of the fighter — shoulders/head — which have no control of
    /// their own).</remarks>
    sealed class SnowAccum
    {
        public Control? Host;
        public Rect FixedOffset; // смещение от Zone.TopLeft (X,Y,Width использованы; Height не нужен) / EN: offset from Zone.TopLeft (X,Y,Width used; Height unused)
        public double MaxDepth;
        public double GrowPerSec;
        public double BucketW = 4;
        public float[] Depth = Array.Empty<float>();
        /// <summary>Потолок роста для каждого бакета — своя доля (0.3..1.0) от MaxDepth, а не общий для всех
        /// максимум: иначе снег со временем сравнивается в ровную прямую полосу. Сглажен по соседям, чтобы
        /// получился один-два мягких сугроба, а не рандомный шум по пикселю.</summary>
        /// <remarks>EN: The growth ceiling per bucket — its own share (0.3..1.0) of MaxDepth, not one shared
        /// max for all: otherwise the snow eventually levels out into one flat straight bar. Smoothed across
        /// neighbors so it reads as one or two soft drifts, not per-pixel random noise.</remarks>
        public float[] CapFactor = Array.Empty<float>();
    }

    readonly List<Flake> _flakes = new();
    readonly HashSet<Control> _hovered = new();
    readonly List<SnowAccum> _accums = new();
    readonly ConditionalWeakTable<Control, object> _attached = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly Random _rnd = new();
    double _last;
    bool _enabled, _paused;

    static readonly IBrush Flake1 = new SolidColorBrush(Color.Parse("#ffffff"));
    static readonly IBrush Flake2 = new SolidColorBrush(Color.Parse("#e4eef5"));
    static readonly IBrush CapFill = new SolidColorBrush(Color.Parse("#f2f8ff"), 0.92);
    static readonly IPen CapEdge = new Pen(new SolidColorBrush(Color.Parse("#ffffff"), 0.8), 1);
    static readonly IPen CapHighlight = new Pen(new SolidColorBrush(Color.Parse("#ffffff"), 0.9), 1.3);

    public SnowOverlay() { IsHitTestVisible = false; _timer.Tick += (_, _) => Tick(); }

    public bool Enabled { get => _enabled; set { _enabled = value; IsVisible = value; Sync(); } }
    public bool Paused { get => _paused; set { _paused = value; Sync(); } }

    /// <summary>Область, по которой реально разлетаются хлопья (вся безопасная зона рамки целиком — см.
    /// MainWindow), а НЕ маленький прямоугольник наведения (Register/_hovered ниже) — тот остаётся только
    /// триггером.</summary>
    /// <remarks>EN: The area the flakes actually spawn across (the whole safe zone of the frame — see
    /// MainWindow), NOT the small hover rectangle (Register/_hovered below) — that one stays only the
    /// trigger.</remarks>
    public Rect Zone { get; set; }

    /// <summary>Если true — снег идёт постоянно, без наведения (переключается кликом по фигуре, см.
    /// MainWindow / Settings.WeatherAlwaysOn).</summary>
    /// <remarks>EN: if true, snow runs continuously, without hovering (toggled by clicking the figure, see
    /// MainWindow / Settings.WeatherAlwaysOn).</remarks>
    public bool AlwaysOn { get; set; }

    void Sync()
    {
        if (_enabled && !_paused) { _last = _clock.Elapsed.TotalSeconds; _timer.Start(); }
        else { _timer.Stop(); _flakes.Clear(); }
        InvalidateVisual();
    }

    /// <summary>Регистрирует область (тот же хотспот, что у дождя/дыма), над которой идёт снег при наведении.</summary>
    /// <remarks>EN: Registers an area (the same hotspot used by rain/smoke) that snow falls over while hovered.</remarks>
    public void Register(Control c)
    {
        if (_attached.TryGetValue(c, out _)) return;
        _attached.Add(c, this);
        c.PointerEntered += (_, _) => { if (_enabled) _hovered.Add(c); };
        c.PointerExited += (_, _) => _hovered.Remove(c);
        c.DetachedFromVisualTree += (_, _) => _hovered.Remove(c);
    }

    Rect? RectOf(Control c)
    {
        if (!c.IsEffectivelyVisible || c.Bounds.Width < 2 || c.Bounds.Height < 2) return null;
        var p = c.TranslatePoint(new Point(0, 0), this);
        return p == null ? null : new Rect(p.Value, c.Bounds.Size);
    }

    /// <summary>Снег копится поверх кнопки/панели — по её ВЕРХНЕМУ краю (ширина и положение берутся с
    /// самого контрола каждый кадр, так что переживает смену темы/перестроение страницы). maxDepth держим
    /// маленьким (3–5px) — «не большим слоем», как просили.</summary>
    /// <remarks>EN: Snow piles on top of a button/panel — along its TOP edge (width and position read from
    /// the control itself every frame, so it survives a theme switch/page rebuild). Keep maxDepth small
    /// (3–5px) — "not a thick layer", as requested.</remarks>
    public void RegisterAccumOnControl(Control host, double maxDepth, double growPerSec)
    {
        var a = new SnowAccum { Host = host, MaxDepth = maxDepth, GrowPerSec = growPerSec };
        _accums.Add(a);
        host.DetachedFromVisualTree += (_, _) => _accums.Remove(a);
    }

    /// <summary>Снег копится в точке без своего контрола (плечи/голова бойца) — offsetFromZone считается от
    /// левого верхнего угла Zone, Y — это «поверхность», на которой лежит шапка снега.</summary>
    /// <remarks>EN: Snow piles at a spot with no control of its own (the fighter's shoulders/head) —
    /// offsetFromZone is counted from Zone's top-left corner, Y is the "surface" the snow cap rests on.</remarks>
    public void RegisterAccumZone(Rect offsetFromZone, double maxDepth, double growPerSec)
    {
        _accums.Add(new SnowAccum { FixedOffset = offsetFromZone, MaxDepth = maxDepth, GrowPerSec = growPerSec });
    }

    Rect? AreaOf(SnowAccum a)
    {
        if (a.Host != null)
        {
            var r = RectOf(a.Host);
            return r == null ? null : new Rect(r.Value.X, r.Value.Y, r.Value.Width, a.MaxDepth);
        }
        if (Zone.Width < 2) return null;
        return new Rect(Zone.X + a.FixedOffset.X, Zone.Y + a.FixedOffset.Y, a.FixedOffset.Width, a.MaxDepth);
    }

    void EnsureBuckets(SnowAccum a, double width)
    {
        var n = Math.Max(1, (int)(width / a.BucketW));
        if (a.Depth.Length == n) return;
        var old = a.Depth;
        a.Depth = new float[n];

        // сглаженный случайный профиль — отвечает за форму "сугроба" (один-два мягких горба), а не за
        // скорость роста: без сглаживания по соседям получался бы рваный шум вместо складок снега
        // EN: a smoothed random profile — this is what shapes the "drift" (one or two soft humps), not the
        // growth speed: without smoothing across neighbors it would look like ragged noise instead of folds
        // of snow
        var raw = new float[n];
        for (var i = 0; i < n; i++) raw[i] = (float)_rnd.NextDouble();
        // всего один проход сглаживания (а не три) и возведение в степень — оставляет резкие перепады
        // между соседними буграми вместо плавных пологих волн, снег ложится неравномернее и бугристее
        // EN: just one smoothing pass (not three), plus a power curve — keeps sharp jumps between
        // neighboring humps instead of smooth shallow waves, snow piles more unevenly and bumpier
        var tmp = new float[n];
        for (var i = 0; i < n; i++)
            tmp[i] = (raw[Math.Max(0, i - 1)] + raw[i] + raw[Math.Min(n - 1, i + 1)]) / 3f;
        raw = tmp;
        a.CapFactor = new float[n];
        for (var i = 0; i < n; i++)
        {
            a.Depth[i] = i < old.Length ? old[i] : 0;
            a.CapFactor[i] = 0.12f + MathF.Pow(raw[i], 1.6f) * 0.88f;
        }
    }

    /// <summary>Сметает налипший снег курсором мыши — точка в координатах этого контрола (см.
    /// MainWindow: Window.PointerMoved → e.GetPosition(Snow)). Снег рядом с курсором быстро стаивает,
    /// дальше — не трогается; со временем намерзает заново, пока идёт снег.</summary>
    /// <remarks>EN: Wipes caked-on snow with the mouse cursor — point in this control's coordinates (see
    /// MainWindow: Window.PointerMoved → e.GetPosition(Snow)). Snow near the cursor melts away fast, snow
    /// further off is untouched; it builds back up over time while it's snowing.</remarks>
    public void Sweep(Point p)
    {
        if (!_enabled || _accums.Count == 0) return;
        const double radius = 22, strength = 5.5;
        foreach (var a in _accums)
        {
            var area = AreaOf(a);
            if (area is not { } ar || a.Depth.Length == 0) continue;
            if (p.Y < ar.Y - a.MaxDepth - radius || p.Y > ar.Y + radius) continue;
            if (p.X < ar.X - radius || p.X > ar.Right + radius) continue;
            for (var i = 0; i < a.Depth.Length; i++)
            {
                var bx = ar.X + (i + 0.5) * a.BucketW;
                var d = Math.Abs(bx - p.X);
                if (d >= radius) continue;
                a.Depth[i] = (float)Math.Max(0, a.Depth[i] - strength * (1 - d / radius));
            }
            InvalidateVisual();
        }
    }

    void SpawnFlake(Rect r)
    {
        if (_flakes.Count > 180) return;
        // размер и скорость связаны (крупнее = ближе = быстрее падает и сильнее качается) — создаёт
        // ощущение глубины, а не однородной "простыни" снега
        // EN: size and speed are linked (bigger = closer = falls faster and sways more) — creates a sense
        // of depth rather than a flat, uniform "sheet" of snow
        var depth = _rnd.NextDouble(); // 0 — далеко/мелкий/медленный, 1 — близко/крупный/быстрый
        _flakes.Add(new Flake
        {
            X = r.Left + _rnd.NextDouble() * r.Width,
            Y = r.Top - 10,
            Vy = 26 + depth * 70,
            R = 1.3 + depth * 2.6,
            Sway = 10 + depth * 22,
            SwayPhase = _rnd.NextDouble() * 6.28,
            Opacity = 0.35 + depth * 0.5,
            Seed = _rnd.NextDouble() * 6.28,
        });
    }

    void Tick()
    {
        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Min(now - _last, 0.1); _last = now;

        // триггер — наведение на бойца (или AlwaysOn), но сами хлопья спавнятся по всей Zone (вся
        // безопасная зона рамки), а не только в прямоугольнике наведения — как и у дождя (RainOverlay)
        // EN: the trigger is hovering the fighter (or AlwaysOn), but the flakes themselves spawn across the
        // whole Zone (the frame's whole safe zone), not just the hover rectangle — same as rain (RainOverlay)
        foreach (var c in _hovered.ToList())
        {
            if (RectOf(c) == null) { _hovered.Remove(c); continue; }
        }
        if ((AlwaysOn || _hovered.Count > 0) && Zone.Width > 2 && Zone.Height > 2)
        {
            var rate = Math.Clamp(Zone.Width / 11.0, 36, 110);
            var n = rate * dt; var k = (int)n; if (_rnd.NextDouble() < n - k) k++;
            for (var i = 0; i < k; i++) SpawnFlake(Zone);
        }

        var bottom = Zone.Height > 2 ? Zone.Bottom : double.MaxValue;

        for (var i = _flakes.Count - 1; i >= 0; i--)
        {
            var f = _flakes[i];
            f.Y += f.Vy * dt;
            f.X += Math.Sin(f.SwayPhase + f.Y * 0.012) * f.Sway * dt;
            _flakes[i] = f;
            if (f.Y - f.R > bottom) _flakes.RemoveAt(i);
        }

        // налипший снег на кнопках/панели/бойце нарастает, только пока реально идёт снег (наведение
        // или AlwaysOn) — Sweep() выше его стирает курсором независимо от этого
        // EN: caked-on snow on buttons/panel/the fighter only grows while it's actually snowing (hover or
        // AlwaysOn) — Sweep() above wipes it with the cursor regardless
        var snowing = AlwaysOn || _hovered.Count > 0;
        if (snowing)
            foreach (var a in _accums)
            {
                var area = AreaOf(a);
                if (area is not { } ar) continue;
                EnsureBuckets(a, ar.Width);
                for (var i = 0; i < a.Depth.Length; i++)
                {
                    var ceiling = a.MaxDepth * a.CapFactor[i];
                    a.Depth[i] = (float)Math.Min(ceiling, a.Depth[i] + a.GrowPerSec * dt);
                }
            }

        var active = _flakes.Count > 0 || _hovered.Count > 0 || AlwaysOn;
        var want = active ? 33 : 90;
        if ((int)_timer.Interval.TotalMilliseconds != want) _timer.Interval = TimeSpan.FromMilliseconds(want);
        if (active) InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        if (!_enabled) return;
        try
        {
            foreach (var f in _flakes)
            {
                // лёгкое мерцание яркости/прозрачности по ходу падения — на глаз читается как "вращение" хлопья
                // EN: a slight flicker in brightness/opacity as it falls — reads to the eye as the flake "spinning"
                var twinkle = 0.78 + 0.22 * Math.Sin(f.Seed + f.Y * 0.05);
                using (ctx.PushOpacity(f.Opacity * twinkle))
                    ctx.DrawEllipse(f.R > 2.4 ? Flake1 : Flake2, null, new Point(f.X, f.Y), f.R, f.R);
            }

            foreach (var a in _accums)
            {
                if (a.Depth.Length == 0) continue;
                var area = AreaOf(a);
                if (area is not { } ar) continue;
                var any = false;
                foreach (var d in a.Depth) if (d > 0.4f) { any = true; break; }
                if (!any) continue;

                // мягкий «сугроб»: кривая через середины бакетов (квадратичные Безье через середины
                // отрезков — приём, который сглаживает ломаную в округлые волны без узлов/производных),
                // а не ломаная по прямым углам — получаются один-два плавных горба, как настоящий
                // наваленный снег, а не прямая полоса или рваный зубец
                // EN: a soft "snowdrift": a curve through bucket midpoints (quadratic Béziers through
                // segment midpoints — a trick that smooths a polyline into round waves with no
                // derivatives/knots needed), not a polyline of hard corners — reads as one or two soft
                // humps, like real piled snow, rather than a flat bar or a jagged zigzag
                var pts = new Point[a.Depth.Length];
                for (var i = 0; i < a.Depth.Length; i++)
                    pts[i] = new Point(ar.X + (i + 0.5) * a.BucketW, ar.Y - a.Depth[i]);

                var geo = new StreamGeometry();
                using (var g = geo.Open())
                {
                    g.BeginFigure(new Point(ar.X, ar.Y), true);
                    g.LineTo(pts[0]);
                    for (var i = 1; i < pts.Length; i++)
                    {
                        var mid = new Point((pts[i - 1].X + pts[i].X) / 2, (pts[i - 1].Y + pts[i].Y) / 2);
                        g.QuadraticBezierTo(pts[i - 1], mid);
                    }
                    g.LineTo(pts[^1]);
                    g.LineTo(new Point(ar.Right, ar.Y));
                    g.EndFigure(true);
                }
                ctx.DrawGeometry(CapFill, CapEdge, geo);
                // лёгкий блик по гребню — усиливает ощущение объёма, а не плоской наклейки
                // EN: a faint highlight along the ridge — reinforces the sense of volume, not a flat sticker
                using (ctx.PushOpacity(0.5))
                    for (var i = 1; i < pts.Length; i++)
                        if (pts[i - 1].Y < ar.Y - 0.6 || pts[i].Y < ar.Y - 0.6)
                            ctx.DrawLine(CapHighlight, pts[i - 1], pts[i]);
            }
        }
        catch (Exception ex)
        {
            Log.Error("SnowOverlay", ex);
            _enabled = false; _timer.Stop();
            Dispatcher.UIThread.Post(() => IsVisible = false);
        }
    }
}
