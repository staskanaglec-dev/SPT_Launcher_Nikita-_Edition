using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace SptLauncher;

public sealed class App : Application
{
    public static SingleInstance? Single;

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        // Шаблоны (ControlTheme) для Avalonia.Controls.ColorPicker (ColorView и т.п., см.
        // NicknameIconSettingsPage) — без этого стиля сам контрол без разметки/шаблона
        // грузится без разметки, а не рисуется. Во всём проекте нет ни одного .axaml-файла
        // (всё строится в коде), поэтому подключаем ресурс стилей напрямую по URI, а не через
        // <StyleInclude> в XAML, как в обычном Avalonia-проекте.
        Styles.Add(new StyleInclude(new Uri("avares://SPT_Launcher/"))
        {
            Source = new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml"),
        });
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var st = AppState.I;

            // ошибка в обработчике события (в т.ч. async void) больше не валит весь лаунчер — пишем в лог и продолжаем
            Dispatcher.UIThread.UnhandledException += (_, e) => { Log.Error("UI", e.Exception); e.Handled = true; };
            Loc.Lang = st.S.Language;
            AppTheme.Set(st.S.ThemeName);
            RequestedThemeVariant = AppTheme.Cur.Light ? ThemeVariant.Light : ThemeVariant.Dark;
            Resources["SystemAccentColor"] = ((Avalonia.Media.ISolidColorBrush)AppTheme.Cur.Accent).Color;
            Log.Debug = st.S.DebugLogging;

            var w = new MainWindow();
            w.Tray = new TrayService(w);
            desktop.MainWindow = w;

            // второй запуск лаунчера просто показывает первое окно
            Single?.Listen(() => Dispatcher.UIThread.Post(w.ShowFromTray));

            w.Opened += async (_, _) =>
            {
                if (st.S.ToolMode == ToolService.ModeOnStart && ToolService.IsConfigured(st.S))
                {
                    var terr = ToolService.Start(st.S);
                    if (terr != null) w.Toast(Loc.T("toolErr", ToolService.DisplayName(st.S), terr), true);
                }
                try { await w.AutoConnectAsync(); } catch (Exception ex) { Log.Error("AutoConnect", ex); } };
            desktop.Exit += (_, _) =>
            {
                if (st.S.StopServerOnExit) ServerManager.Stop();
                if (st.S.ToolCloseWithGame && st.S.ToolMode != ToolService.ModeBeforeGame) ToolService.Stop();
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
