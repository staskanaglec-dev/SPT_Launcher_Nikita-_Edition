using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace SptLauncher;

/// <summary>Страница «Инфо»: по центру картинка Discord, по клику открывается приглашение.</summary>
/// <remarks>EN: The "Info" page: a Discord image centered, clicking it opens the invite.</remarks>
public static class InfoPage
{
    const string DiscordUrl = "https://discord.gg/XCpEmx5Mn";

    public static Control Build(MainWindow w)
    {
        var overlay = new Border { Background = Brushes.Transparent, IsHitTestVisible = false };
        var frame = new Border
        {
            Width = 640, Height = 480,
            Background = Brushes.Black, ClipToBounds = true,
            BorderBrush = AppTheme.Cur.Divider, BorderThickness = new Thickness(1),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Child = new Grid { Children = { new Image { Source = Assets.Get("discord.jpg"), Stretch = Stretch.UniformToFill }, overlay } },
        };
        frame.PointerEntered += (_, _) =>
        {
            frame.BorderBrush = AppTheme.Cur.Link;
            overlay.Background = Ui.B("#14ffffff");
            Sfx.Hover();
        };
        frame.PointerExited += (_, _) => { frame.BorderBrush = AppTheme.Cur.Divider; overlay.Background = Brushes.Transparent; };
        frame.PointerPressed += (_, _) => GameService.OpenUrl(DiscordUrl);
        return frame;
    }
}
