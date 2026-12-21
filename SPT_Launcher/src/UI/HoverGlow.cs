using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using System.Diagnostics;

namespace SptLauncher;

/// <summary>
/// Анимированная подсветка элемента при наведении: разгорается, затем играет один из четырёх стилей
/// (Настройки → Эффекты → «Стиль наведения»), гаснет при уходе мыши:
///  — pulse (по умолчанию, как было) — ровное дыхание свечения;
///  — wave — свечение переливается, смещаясь то влево, то вправо и обратно;
///  — glitch — к свечению добавляются короткие рывки лёгкого смещения самой кнопки;
///  — lightning — ровное дежурное свечение время от времени прерывается резкой яркой вспышкой-разрядом.
/// Цвет — свой из настроек (Settings.FxColor), если задан, иначе цвет темы (переданный сюда как color()).
/// </summary>
/// <remarks>
/// EN:
/// An animated glow highlighting an element on hover: it lights up, then plays one of four styles
/// (Settings → Effects → "Hover style"), fading out when the mouse leaves:
///  — pulse (default, as before) — a steady breathing glow;
///  — wave — the glow shimmers, shifting left then right and back;
///  — glitch — short jolts of a slight shift of the button itself are added to the glow;
///  — lightning — a steady standby glow occasionally interrupted by a sharp bright flash-discharge.
/// The color is the custom one from settings (Settings.FxColor) if set, otherwise the theme's color (passed in as color()).
/// </remarks>
public static class HoverGlow
{
    // один и тот же элемент могли попросить подсветить дважды (например, кнопка «Играть» всегда,
    // плюс общая подсветка всех кнопок в теме) — вешаем обработчики только один раз
    // EN: the same element could be asked to be highlighted twice (e.g. the "Play" button always,
    // plus the shared highlight of all buttons in the theme) — we attach the handlers only once
    static readonly ConditionalWeakTable<Control, object> Attached = new();

    static Color ResolveColor(Func<Color> fallback)
    {
        var custom = AppState.I.S.FxColor;
        return !string.IsNullOrWhiteSpace(custom) && Color.TryParse(custom, out var c) ? c : fallback();
    }

    public static void Attach(Control target, Func<Color> color)
    {
        if (Attached.TryGetValue(target, out _)) return;
        Attached.Add(target, color);

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        var clock = Stopwatch.StartNew();
        var rng = new Random();
        DropShadowEffect? fx = null;
        var shake = new TranslateTransform();
        target.RenderTransform = shake;
        double level = 0;          // 0..1 — насколько разгорелось
        // EN: 0..1 — how much it has lit up
        bool hovering = false;
        double last = 0;
        double nextBurstAt = 0, burstUntil = -1;   // для glitch/lightning — случайные короткие вспышки
        // EN: for glitch/lightning — random short flashes

        timer.Tick += (_, _) =>
        {
            var now = clock.Elapsed.TotalSeconds;
            var dt = Math.Min(now - last, 0.1); last = now;
            // PointerExited может не прийти (окно свернули, открылся диалог) — тогда без этой проверки свечение мигало бы вечно
            // EN: PointerExited might not fire (window minimized, a dialog opened) — without this check the glow would flicker forever
            if (hovering && !target.IsPointerOver) hovering = false;
            level = Math.Clamp(level + (hovering ? dt / 0.22 : -dt / 0.28), 0, 1);

            if (level <= 0 && !hovering)
            {
                target.Effect = null; fx = null;
                shake.X = 0; shake.Y = 0;
                timer.Stop();
                return;
            }

            var col = ResolveColor(color);
            fx ??= new DropShadowEffect { OffsetX = 0, OffsetY = 0 };
            fx.Color = col;
            shake.X = 0; shake.Y = 0; // по умолчанию без сдвига — включают только glitch/lightning ниже
            // EN: no shift by default — only turned on by glitch/lightning below

            switch (AppState.I.S.HoverStyle)
            {
                case "wave":
                {
                    // переливается слева направо и обратно: смещение свечения качается синусом
                    // EN: shimmers left to right and back: the glow's offset oscillates sinusoidally
                    const double period = 1.6;
                    var w = Math.Max(target.Bounds.Width, 40);
                    var phase = Math.Sin(now * 2 * Math.PI / period);
                    fx.OffsetX = phase * Math.Min(w * 0.35, 22);
                    fx.BlurRadius = level * (14 + 8 * Math.Abs(phase));
                    fx.Opacity = level * (0.5 + 0.35 * Math.Abs(phase));
                    break;
                }
                case "glitch":
                {
                    // ровный дежурный накал + короткие рывки смещения самой кнопки
                    // EN: steady standby glow + short jolts of the button itself shifting
                    if (now >= nextBurstAt)
                    {
                        burstUntil = now + 0.08 + rng.NextDouble() * 0.09;
                        nextBurstAt = now + 0.45 + rng.NextDouble() * 0.65;
                    }
                    var bursting = now < burstUntil;
                    if (bursting)
                    {
                        shake.X = (rng.NextDouble() - 0.5) * 7;
                        shake.Y = (rng.NextDouble() - 0.5) * 3;
                        fx.BlurRadius = level * 24; fx.Opacity = level * 0.85;
                    }
                    else { fx.BlurRadius = level * 11; fx.Opacity = level * 0.4; }
                    break;
                }
                case "lightning":
                {
                    // ровное дежурное свечение, которое время от времени прерывается яркой вспышкой-разрядом
                    // EN: a steady standby glow that is occasionally interrupted by a bright flash-discharge
                    if (now >= nextBurstAt)
                    {
                        burstUntil = now + 0.07 + rng.NextDouble() * 0.07;
                        nextBurstAt = now + 0.6 + rng.NextDouble() * 1.1;
                    }
                    var flashing = now < burstUntil;
                    if (flashing)
                    {
                        shake.X = (rng.NextDouble() - 0.5) * 2.5;
                        fx.Color = Lerp(col, Colors.White, 0.55);
                        fx.BlurRadius = level * 34; fx.Opacity = level;
                    }
                    else { fx.BlurRadius = level * 10; fx.Opacity = level * 0.32; }
                    break;
                }
                default: // pulse — как и раньше, ровное дыхание ~1.4 Гц
                // EN: pulse — as before, a steady breathing at ~1.4 Hz
                {
                    var pulse = 0.5 + 0.5 * Math.Sin(now * 2 * Math.PI * 1.4);
                    fx.BlurRadius = level * (16 + 16 * pulse);
                    fx.Opacity = level * (0.55 + 0.4 * pulse);
                    break;
                }
            }
            target.Effect = fx;
        };

        target.PointerEntered += (_, _) =>
        {
            if (AppState.I.S.EffectsAllOff) return; // глобальный выключатель (Настройки → Эффекты) — свечение вообще не разжигаем
            // EN: a global toggle (Settings → Effects) — the glow isn't lit at all
            hovering = true;
            fx = null;               // цвет темы/настроек мог смениться — создаём эффект заново
            // EN: the theme/settings color may have changed — recreate the effect
            nextBurstAt = 0; burstUntil = -1;
            if (!timer.IsEnabled) { last = clock.Elapsed.TotalSeconds; timer.Start(); }
        };
        target.PointerExited += (_, _) => hovering = false;
        target.DetachedFromVisualTree += (_, _) => { timer.Stop(); target.Effect = null; shake.X = 0; shake.Y = 0; };
    }

    static Color Lerp(Color a, Color b, double t) => Color.FromArgb(
        (byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
