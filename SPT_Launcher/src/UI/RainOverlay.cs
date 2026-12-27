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

/// <summary>Дождь для темы UNTAR: устроен один в один как SmokeOverlay (та же регистрация области наведения,
/// тот же таймер) — срабатывает ТОЛЬКО при наведении указателя на фигуру бойца, как чёрный дым в Black
/// Division, просто вместо поднимающихся облачков — косые падающие капли со всплесками у земли (более
/// похоже на настоящий дождь: переменная скорость/длина/прозрачность, лёгкий порывистый снос ветром,
/// короткая вспышка-всплеск в момент приземления капли).</summary>
/// <remarks>EN: Rain for the UNTAR theme: built the same way as SmokeOverlay (same hover-area registration,
/// same timer) — triggers ONLY when the pointer hovers the fighter figure, like Black Division's black smoke,
/// just with falling diagonal streaks and ground splashes instead of rising puffs (more like real rain:
/// varying speed/length/opacity, a light gusty wind drift, a brief splash flash when a drop lands).</remarks>
public sealed class RainOverlay : Control
{
    struct Drop { public double X, Y, Vx, Vy, Len, Width, Opacity, Wobble; public bool Dead; }
    struct Splash { public double X, Y, Age, Life, R0, R1; }

    readonly List<Drop> _drops = new();
    readonly List<Splash> _splashes = new();
    readonly HashSet<Control> _hovered = new();
    readonly ConditionalWeakTable<Control, object> _attached = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly Random _rnd = new();
    double _last;
    bool _enabled, _paused;

    static readonly IBrush Streak = new SolidColorBrush(Color.Parse("#dbeeff"));
    static readonly IBrush StreakBright = new SolidColorBrush(Color.Parse("#ffffff"));
    static readonly IBrush SplashBrush = new SolidColorBrush(Color.Parse("#eaf5ff"));

    public RainOverlay() { IsHitTestVisible = false; _timer.Tick += (_, _) => Tick(); }

    public bool Enabled { get => _enabled; set { _enabled = value; IsVisible = value; Sync(); } }
    public bool Paused { get => _paused; set { _paused = value; Sync(); } }

    /// <summary>Область, по которой реально разлетаются капли (вся безопасная зона рамки целиком — см.
    /// MainWindow), а НЕ маленький прямоугольник наведения (Register/_hovered ниже) — тот остаётся только
    /// триггером («навёл мышку на бойца — пошёл дождь по всей картинке», а не только позади него).</summary>
    /// <remarks>EN: The area the drops actually spawn across (the whole safe zone of the frame — see
    /// MainWindow), NOT the small hover rectangle (Register/_hovered below) — that one stays only the
    /// trigger ("hover the fighter — rain starts across the whole picture", not just behind him).</remarks>
    public Rect Zone { get; set; }

    /// <summary>Если true — дождь идёт постоянно, без наведения (переключается кликом по фигуре, см.
    /// MainWindow / Settings.WeatherAlwaysOn).</summary>
    /// <remarks>EN: if true, rain runs continuously, without hovering (toggled by clicking the figure, see
    /// MainWindow / Settings.WeatherAlwaysOn).</remarks>
    public bool AlwaysOn { get; set; }

    void Sync()
    {
        if (_enabled && !_paused) { _last = _clock.Elapsed.TotalSeconds; _timer.Start(); }
        else { _timer.Stop(); _drops.Clear(); _splashes.Clear(); }
        InvalidateVisual();
    }

    /// <summary>Регистрирует область (тот же прозрачный Border поверх фигуры бойца, что и у дыма BD), от которой
    /// идёт дождь только при наведении.</summary>
    /// <remarks>EN: Registers an area (the same transparent Border over the fighter figure used by BD's smoke)
    /// that rain falls over only while hovered.</remarks>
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

    void SpawnDrop(Rect r)
    {
        if (_drops.Count > 260) return;
        _drops.Add(new Drop
        {
            X = r.Left + _rnd.NextDouble() * r.Width,
            Y = r.Top - 10,
            // лёгкий порывистый снос влево-вниз (как ветер вдоль рамки), у каждой капли свой наклон
            // EN: a light gusty left-down drift (like wind along the frame), each drop gets its own slant
            Vx = -55 - _rnd.NextDouble() * 70,
            Vy = 860 + _rnd.NextDouble() * 520,
            Len = 16 + _rnd.NextDouble() * 22,
            Width = 1 + _rnd.NextDouble() * 1.3,
            Opacity = 0.22 + _rnd.NextDouble() * 0.4,
            Wobble = _rnd.NextDouble() * 6.28,
        });
    }

    void SpawnSplash(double x, double y, double strength)
    {
        if (_splashes.Count > 80) return;
        _splashes.Add(new Splash { X = x, Y = y, Age = 0, Life = 0.22 + _rnd.NextDouble() * 0.12, R0 = 1.5, R1 = (3 + _rnd.NextDouble() * 3) * strength });
    }

    void Tick()
    {
        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Min(now - _last, 0.1); _last = now;

        // триггер — наведение на бойца (как и раньше), но сами капли спавнятся по всей Zone (вся
        // безопасная зона рамки), а не только в прямоугольнике наведения
        // EN: the trigger is hovering the fighter (same as before), but the drops themselves spawn across
        // the whole Zone (the frame's whole safe zone), not just the hover rectangle
        foreach (var c in _hovered.ToList())
        {
            if (RectOf(c) == null) { _hovered.Remove(c); continue; }
        }
        if ((AlwaysOn || _hovered.Count > 0) && Zone.Width > 2 && Zone.Height > 2)
        {
            // капель больше, чем клубов дыма — дождь визуально гуще, но каждая капля тонкая
            // EN: more drops than smoke puffs — rain reads denser, but each drop is thin
            var rate = Math.Clamp(Zone.Width / 1.6, 160, 420);
            var n = rate * dt; var k = (int)n; if (_rnd.NextDouble() < n - k) k++;
            for (var i = 0; i < k; i++) SpawnDrop(Zone);
        }

        var bottom = Zone.Height > 2 ? Zone.Bottom : double.MaxValue;

        for (var i = _drops.Count - 1; i >= 0; i--)
        {
            var d = _drops[i];
            d.X += d.Vx * dt + Math.Sin(d.Wobble + d.Y * 0.02) * 6 * dt;
            d.Y += d.Vy * dt;
            if (d.Y >= bottom)
            {
                SpawnSplash(d.X, bottom, d.Width);
                d.Dead = true;
            }
            _drops[i] = d;
            if (d.Dead) _drops.RemoveAt(i);
        }

        for (var i = _splashes.Count - 1; i >= 0; i--)
        {
            var s = _splashes[i];
            s.Age += dt;
            if (s.Age >= s.Life) { _splashes.RemoveAt(i); continue; }
            _splashes[i] = s;
        }

        var active = _drops.Count > 0 || _splashes.Count > 0 || _hovered.Count > 0 || AlwaysOn;
        var want = active ? 33 : 90;
        if ((int)_timer.Interval.TotalMilliseconds != want) _timer.Interval = TimeSpan.FromMilliseconds(want);
        if (active) InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        if (!_enabled) return;
        try
        {
            foreach (var d in _drops)
            {
                var brush = d.Width > 1.7 ? StreakBright : Streak;
                using var _ = ctx.PushOpacity(d.Opacity);
                var pen = new Pen(brush, d.Width);
                var dx = d.Vx * 0.018;
                ctx.DrawLine(pen, new Point(d.X, d.Y), new Point(d.X + dx, d.Y + d.Len));
            }
            foreach (var s in _splashes)
            {
                var t = s.Age / s.Life;
                var r = s.R0 + (s.R1 - s.R0) * t;
                var a = 0.5 * (1 - t);
                using (ctx.PushOpacity(a)) ctx.DrawEllipse(null, new Pen(SplashBrush, 1.1), new Point(s.X, s.Y), r, r * 0.4);
            }
        }
        catch (Exception ex)
        {
            Log.Error("RainOverlay", ex);
            _enabled = false; _timer.Stop();
            Dispatcher.UIThread.Post(() => IsVisible = false);
        }
    }
}
