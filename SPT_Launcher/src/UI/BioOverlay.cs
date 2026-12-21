using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace SptLauncher;

/// <summary>
/// Эффекты «биологических отходов» для темы Biohazard:
///  • при наведении на зелёный элемент от него поднимается испаряющийся зелёный дым;
///  • по клику — всплеск дыма и брызги капель;
///  • от линии шапки время от времени отрываются тяжёлые капли слизи.
/// Слой не принимает мышь и рисуется только когда включён темой (BioFx).
/// </summary>
/// <remarks>
/// EN:
/// "Biological waste" effects for the Biohazard theme:
///  • hovering a green element makes evaporating green smoke rise from it;
///  • clicking triggers a smoke burst and drop splashes;
///  • heavy slime drops occasionally detach from the header line.
/// The layer doesn't capture the mouse and is only rendered when enabled by the theme (BioFx).
/// </remarks>
public sealed class BioOverlay : Control
{
    public static BioOverlay? Current { get; private set; }

    struct Puff { public double X, Y, Vx, Vy, Age, Life, S0, S1, Seed; public int Tone; }
    struct Drop { public double X, Y, Vx, Vy, Age, Life, R; }
    sealed class Drip { public double X, Y0, Y, Vy, Age, Form, Dist; public bool Falling; }

    readonly List<Puff> _puffs = new();
    readonly List<Drop> _drops = new();
    readonly List<Drip> _drips = new();
    readonly HashSet<Control> _hovered = new();
    readonly ConditionalWeakTable<Control, object> _attached = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly Random _rnd = new();
    double _last, _nextDrip = 2.5;
    bool _enabled, _paused;

    // мягкие «клубы» дыма: радиальный градиент от плотного центра к прозрачному краю
    // EN: soft "puffs" of smoke: a radial gradient from a dense center to a transparent edge
    static readonly IBrush[] Tones =
    {
        Soft("#8cff45"), Soft("#6fe03a"), Soft("#b9ff80"),
    };
    static readonly IBrush Slime = new SolidColorBrush(Color.Parse("#7ddf2f"));
    static readonly IBrush SlimeDark = new SolidColorBrush(Color.Parse("#3f8f16"));

    static RadialGradientBrush Soft(string hex)
    {
        var c = Color.Parse(hex);
        return new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(255, c.R, c.G, c.B), 0),
                new GradientStop(Color.FromArgb(150, c.R, c.G, c.B), 0.45),
                new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1),
            },
        };
    }

    public BioOverlay()
    {
        Current = this;
        IsHitTestVisible = false;
        _timer.Tick += (_, _) => Tick();
    }

    public bool Enabled { get => _enabled; set { _enabled = value; Sync(); } }
    public bool Paused { get => _paused; set { _paused = value; Sync(); } }

    void Sync()
    {
        IsVisible = _enabled;
        if (_enabled && !_paused) { _last = _clock.Elapsed.TotalSeconds; _timer.Start(); }
        else { _timer.Stop(); _puffs.Clear(); _drops.Clear(); _drips.Clear(); }
        InvalidateVisual();
    }

    // ---------- «зелёные» элементы ----------
    // EN: ---------- "green" elements ----------
    public void Register(Control c)
    {
        if (_attached.TryGetValue(c, out _)) return;
        _attached.Add(c, this);
        c.PointerEntered += (_, _) => { if (_enabled) _hovered.Add(c); };
        c.PointerExited += (_, _) => _hovered.Remove(c);
        c.PointerPressed += (_, _) => { if (_enabled) Splash(c); };
        c.DetachedFromVisualTree += (_, _) => _hovered.Remove(c);
    }

    Rect? RectOf(Control c)
    {
        if (!c.IsEffectivelyVisible || c.Bounds.Width < 2 || c.Bounds.Height < 2) return null;
        var p = c.TranslatePoint(new Point(0, 0), this);
        return p == null ? null : new Rect(p.Value, c.Bounds.Size);
    }

    // ---------- рождение частиц ----------
    // EN: ---------- particle spawning ----------
    void SpawnPuff(Rect r, double strength = 1)
    {
        if (_puffs.Count > 320) return;
        double x, y;
        var roll = _rnd.NextDouble();
        if (roll < 0.70) { x = r.Left + _rnd.NextDouble() * r.Width; y = r.Top + _rnd.NextDouble() * 5; }
        else if (roll < 0.85) { x = r.Left + _rnd.NextDouble() * 4; y = r.Top + _rnd.NextDouble() * Math.Min(r.Height, 80); }
        else { x = r.Right - _rnd.NextDouble() * 4; y = r.Top + _rnd.NextDouble() * Math.Min(r.Height, 80); }
        _puffs.Add(new Puff
        {
            X = x, Y = y,
            Vx = (_rnd.NextDouble() - 0.5) * 22, Vy = -(26 + _rnd.NextDouble() * 52) * strength,
            Life = 1.0 + _rnd.NextDouble() * 0.9, S0 = 7 + _rnd.NextDouble() * 7, S1 = 24 + _rnd.NextDouble() * 24,
            Seed = _rnd.NextDouble() * 6.28, Tone = _rnd.Next(Tones.Length),
        });
    }

    void Splash(Control c)
    {
        var r = RectOf(c);
        if (r == null) return;
        var rr = r.Value;
        for (var i = 0; i < 26; i++) SpawnPuff(rr, 1.6);
        for (var i = 0; i < 12 && _drops.Count < 80; i++)
        {
            _drops.Add(new Drop
            {
                X = rr.Left + _rnd.NextDouble() * rr.Width, Y = rr.Top + rr.Height * 0.4,
                Vx = (_rnd.NextDouble() - 0.5) * 220, Vy = -(120 + _rnd.NextDouble() * 220),
                Life = 0.6 + _rnd.NextDouble() * 0.5, R = 1.2 + _rnd.NextDouble() * 1.8,
            });
        }
    }

    // ---------- такт анимации ----------
    // EN: ---------- animation tick ----------
    void Tick()
    {
        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Min(now - _last, 0.1); _last = now;

        // испарение от наведённых элементов
        // EN: evaporation from hovered elements
        foreach (var c in _hovered.ToList())
        {
            var r = RectOf(c);
            if (r == null) { _hovered.Remove(c); continue; }
            var rate = Math.Clamp(r.Value.Width / 2.6, 45, 170);
            var n = rate * dt; var k = (int)n; if (_rnd.NextDouble() < n - k) k++;
            for (var i = 0; i < k; i++) SpawnPuff(r.Value);
        }

        // капли слизи от линии шапки
        // EN: slime drops from the header line
        if (now >= _nextDrip && _drips.Count < 4 && Bounds.Width > 400)
        {
            _drips.Add(new Drip { X = 250 + _rnd.NextDouble() * (Bounds.Width - 330), Y0 = 105, Y = 105, Form = 1.0 + _rnd.NextDouble() * 0.7, Dist = 50 + _rnd.NextDouble() * 110 });
            _nextDrip = now + 1.8 + _rnd.NextDouble() * 2.4;
        }
        for (var i = _drips.Count - 1; i >= 0; i--)
        {
            var d = _drips[i];
            d.Age += dt;
            if (!d.Falling)
            {
                if (d.Age >= d.Form) { d.Falling = true; d.Vy = 18; }
            }
            else
            {
                d.Vy += 560 * dt; d.Y += d.Vy * dt;
                if (d.Y - d.Y0 >= d.Dist)
                {
                    // упала — испаряется маленьким облачком
                    // EN: hit the ground — evaporates as a small puff
                    for (var k = 0; k < 4; k++) _puffs.Add(new Puff { X = d.X + (_rnd.NextDouble() - 0.5) * 6, Y = d.Y, Vx = (_rnd.NextDouble() - 0.5) * 18, Vy = -(14 + _rnd.NextDouble() * 24), Life = 0.9, S0 = 4, S1 = 15, Seed = _rnd.NextDouble() * 6.28, Tone = 1 });
                    _drips.RemoveAt(i);
                }
            }
        }

        for (var i = _puffs.Count - 1; i >= 0; i--)
        {
            var p = _puffs[i];
            p.Age += dt;
            if (p.Age >= p.Life) { _puffs.RemoveAt(i); continue; }
            p.X += p.Vx * dt + Math.Sin(p.Age * 2.4 + p.Seed) * 13 * dt;
            p.Y += p.Vy * dt; p.Vy *= 0.993;
            _puffs[i] = p;
        }
        for (var i = _drops.Count - 1; i >= 0; i--)
        {
            var d = _drops[i];
            d.Age += dt;
            if (d.Age >= d.Life) { _drops.RemoveAt(i); continue; }
            d.X += d.Vx * dt; d.Y += d.Vy * dt; d.Vy += 620 * dt;
            _drops[i] = d;
        }

        var active = _puffs.Count > 0 || _drops.Count > 0 || _drips.Count > 0 || _hovered.Count > 0;
        var want = active ? 30 : 80;
        if ((int)_timer.Interval.TotalMilliseconds != want) _timer.Interval = TimeSpan.FromMilliseconds(want);
        if (active) InvalidateVisual();
    }

    // ---------- отрисовка ----------
    // EN: ---------- rendering ----------
    public override void Render(DrawingContext ctx)
    {
        if (!_enabled) return;
        try
        {
            // капли слизи
            // EN: slime drops
            foreach (var d in _drips)
            {
                double cx = d.X, cy, rx, ry, alpha = 1;
                if (!d.Falling)
                {
                    var p = Math.Min(1, d.Age / d.Form);
                    rx = 2.2 + 1.5 * p; ry = 2.2 + 1.0 + 6.0 * p * p; cy = d.Y0 + ry * 0.7;
                    ctx.DrawLine(new Pen(Slime, 2.2), new Point(cx, d.Y0), new Point(cx, cy - ry * 0.5));   // тянущаяся нить
                    // EN: the stretching thread of slime
                }
                else
                {
                    rx = 3.2; ry = 5 + Math.Min(9, d.Vy * 0.022); cy = d.Y;
                    var left = d.Dist - (d.Y - d.Y0); alpha = Math.Clamp(left / 35.0, 0, 1);
                }
                using (ctx.PushOpacity(0.38 * alpha)) ctx.DrawEllipse(Tones[1], null, new Point(cx, cy), rx * 3.2, ry * 2.2);   // свечение
                // EN: glow
                using (ctx.PushOpacity(alpha))
                {
                    ctx.DrawEllipse(SlimeDark, null, new Point(cx, cy + 0.6), rx + 0.6, ry + 0.6);
                    ctx.DrawEllipse(Slime, null, new Point(cx, cy), rx, ry);
                    ctx.DrawEllipse(Brushes.White, null, new Point(cx - rx * 0.35, cy - ry * 0.35), rx * 0.28, ry * 0.22);   // блик
                    // EN: highlight
                }
            }

            // дым
            // EN: smoke
            foreach (var p in _puffs)
            {
                var t = p.Age / p.Life;
                var a = 0.30 * Math.Min(1, p.Age / 0.16) * (1 - t);
                var s = p.S0 + (p.S1 - p.S0) * t;
                using (ctx.PushOpacity(a)) ctx.DrawEllipse(Tones[p.Tone], null, new Point(p.X, p.Y), s, s);
            }

            // брызги
            // EN: splashes
            foreach (var d in _drops)
            {
                var a = 1 - d.Age / d.Life;
                using (ctx.PushOpacity(a)) ctx.DrawEllipse(Slime, null, new Point(d.X, d.Y), d.R, d.R);
            }
        }
        catch (Exception ex)
        {
            Log.Error("BioOverlay", ex);
            _enabled = false; _timer.Stop();
            Dispatcher.UIThread.Post(() => IsVisible = false);
        }
    }
}
