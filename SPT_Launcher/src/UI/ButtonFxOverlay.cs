using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace SptLauncher;

/// <summary>
/// Три опциональных эффекта поверх всех кнопок лаунчера (включаются и красятся в Настройки → Эффекты):
///  — волна подсветки: мягкое свечение пробегает по кнопкам слева направо;
///  — глитч: у случайной кнопки на мгновение «рассыпаются» горизонтальные полосы со сдвигом;
///  — молния: у случайной кнопки на мгновение проскакивает ветвистый разряд.
/// Кнопки берутся из уже существующего списка NetworkOverlay (см. его Anchors) — эти же самые кнопки
/// на каждой странице и так регистрируются там для «сети», поэтому отдельная регистрация здесь не
/// нужна и ничего в страницах/кнопках менять не пришлось.
/// </summary>
/// <remarks>
/// EN:
/// Three optional effects layered over all launcher buttons (turned on and colored in Settings → Effects):
///  — glow wave: a soft glow sweeps across the buttons left to right;
///  — glitch: a random button's horizontal strips momentarily "fall apart" with an offset;
///  — lightning: a branching discharge momentarily flashes across a random button.
/// The buttons come from the already-existing NetworkOverlay list (see its Anchors) — these same buttons
/// are already registered there on every page for the "network" effect, so no separate registration
/// is needed here and nothing had to change in the pages/buttons.
/// </remarks>
public sealed class ButtonFxOverlay : Control
{
    readonly Func<IEnumerable<Control>> _anchors;
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly Random _rng = new();
    double _last;
    bool _wave, _glitch, _lightning, _paused;
    Func<Color> _color = () => Colors.White;

    // состояние случайных вспышек (глитч/молния) — у каждой свой таймер следующего срабатывания,
    // чтобы они не совпадали по времени и не выглядели механически одинаково
    // EN: state of random flashes (glitch/lightning) — each has its own timer for the next trigger,
    // so they don't coincide in time and don't look mechanically identical
    double _nextGlitchAt, _glitchUntil;
    Control? _glitchTarget;
    double _nextBoltAt, _boltUntil;
    Control? _boltTarget;
    int _boltSeed;

    public ButtonFxOverlay(Func<IEnumerable<Control>> anchors)
    {
        _anchors = anchors;
        IsHitTestVisible = false;
        _timer.Tick += (_, _) => Tick();
        ScheduleGlitch(0);
        ScheduleBolt(0);
    }

    public bool WaveEnabled { get { return _wave; } set { _wave = value; Sync(); } }
    public bool GlitchEnabled { get { return _glitch; } set { _glitch = value; Sync(); } }
    public bool LightningEnabled { get { return _lightning; } set { _lightning = value; Sync(); } }
    public bool Paused { get { return _paused; } set { _paused = value; Sync(); } }

    /// <summary>Цвет всех трёх эффектов — обычно акцент темы, либо свой цвет из настроек (см. MainWindow.ApplyButtonFx).</summary>
    /// <remarks>EN: Color of all three effects — usually the theme accent, or a custom color from settings (see MainWindow.ApplyButtonFx).</remarks>
    public void SetColor(Func<Color> color) => _color = color;

    bool AnyEnabled => _wave || _glitch || _lightning;

    void Sync()
    {
        IsVisible = AnyEnabled;
        if (AnyEnabled && !_paused) { _last = _clock.Elapsed.TotalSeconds; _timer.Start(); }
        else _timer.Stop();
        InvalidateVisual();
    }

    void ScheduleGlitch(double now) => _nextGlitchAt = now + 1.6 + _rng.NextDouble() * 3.2;
    void ScheduleBolt(double now) => _nextBoltAt = now + 2.2 + _rng.NextDouble() * 4.0;

    void Tick()
    {
        var now = _clock.Elapsed.TotalSeconds;
        _last = now;
        var list = _anchors().Where(a => a.IsEffectivelyVisible && a.Bounds.Width > 1 && a.Bounds.Height > 1).ToList();

        if (_glitch && list.Count > 0 && now >= _nextGlitchAt)
        {
            _glitchTarget = list[_rng.Next(list.Count)];
            _glitchUntil = now + 0.16 + _rng.NextDouble() * 0.12;
            ScheduleGlitch(now);
        }
        if (_lightning && list.Count > 0 && now >= _nextBoltAt)
        {
            _boltTarget = list[_rng.Next(list.Count)];
            _boltSeed = _rng.Next();
            _boltUntil = now + 0.12 + _rng.NextDouble() * 0.1;
            ScheduleBolt(now);
        }
        InvalidateVisual();
    }

    static SolidColorBrush B(Color c, double alpha) => new(Color.FromArgb((byte)Math.Clamp(alpha * 255, 0, 255), c.R, c.G, c.B));

    public override void Render(DrawingContext ctx)
    {
        if (!AnyEnabled) return;
        try { Draw(ctx); }
        catch (Exception ex)
        {
            // эффект не должен ронять окно — выключаем его и пишем в лог, остальной интерфейс продолжает работать
            // EN: an effect must not crash the window — we disable it and log it, the rest of the UI keeps working
            Log.Error("ButtonFxOverlay", ex);
            _wave = _glitch = _lightning = false;
            _timer.Stop();
            Dispatcher.UIThread.Post(() => IsVisible = false);
        }
    }

    void Draw(DrawingContext ctx)
    {
        var color = _color();
        var now = _clock.Elapsed.TotalSeconds;
        var list = _anchors().Where(a => a.IsEffectivelyVisible && a.Bounds.Width > 1 && a.Bounds.Height > 1).ToList();
        if (list.Count == 0) return;

        var rects = new List<Rect>(list.Count);
        foreach (var a in list)
        {
            var p = a.TranslatePoint(new Point(0, 0), this);
            if (p == null) continue;
            rects.Add(new Rect(p.Value, a.Bounds.Size));
        }
        if (rects.Count == 0) return;

        // ----- 1) волна подсветки слева направо -----
        // EN: ----- 1) glow wave left to right -----
        if (_wave)
        {
            const double period = 2.8, sigma = 110;
            var span = Bounds.Width > 1 ? Bounds.Width : rects.Max(r => r.Right);
            var phase = (now % period) / period;
            var waveX = -sigma * 1.5 + phase * (span + sigma * 3);
            foreach (var r in rects)
            {
                var dist = r.Center.X - waveX;
                var a = Math.Exp(-(dist * dist) / (2 * sigma * sigma));
                if (a < 0.02) continue;
                ctx.DrawRectangle(B(color, a * 0.16), new Pen(B(color, a * 0.85), 1.6), r);
            }
        }

        // ----- 2) глитч: горизонтальные «рассыпавшиеся» полосы со сдвигом -----
        // (координаты цели берём напрямую из неё самой через TranslatePoint, а не по индексу в list/rects —
        // list фильтруется, а rects может быть короче list, если у кого-то TranslatePoint вернул null, так
        // что одинаковый индекс в обоих списках мог указывать на РАЗНЫЕ кнопки)
        // EN: ----- 2) glitch: horizontal "fallen apart" strips with an offset -----
        // (the target's coordinates are taken directly from it via TranslatePoint, not by index into list/rects —
        // list is filtered, and rects can be shorter than list if TranslatePoint returned null for someone, so
        // the same index in both lists could point to DIFFERENT buttons)
        if (_glitch && _glitchTarget != null && now < _glitchUntil && _glitchTarget.TranslatePoint(new Point(0, 0), this) is { } gp)
        {
            var r = new Rect(gp, _glitchTarget.Bounds.Size);
            var seed = (int)(now * 60) ^ _glitchTarget.GetHashCode();
            var rnd = new Random(seed);
            for (var i = 0; i < 4; i++)
            {
                var sliceY = r.Top + rnd.NextDouble() * Math.Max(1, r.Height - 3);
                var sliceH = 2 + rnd.NextDouble() * 3;
                var offX = (rnd.NextDouble() - 0.5) * Math.Min(16, r.Width * 0.3);
                var tint = i % 2 == 0 ? color : Colors.White;
                ctx.DrawRectangle(B(tint, 0.55), null, new Rect(r.X + offX, sliceY, r.Width, Math.Min(sliceH, r.Bottom - sliceY)));
            }
            // лёгкая общая вспышка рамки кнопки
            // EN: a light overall flash of the button's border
            ctx.DrawRectangle(null, new Pen(B(color, 0.5), 1), r);
        }

        // ----- 3) молния: ветвистый разряд у случайной кнопки (та же причина брать координаты
        // напрямую из цели, а не по индексу в list/rects — см. комментарий у глитча выше) -----
        // EN: ----- 3) lightning: a branching discharge on a random button (same reason to take coordinates
        // directly from the target rather than by index into list/rects — see the glitch comment above) -----
        if (_lightning && _boltTarget != null && now < _boltUntil && _boltTarget.TranslatePoint(new Point(0, 0), this) is { } lp)
        {
            var r = new Rect(lp, _boltTarget.Bounds.Size);
            // пересеивается на каждый кадр вспышки — отсюда «дрожащий» вид разряда
            // EN: reseeded on every frame of the flash — hence the "jittery" look of the discharge
            var rnd = new Random(_boltSeed ^ (int)(now * 1000));
            var startX = r.X + rnd.NextDouble() * r.Width;
            var top = new Point(startX, r.Top - 14);
            var bottom = new Point(r.X + rnd.NextDouble() * r.Width, r.Bottom + 14);
            var pts = Bolt(top, bottom, rnd, 6, Math.Max(10, r.Width * 0.22));
            DrawBolt(ctx, pts, color);
            // от середины разряда — короткое ответвление в сторону
            // EN: a short branch sideways from the middle of the discharge
            var mid = pts[pts.Count / 2];
            var branch = new Point(mid.X + (rnd.NextDouble() - 0.5) * r.Width * 0.6, mid.Y + (rnd.NextDouble() - 0.5) * 18);
            DrawBolt(ctx, Bolt(mid, branch, rnd, 3, 10), color);
        }
    }

    static List<Point> Bolt(Point a, Point b, Random rnd, int segments, double spread)
    {
        var dx = b.X - a.X; var dy = b.Y - a.Y;
        var len = Math.Sqrt(dx * dx + dy * dy);
        double nx = len > 0.001 ? -dy / len : 0, ny = len > 0.001 ? dx / len : 0;
        var pts = new List<Point>(segments + 1);
        for (var i = 0; i <= segments; i++)
        {
            var t = (double)i / segments;
            var baseX = a.X + dx * t; var baseY = a.Y + dy * t;
            // края (t=0 и t=1) без дрожания, чтобы разряд не «отрывался» от своих концов
            // EN: the edges (t=0 and t=1) have no jitter, so the discharge doesn't "detach" from its endpoints
            var jitter = (i == 0 || i == segments) ? 0 : (rnd.NextDouble() - 0.5) * spread;
            pts.Add(new Point(baseX + nx * jitter, baseY + ny * jitter));
        }
        return pts;
    }

    static void DrawBolt(DrawingContext ctx, List<Point> pts, Color color)
    {
        for (var i = 0; i < pts.Count - 1; i++)
        {
            ctx.DrawLine(new Pen(B(color, 0.25), 4), pts[i], pts[i + 1]);   // мягкое свечение вокруг
            // EN: soft glow around it
            ctx.DrawLine(new Pen(B(Colors.White, 0.9), 1.4), pts[i], pts[i + 1]); // яркая сердцевина
            // EN: bright core
        }
    }
}
