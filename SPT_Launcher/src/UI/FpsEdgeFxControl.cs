using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace SptLauncher;

/// <summary>
/// Необязательный визуальный эффект по кромке подложки счётчика FPS (см. FpsOverlayWindow,
/// Настройки → Счётчик FPS → «Эффект кромки»): лежит прозрачным слоем поверх тёмной подложки
/// (IsHitTestVisible = false — не мешает перетаскиванию окошка мышью за подложку под собой) и рисует
/// рамку по её контуру, повторяя скруглённые углы подложки (радиус — как у неё, см. CornerRadiusPx).
///
/// Два режима:
///  — pulse: ровное «дыхание» — альфа цвета плавно колеблется по синусоиде, толщина рамки не меняется;
///  — snake: по контуру бежит один короткий яркий отрезок — технически это обычный штрих-пунктир
///    (DashStyle) с одним длинным и одним коротким штрихом, чья длина равна длине всего периметра минус
///    отрезок, а DashOffset равномерно увеличивается каждый кадр — ровно тот же трюк, которым рисуют
///    «marching ants» в редакторах выделения; в Avalonia длины штриха указываются в кратных толщине
///    линии единицах, поэтому все длины ниже переведены из пикселей в эти единицы.
/// Выключается выбором «none» — тогда IsVisible=false и Render вообще не вызывается.
/// </summary>
/// <remarks>
/// EN:
/// An optional visual effect on the edge of the FPS counter's backing panel (see FpsOverlayWindow,
/// Settings → FPS Counter → "Edge effect"): sits as a transparent layer over the dark backing panel
/// (IsHitTestVisible = false — doesn't interfere with dragging the window by the panel underneath) and draws
/// a border following its outline, matching the panel's rounded corners (radius same as its, see CornerRadiusPx).
///
/// Two modes:
///  — pulse: a steady "breathing" — the color's alpha smoothly oscillates sinusoidally, the border thickness stays constant;
///  — snake: one short bright segment runs along the outline — technically it's a regular dash pattern
///    (DashStyle) with one long and one short dash, whose length equals the whole perimeter length minus
///    the segment, with DashOffset increasing evenly every frame — exactly the same trick used to draw
///    "marching ants" in selection editors; in Avalonia dash lengths are given in units multiples of the stroke
///    thickness, so all lengths below are converted from pixels into those units.
/// Turned off by selecting "none" — then IsVisible=false and Render isn't called at all.
/// </remarks>
public sealed class FpsEdgeFxControl : Control
{
    const double CornerRadiusPx = 5; // должно совпадать с CornerRadius подложки (_back) в FpsOverlayWindow
    // EN: must match the CornerRadius of the backing panel (_back) in FpsOverlayWindow
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    readonly Stopwatch _clock = Stopwatch.StartNew();
    string _mode = "none";
    Color _color = Colors.Lime;

    public FpsEdgeFxControl()
    {
        IsHitTestVisible = false;
        _timer.Tick += (_, _) => InvalidateVisual();
    }

    public void SetMode(string mode)
    {
        _mode = mode is "pulse" or "snake" ? mode : "none";
        IsVisible = _mode != "none";
        if (IsVisible) _timer.Start(); else _timer.Stop();
        InvalidateVisual();
    }

    public void SetColor(Color c) { _color = c; InvalidateVisual(); }

    public override void Render(DrawingContext ctx)
    {
        if (_mode == "none") return;
        try { Draw(ctx); }
        catch (Exception ex)
        {
            // эффект не должен ронять окно счётчика FPS — тихо выключаем себя и пишем в лог
            // EN: an effect must not crash the FPS counter window — we quietly disable ourselves and log it
            Log.Error("FpsEdgeFxControl", ex);
            _mode = "none";
            _timer.Stop();
            Dispatcher.UIThread.Post(() => IsVisible = false);
        }
    }

    void Draw(DrawingContext ctx)
    {
        var w = Bounds.Width; var h = Bounds.Height;
        if (w < 4 || h < 4) return;

        var radius = Math.Min(CornerRadiusPx, Math.Min(w, h) / 2);
        var rect = new Rect(1, 1, Math.Max(1, w - 2), Math.Max(1, h - 2));
        var rr = new RoundedRect(rect, radius, radius);
        var now = _clock.Elapsed.TotalSeconds;

        if (_mode == "pulse")
        {
            var alpha = 0.35 + 0.35 * Math.Sin(now * 2.4);
            var pen = new Pen(new SolidColorBrush(Color.FromArgb((byte)Math.Clamp(alpha * 255, 0, 255), _color.R, _color.G, _color.B)), 2.2);
            ctx.DrawRectangle(null, pen, rr);
            return;
        }

        // snake — бегущий по периметру отрезок через штрих-пунктир с одним штрихом на весь контур
        // EN: snake — a segment running along the perimeter via a dash pattern with one stroke covering the whole outline
        const double thickness = 2.6;
        var perimeter = 2 * (rect.Width + rect.Height) - 8 * radius + 2 * Math.PI * radius;
        if (perimeter < 8) return;

        var litPx = Math.Max(10, perimeter * 0.16);
        var dashOnUnits = litPx / thickness;
        var dashOffUnits = Math.Max(0.1, (perimeter - litPx) / thickness);
        var speedPxPerSec = perimeter * 0.4; // примерно один оборот по периметру за ~2.5с
        // EN: approximately one full loop around the perimeter every ~2.5s
        var patternUnits = dashOnUnits + dashOffUnits;
        var offsetUnits = now * speedPxPerSec / thickness % patternUnits;

        var pen2 = new Pen(new SolidColorBrush(_color), thickness,
            dashStyle: new DashStyle(new[] { dashOnUnits, dashOffUnits }, offsetUnits),
            lineCap: PenLineCap.Round);
        ctx.DrawRectangle(null, pen2, rr);
    }
}
