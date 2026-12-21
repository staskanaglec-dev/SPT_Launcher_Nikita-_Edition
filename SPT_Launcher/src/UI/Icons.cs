using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace SptLauncher;

/// <summary>Маленькие значки, нарисованные геометрией (без шрифтов и файлов).</summary>
/// <remarks>EN: Small icons drawn with geometry (no fonts or files).</remarks>
public static class Icons
{
    static Avalonia.Controls.Shapes.Path P(string data, IBrush stroke, double w, double h, double thick = 1.4, IBrush? fill = null)
        => new() { Data = Geometry.Parse(data), Stroke = stroke, StrokeThickness = thick, Fill = fill, Width = w, Height = h, Stretch = Stretch.None };

    /// <summary>Шестерёнка (настройки).</summary>
    /// <remarks>EN: A gear (settings).</remarks>
    public static Control Gear(IBrush brush)
    {
        var c = new Canvas { Width = 18, Height = 18 };
        c.Children.Add(new Ellipse { Width = 8, Height = 8, Stroke = brush, StrokeThickness = 2, [Canvas.LeftProperty] = 5.0, [Canvas.TopProperty] = 5.0 });
        for (var i = 0; i < 8; i++)
        {
            var a = i * Math.PI / 4;
            var x1 = 9 + Math.Cos(a) * 5.5; var y1 = 9 + Math.Sin(a) * 5.5;
            var x2 = 9 + Math.Cos(a) * 8.2; var y2 = 9 + Math.Sin(a) * 8.2;
            c.Children.Add(new Line { StartPoint = new Point(x1, y1), EndPoint = new Point(x2, y2), Stroke = brush, StrokeThickness = 2.2 });
        }
        return c;
    }

    /// <summary>Палитра (смена темы): круг и три точки.</summary>
    /// <remarks>EN: A palette (theme change): a circle and three dots.</remarks>
    public static Control Palette(IBrush brush)
    {
        var c = new Canvas { Width = 18, Height = 18 };
        c.Children.Add(new Ellipse { Width = 16, Height = 16, Stroke = brush, StrokeThickness = 1.8, [Canvas.LeftProperty] = 1.0, [Canvas.TopProperty] = 1.0 });
        foreach (var (x, y) in new[] { (5.0, 6.0), (9.0, 4.0), (12.5, 7.5) })
            c.Children.Add(new Ellipse { Width = 3, Height = 3, Fill = brush, [Canvas.LeftProperty] = x, [Canvas.TopProperty] = y });
        return c;
    }

    /// <summary>Три ползунка (настройки игры: графика/звук) — три горизонтальные линии с бегунками
    /// на разной высоте, в отличие от шестерёнки (Gear, настройки лаунчера).</summary>
    /// <remarks>EN: Three sliders (game settings: graphics/sound) — three horizontal lines with knobs
    /// at different heights, unlike the gear (Gear, launcher settings).</remarks>
    public static Control Sliders(IBrush brush)
    {
        var c = new Canvas { Width = 18, Height = 18 };
        var knobX = new[] { 11.0, 5.0, 13.0 };
        for (var i = 0; i < 3; i++)
        {
            var y = 3.0 + i * 6.0;
            c.Children.Add(new Line { StartPoint = new Point(0, y), EndPoint = new Point(18, y), Stroke = brush, StrokeThickness = 1.6, Opacity = 0.9 });
            c.Children.Add(new Ellipse { Width = 5, Height = 5, Fill = brush, [Canvas.LeftProperty] = knobX[i] - 2.5, [Canvas.TopProperty] = y - 2.5 });
        }
        return c;
    }

    /// <summary>Шеврон вниз ⌄.</summary>
    /// <remarks>EN: A downward chevron ⌄.</remarks>
    public static Control Chevron(IBrush brush) => P("M0,0 L4,4 L8,0", brush, 9, 5, 1.6);

    /// <summary>Треугольник «играть».</summary>
    /// <remarks>EN: A "play" triangle.</remarks>
    public static Control PlayTriangle(IBrush fill) => P("M0,0 L14,8 L0,16 Z", fill, 14, 16, 0, fill);
}
