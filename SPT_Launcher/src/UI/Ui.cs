using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace SptLauncher;

/// <summary>Палитра и маленькие фабрики элементов.</summary>
/// <remarks>EN: Palette and small element factories.</remarks>
public static class Ui
{
    // Цвета берутся из текущей темы (см. Theme.cs)
    // EN: colors come from the current theme (see Theme.cs)
    public static IBrush Bg => AppTheme.Cur.Bg;
    public static IBrush Sidebar => AppTheme.Cur.Sidebar;
    public static IBrush Panel => AppTheme.Cur.Panel;
    public static IBrush Panel2 => AppTheme.Cur.Panel2;
    public static IBrush Line => AppTheme.Cur.Line;
    public static IBrush Accent => AppTheme.Cur.Accent;
    public static IBrush Link => AppTheme.Cur.Link;
    public static IBrush Danger => AppTheme.Cur.Danger;
    public static IBrush Muted => AppTheme.Cur.Muted;
    public static IBrush Fg => AppTheme.Cur.Fg;
    public static IBrush Ok => AppTheme.Cur.Ok;
    public static IBrush Warn => AppTheme.Cur.Warn;
    public static IBrush BtnText => AppTheme.Cur.BtnText;
    public static IBrush AccentGradient => AppTheme.Cur.AccentGradient;

    public static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));

    public static TextBlock Txt(string s, double size = 14, IBrush? fg = null, bool bold = false, bool wrap = false, bool mono = false)
    {
        var t = new TextBlock { Text = s, FontSize = size, Foreground = fg ?? Fg, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap };
        if (bold) t.FontWeight = FontWeight.SemiBold;
        if (mono) t.FontFamily = new FontFamily("Consolas, Cascadia Mono, monospace");
        return t;
    }

    public static Button Btn(string text, Action onClick, bool accent = false, bool danger = false, double minWidth = 0, bool hoverSound = true)
    {
        var b = new Button
        {
            Content = text,
            Padding = new Thickness(14, 7),
            // v1.10.33 — Стасян: в теме Terragroup подсказки/подсветка при наведении на кнопки
            // были прямоугольными — потому что у самих кнопок CornerRadius был 0 (острые углы),
            // и обводка/глоу (HoverGlow — DropShadowEffect) в точности повторяет эту же острую
            // форму. Скругляем кнопки — заодно скругляется и подсветка на hover.
            // EN: v1.10.33 — Stasyan: in the Terragroup theme, the hover highlight/glow on buttons
            // was rectangular — because the buttons themselves had CornerRadius 0 (sharp corners),
            // and the outline/glow (HoverGlow — DropShadowEffect) exactly mirrors that same sharp
            // shape. Rounding the buttons — which also rounds the hover highlight along with them.
            CornerRadius = new CornerRadius(8),
            MinWidth = minWidth,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand),
            // у Fluent по умолчанию на hover/press плавно анимируются свойства кнопки (в т.ч. размер
            // контента) — вместе с плашкой-картинкой «Играть» это дёргало букву «Р»; отключаем совсем,
            // подсветка и так идёт через HoverGlow
            // EN: by default, Fluent smoothly animates button properties on hover/press (including content
            // size) — combined with the "Play" image tile, this made the letter "Р" jitter; disabling it entirely,
            // the highlight already comes through HoverGlow anyway
            Transitions = new Avalonia.Animation.Transitions(),
        };
        if (accent) { b.Background = AccentGradient; b.Foreground = BtnText; b.FontWeight = FontWeight.SemiBold; }
        else if (danger) { b.Background = Danger; b.Foreground = Brushes.White; }
        else { b.Background = Panel2; b.Foreground = Fg; b.BorderBrush = Line; b.BorderThickness = new Thickness(1); }
        // Fluent при наведении красит кнопку своим цветом и «съедает» градиент — задаём свои состояния
        // EN: Fluent paints the button with its own color on hover and "eats" the gradient — so we set our own states
        var hoverBg = accent ? AccentGradient : danger ? Danger : Line;
        b.Resources["ButtonBackgroundPointerOver"] = hoverBg;
        b.Resources["ButtonBackgroundPressed"] = hoverBg;
        b.Resources["ButtonForegroundPointerOver"] = b.Foreground ?? Fg;
        b.Resources["ButtonForegroundPressed"] = b.Foreground ?? Fg;
        b.Resources["ButtonBorderBrushPointerOver"] = b.BorderBrush ?? Brushes.Transparent;
        b.Resources["ButtonBorderBrushPressed"] = b.BorderBrush ?? Brushes.Transparent;
        b.Click += (_, _) => onClick();
        if (hoverSound) b.PointerEntered += (_, _) => Sfx.Hover();
        if (accent) BioOverlay.Current?.Register(b);
        if (AppTheme.Cur.GlowAllButtons) HoverGlow.Attach(b, () => AppTheme.Cur.Glow);
        return b;
    }

    public static Border Card(Control child, double padding = 14)
        => new()
        {
            Background = Panel,
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(padding),
            Child = child,
        };

    public static Border Dot(IBrush c) => new() { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = c, VerticalAlignment = VerticalAlignment.Center };

    public static StackPanel Row(double spacing = 8, params Control[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    public static Control Title(string s, params Control[] right)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 14) };
        g.Children.Add(Txt(s, 22, bold: true));
        var r = Row(8, right);
        r.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(r, 1);
        g.Children.Add(r);
        return g;
    }

    public static string Money(long v) => v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", " ");
}
