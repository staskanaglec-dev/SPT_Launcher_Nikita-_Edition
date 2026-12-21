using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace SptLauncher;

/// <summary>Плитки выбора темы: общие для настроек и кнопки «Изменить тему».</summary>
/// <remarks>EN: Theme selection tiles: shared between settings and the "Change theme" button.</remarks>
public static class ThemePicker
{
    public static Control Build(MainWindow w, Action? afterPick = null)
    {
        var s = AppState.I.S;
        var wrap = new WrapPanel { MaxWidth = 340 };
        foreach (var t in AppTheme.All)
        {
            var theme = t;
            var selected = AppTheme.Cur.Key == theme.Key;
            var tile = new Border
            {
                Width = 96, Height = 64, Margin = new Thickness(0, 0, 10, 10),
                Background = theme.Bg, BorderBrush = selected ? theme.Accent : theme.Line, BorderThickness = new Thickness(selected ? 2 : 1),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center, Spacing = 6,
                    Children =
                    {
                        new Border { Height = 8, Margin = new Thickness(14, 0), Background = theme.AccentGradient },
                        new TextBlock { Text = Loc.Lang == "ru" ? theme.Ru : theme.En, FontSize = 13, Foreground = theme.Fg, HorizontalAlignment = HorizontalAlignment.Center },
                    },
                },
            };
            tile.PointerEntered += (_, _) => Sfx.Hover();
            tile.PointerPressed += (_, _) =>
            {
                if (AppTheme.Cur.Key == theme.Key) return;
                s.ThemeName = theme.Key; AppTheme.Set(theme.Key); s.Save();
                afterPick?.Invoke();
                w.ApplyTheme(); // перекрашивает окно и заново строит текущую страницу
                // EN: recolors the window and rebuilds the current page
            };
            wrap.Children.Add(tile);
        }
        return wrap;
    }
}
