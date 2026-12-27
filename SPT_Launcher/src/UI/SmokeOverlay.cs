using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace SptLauncher;

/// <summary>
/// Тёмный дым для темы Black Division: при наведении на фигуру бойца на фоне вокруг него поднимается
/// и рассеивается чёрно-серый дым. Устроено так же, как испарения в Biohazard (BioOverlay),
/// только цвет тёмный и триггер — один участок фона (боец), а не каждая кнопка.
/// </summary>
/// <remarks>EN: Dark smoke for the Black Division theme: hovering the fighter figure on the background makes
/// black-gray smoke rise and dissipate around it. Built the same way as the vapor in Biohazard (BioOverlay),
/// just with a dark color and triggered by one background area (the fighter) instead of every button.
/// </remarks>
public sealed class SmokeOverlay : Control
{
    struct Puff { public double X, Y, Vx, Vy, Age, Life, S0, S1, Seed; public int Tone; }

    readonly List<Puff> _puffs = new();
    readonly HashSet<Control> _hovered = new();
    readonly ConditionalWeakTable<Control, object> _attached = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly Random _rnd = new();
    double _last;
    bool _enabled, _paused;

    // у Black Division дымовые гранаты именно с чёрным дымом (в отличие от обычного серого) — тона
    // должны читаться как чёрный дым, а не серая дымка
    // EN: Black Division's smoke grenades specifically give off black smoke (as opposed to regular gray) — the tones
    // should read as black smoke, not gray haze
    public static readonly IBrush[] BlackSmokeTones =
    {
        Soft("#0a0a0b"), Soft("#030304"), Soft("#17181a"),
    };

    // UNTAR: вместо чёрного дыма — белый пар/туман (по просьбе), тот же механизм частиц, просто другие тона.
    // EN: UNTAR: instead of black smoke — white vapor/mist (as requested), same particle mechanics, just different tones.
    public static readonly IBrush[] ColdMistTones =
    {
        Soft("#ffffff"), Soft("#f2f2f2"), Soft("#e8e8e8"),
    };

    IBrush[] _tones = BlackSmokeTones;
    public IBrush[] Tones { get => _tones; set => _tones = value ?? BlackSmokeTones; }

    static RadialGradientBrush Soft(string hex)
    {
        var c = Color.Parse(hex);
        return new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(235, c.R, c.G, c.B), 0),
                new GradientStop(Color.FromArgb(120, c.R, c.G, c.B), 0.45),
                new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1),
            },
        };
    }

    public SmokeOverlay() { IsHitTestVisible = false; _timer.Tick += (_, _) => Tick(); }

    public bool Enabled { get => _enabled; set { _enabled = value; IsVisible = value; Sync(); } }
    public bool Paused { get => _paused; set { _paused = value; Sync(); } }
    /// <summary>Если true — дым идёт постоянно, а не только при наведении (переключается кликом по фигуре,
    /// см. MainWindow / Settings.WeatherAlwaysOn).</summary>
    /// <remarks>EN: if true, smoke runs continuously instead of only on hover (toggled by clicking the
    /// figure, see MainWindow / Settings.WeatherAlwaysOn).</remarks>
    public bool AlwaysOn { get; set; }

    readonly List<Control> _registered = new();

    void Sync()
    {
        if (_enabled && !_paused) { _last = _clock.Elapsed.TotalSeconds; _timer.Start(); }
        else { _timer.Stop(); _puffs.Clear(); }
        InvalidateVisual();
    }

    /// <summary>Регистрирует область (обычно прозрачный Border поверх фигуры бойца), от которой поднимается дым при наведении
    /// (или постоянно, если включён AlwaysOn).</summary>
    /// <remarks>EN: Registers an area (usually a transparent Border over the fighter figure) that smoke rises from when hovered
    /// (or continuously, if AlwaysOn is on).</remarks>
    public void Register(Control c)
    {
        if (_attached.TryGetValue(c, out _)) return;
        _attached.Add(c, this);
        _registered.Add(c);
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

    void SpawnPuff(Rect r, double strength = 1)
    {
        if (_puffs.Count > 220) return;
        // раньше дым вылетал с трёх кромок прямоугольника (верх+лево+право) — визуально складывался в
        // букву «П». Вместо этого равномерно по площади мягкого эллипса за спиной бойца: без острых
        // краёв, без намёка на прямоугольник.
        // EN: smoke used to shoot out from three edges of the rectangle (top+left+right) — visually
        // forming the letter "P" (as in "П"). Instead, now it's evenly spread over the area of a soft ellipse
        // behind the fighter: no sharp edges, no hint of a rectangle.
        var cx = r.Left + r.Width * 0.50;
        var cy = r.Top + r.Height * 0.42;
        var rx = r.Width * 0.55;
        var ry = r.Height * 0.52;
        var ang = _rnd.NextDouble() * Math.PI * 2;
        var rad = Math.Sqrt(_rnd.NextDouble()); // равномерная по площади выборка внутри эллипса
        // EN: area-uniform sampling inside the ellipse
        var x = cx + Math.Cos(ang) * rx * rad;
        var y = cy + Math.Sin(ang) * ry * rad;
        _puffs.Add(new Puff
        {
            X = x, Y = y,
            Vx = (_rnd.NextDouble() - 0.5) * 20, Vy = -(22 + _rnd.NextDouble() * 46) * strength,
            Life = 1.1 + _rnd.NextDouble() * 1.0, S0 = 8 + _rnd.NextDouble() * 8, S1 = 28 + _rnd.NextDouble() * 30,
            Seed = _rnd.NextDouble() * 6.28, Tone = _rnd.Next(Tones.Length),
        });
    }

    void Tick()
    {
        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Min(now - _last, 0.1); _last = now;

        // при AlwaysOn дым идёт у всех зарегистрированных областей постоянно, а не только у наведённых
        // EN: with AlwaysOn, smoke runs at every registered area continuously, not only the hovered ones
        var sources = AlwaysOn ? _registered : (IEnumerable<Control>)_hovered.ToList();
        foreach (var c in sources.ToList())
        {
            var r = RectOf(c);
            if (r == null) { _hovered.Remove(c); continue; }
            var rate = Math.Clamp(r.Value.Width / 3.2, 30, 110);
            var n = rate * dt; var k = (int)n; if (_rnd.NextDouble() < n - k) k++;
            for (var i = 0; i < k; i++) SpawnPuff(r.Value);
        }

        for (var i = _puffs.Count - 1; i >= 0; i--)
        {
            var p = _puffs[i];
            p.Age += dt;
            if (p.Age >= p.Life) { _puffs.RemoveAt(i); continue; }
            p.X += p.Vx * dt + Math.Sin(p.Age * 2.1 + p.Seed) * 11 * dt;
            p.Y += p.Vy * dt; p.Vy *= 0.993;
            _puffs[i] = p;
        }

        var active = _puffs.Count > 0 || _hovered.Count > 0 || AlwaysOn;
        var want = active ? 33 : 90;
        if ((int)_timer.Interval.TotalMilliseconds != want) _timer.Interval = TimeSpan.FromMilliseconds(want);
        if (active) InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        if (!_enabled) return;
        try
        {
            foreach (var p in _puffs)
            {
                var t = p.Age / p.Life;
                var a = 0.34 * Math.Min(1, p.Age / 0.18) * (1 - t);
                var s = p.S0 + (p.S1 - p.S0) * t;
                using (ctx.PushOpacity(a)) ctx.DrawEllipse(Tones[p.Tone], null, new Point(p.X, p.Y), s, s);
            }
        }
        catch (Exception ex)
        {
            Log.Error("SmokeOverlay", ex);
            _enabled = false; _timer.Stop();
            Dispatcher.UIThread.Post(() => IsVisible = false);
        }
    }
}
