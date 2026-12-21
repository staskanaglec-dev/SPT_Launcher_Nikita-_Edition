using Avalonia;
using Avalonia.Controls;

namespace SptLauncher;

/// <summary>Иконка в трее: «Открыть», страницы модов выбранного сервера, «Выход».</summary>
/// <remarks>EN: Tray icon: "Open", the mod pages of the selected server, "Exit".</remarks>
public sealed class TrayService : IDisposable
{
    readonly MainWindow _w;
    readonly TrayIcon _icon;

    public TrayService(MainWindow w)
    {
        _w = w;
        _icon = new TrayIcon { Icon = Assets.WindowIcon(), ToolTipText = "SPT Launcher", IsVisible = true };
        _icon.Clicked += (_, _) => _w.ShowFromTray();
        Rebuild();
        TrayIcon.SetIcons(Application.Current!, new TrayIcons { _icon });
    }

    public void Rebuild()
    {
        var menu = new NativeMenu();
        var show = new NativeMenuItem(Loc.T("trayShow"));
        show.Click += (_, _) => _w.ShowFromTray();
        menu.Add(show);

        var mods = new NativeMenuItem(Loc.T("navMods"));
        mods.Click += (_, _) => _w.OpenModPages();
        menu.Add(mods);

        menu.Add(new NativeMenuItemSeparator());
        var exit = new NativeMenuItem(Loc.T("trayExit"));
        exit.Click += (_, _) => _w.ExitApp();
        menu.Add(exit);
        _icon.Menu = menu;
    }

    public void Dispose() => _icon.IsVisible = false;
}
