using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace SptLauncher;

/// <summary>
/// Вкладка «Сервер»: либо живой лог запущенного SPT.Server.exe в оформлении текущей темы,
/// либо, если в настройках выбрана системная консоль, краткая подсказка и кнопка её открыть заново.
/// </summary>
/// <remarks>EN: The "Server" tab: either a live log of the running SPT.Server.exe styled in the current theme,
/// or, if the system console is selected in settings, a short hint and a button to reopen it.
/// </remarks>
public static class ServerLogPage
{
    public static Control Build(MainWindow w)
    {
        var s = AppState.I.S;
        if (s.ServerViewMode == "consoleWindow") return BuildConsoleHint(w);

        var t = AppTheme.Cur;
        // Фон/текст по умолчанию — как в настоящей консоли (чёрный фон, светло-серый текст), а не
        // цвета текущей темы лаунчера: строки с явным ANSI-цветом (см. AnsiText) всё равно красятся
        // поверх этого цветом сервера, а не окрашенные остаются как в cmd — серо-белыми на чёрном.
        // EN: Default background/text — like a real console (black background, light-gray text), not
        // the launcher's current theme colors: lines with an explicit ANSI color (see AnsiText) are still
        // colored over this by the server's own color, and uncolored lines stay like in cmd — gray-white on black.
        var consoleFg = new SolidColorBrush(Color.Parse("#CCCCCC"));
        var consoleBg = new SolidColorBrush(Color.Parse("#0C0C0C"));
        var box = new SelectableTextBlock
        {
            FontFamily = new FontFamily("Consolas, Cascadia Mono, monospace"),
            FontSize = 12.5, Foreground = consoleFg, TextWrapping = TextWrapping.Wrap,
        };
        var scroller = new ScrollViewer { Content = box, Padding = new Thickness(18, 14) };

        void Refresh()
        {
            var lines = ServerManager.SnapshotLog();
            box.Inlines!.Clear();
            if (lines.Count == 0)
                box.Inlines.Add(new Avalonia.Controls.Documents.Run(
                    ServerManager.IsRunning ? Loc.T("serverLogEmpty") : Loc.T("serverLogWaiting")) { Foreground = consoleFg });
            else
                foreach (var inline in AnsiText.Build(lines, consoleFg)) box.Inlines.Add(inline);
            scroller.ScrollToEnd();
        }
        Refresh();

        void OnChanged() => Dispatcher.UIThread.Post(Refresh);
        ServerManager.LogChanged += OnChanged;
        scroller.DetachedFromVisualTree += (_, _) => ServerManager.LogChanged -= OnChanged;

        var dot = Ui.Dot(ServerManager.IsRunning ? Ui.Ok : Ui.Muted);
        var status = Ui.Txt(ServerManager.IsRunning ? Loc.T("statusOnline") : Loc.T("serverLogWaiting"), 13, Ui.Muted);
        var logCard = new Border
        {
            Background = consoleBg, Child = scroller, Height = 440,
            // Black Division: страница по умолчанию занимает всю ширину _content, а это больше, чем
            // безопасная зона внутри рамки (дальше вправо — декоративная полоса с заклёпками, см.
            // Assets.ContentSafeWidthBD) — окно лога в неё залезало. Отнимаем ещё и отступы внешнего
            // Border (Padding 24 с каждой стороны) у этой страницы, чтобы попасть точно в зону.
            // EN: Black Division: the page uses the full _content width by default, which is wider than
            // the safe zone inside the frame (further right is a decorative rivet strip, see
            // Assets.ContentSafeWidthBD) — the log box was spilling into it. We also subtract this page's
            // outer Border padding (24 on each side) to land exactly inside the safe zone.
            MaxWidth = t.FrameFx ? Assets.ContentSafeWidthBD - 48 : double.PositiveInfinity,
        };

        // Декоративная металлическая рамка (assets/frame_console.png — прислана пользователем)
        // накладывается поверх окна лога: у картинки прозрачная середина и непрозрачная тонкая
        // окантовка по краям, так что снизу остаётся виден чёрный консольный фон, а сверху — рамка.
        // EN: A decorative metal frame (assets/frame_console.png — provided by the user)
        // is overlaid on top of the log box: the image has a transparent middle and a thin opaque
        // border around the edges, so the black console background stays visible underneath, with the frame on top.
        Control logFramed = logCard;
        if (Assets.FrameConsole is { } frameBmp)
        {
            logFramed = new Panel
            {
                Height = 440,
                MaxWidth = logCard.MaxWidth,
                Children =
                {
                    logCard,
                    new Image { Source = frameBmp, Stretch = Stretch.Fill, IsHitTestVisible = false },
                },
            };
        }

        var content = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                Ui.Title(Loc.T("navServerLog"), Ui.Row(6, dot, status)),
                logFramed,
            },
        };
        return new ScrollViewer { Content = new Border { Padding = new Thickness(24), Child = content } };
    }

    static Control BuildConsoleHint(MainWindow w)
    {
        var body = new StackPanel
        {
            Spacing = 14,
            Children =
            {
                Ui.Txt(Loc.T("serverConsoleNote"), 14, Ui.Muted, wrap: true),
                Ui.Txt(ServerManager.IsRunning
                    ? Loc.T("serverConsoleOpened")
                    : Loc.T("serverLogWaiting"), 14, wrap: true),
            },
        };
        var content = new StackPanel { Spacing = 12, Children = { Ui.Title(Loc.T("navServerLog")), Ui.Card(body) } };
        return new ScrollViewer { Content = new Border { Padding = new Thickness(24), Child = content } };
    }
}
