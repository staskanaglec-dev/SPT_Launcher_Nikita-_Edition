using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace SptLauncher;

/// <summary>Список серверов: добавление, правка, удаление, живой статус.</summary>
/// <remarks>EN: The server list: adding, editing, deleting, live status.</remarks>
public static class ServersPage
{
    // подвкладки «Серверы» / «Моды» внутри раздела — простой переключатель двумя кнопками
    // (у кнопки текущей подвкладки включён акцентный стиль через параметр accent у Ui.Btn)
    // EN: the "Servers" / "Mods" sub-tabs inside the section — a simple two-button switcher
    // (the button of the current sub-tab has the accent style turned on via Ui.Btn's accent parameter)
    public static Control Build(MainWindow w)
    {
        var tabsHost = new ContentControl();
        var pageHost = new ContentControl();
        var active = 0;
        void Render()
        {
            tabsHost.Content = Ui.Row(8,
                Ui.Btn(Loc.T("serversSubServers"), () => { active = 0; Render(); }, accent: active == 0),
                Ui.Btn(Loc.T("serversSubMods"), () => { active = 1; Render(); }, accent: active == 1));
            pageHost.Content = active == 0 ? BuildServersTab(w) : ModsPage.Build(w);
        }
        Render();

        var top = new Border { Padding = new Thickness(24, 24, 24, 14), Child = tabsHost };
        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        root.Children.Add(pageHost);
        return root;
    }

    static Control BuildServersTab(MainWindow w)
    {
        var st = AppState.I;
        var list = new StackPanel { Spacing = 10 };
        var dots = new Dictionary<int, (Border Dot, TextBlock Label)>();

        foreach (var s in st.S.Servers) list.Children.Add(Card(w, s, dots));
        if (st.S.Servers.Count == 0) list.Children.Add(Ui.Txt(Loc.T("serverEmpty"), 14, Ui.Muted));

        var root = new StackPanel
        {
            Children =
            {
                Ui.Title(Loc.T("navServers"), Ui.Btn(Loc.T("serverAdd"), () => _ = Add(w), accent: true)),
                list,
            },
        };

        // опрос статусов, пока страница на экране
        // EN: poll statuses while the page is on screen
        var cts = new CancellationTokenSource();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        async Task Poll()
        {
            foreach (var s in st.S.Servers.ToList())
            {
                if (!dots.TryGetValue(s.Id, out var ui)) continue;
                var ok = await new SptApi(s).PingAsync(cts.Token, 3);
                if (cts.IsCancellationRequested) return;
                ui.Dot.Background = ok ? Ui.Ok : Ui.Danger;
                ui.Label.Text = Loc.T(ok ? "statusOnline" : "statusOffline");
            }
        }
        timer.Tick += async (_, _) => { try { await Poll(); } catch { } };
        root.AttachedToVisualTree += (_, _) => { timer.Start(); _ = Poll(); };
        root.DetachedFromVisualTree += (_, _) => { timer.Stop(); cts.Cancel(); };
        return new ScrollViewer { Content = new Border { Padding = new Thickness(24, 0, 24, 24), Child = root } };
    }

    static Control Card(MainWindow w, ServerEntry s, Dictionary<int, (Border, TextBlock)> dots)
    {
        var dot = Ui.Dot(Ui.Warn);
        var status = Ui.Txt(Loc.T("statusChecking"), 12, Ui.Muted);
        dots[s.Id] = (dot, status);

        var name = Ui.Row(8, Ui.Txt(s.Name, 16, bold: true));
        if (s.Locked) name.Children.Add(Ui.Txt("· " + Loc.T("builtIn"), 12, Ui.Muted));

        var info = new StackPanel
        {
            Spacing = 4,
            Children = { name, Ui.Txt(s.Address, 13, Ui.Muted, mono: true), Ui.Row(6, dot, status) },
        };

        var buttons = Ui.Row(8, Ui.Btn(ConnectLabel(), () => _ = w.ConnectAsync(s), accent: true));
        if (!s.Locked)
        {
            buttons.Children.Add(Ui.Btn(Loc.T("edit"), () => _ = Edit(w, s)));
            buttons.Children.Add(Ui.Btn(Loc.T("delete"), () => _ = Remove(w, s), danger: true));
        }
        buttons.VerticalAlignment = VerticalAlignment.Center;

        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        g.Children.Add(info);
        Grid.SetColumn(buttons, 1);
        g.Children.Add(buttons);
        return Ui.Card(g);
    }

    static string ConnectLabel() => Loc.Lang == "ru" ? "Подключиться" : "Connect";

    static async Task Add(MainWindow w)
    {
        var name = Dialogs.Input(Loc.T("serverName"));
        var addr = Dialogs.Input("127.0.0.1:6969");
        var body = new StackPanel
        {
            Spacing = 10,
            Children = { Dialogs.Labeled(Loc.T("serverName"), name), Dialogs.Labeled(Loc.T("serverAddress"), addr) },
        };
        var ok = await Dialogs.Form(w, Loc.T("serverAddTitle"), body, Loc.T("create"), Loc.T("cancel"), () =>
            string.IsNullOrWhiteSpace(name.Text) ? Loc.T("serverNameRequired")
            : string.IsNullOrWhiteSpace(addr.Text) ? Loc.T("serverAddrRequired") : null);
        if (!ok) return;
        var st = AppState.I;
        st.S.Servers.Add(new ServerEntry { Name = name.Text!.Trim(), Address = addr.Text!.Trim(), Id = Random.Shared.Next(1, int.MaxValue) });
        st.S.Save();
        w.ShowServers();
    }

    static async Task Edit(MainWindow w, ServerEntry s)
    {
        var name = Dialogs.Input(Loc.T("serverName"), s.Name);
        var addr = Dialogs.Input("127.0.0.1:6969", s.Address);
        var body = new StackPanel
        {
            Spacing = 10,
            Children = { Dialogs.Labeled(Loc.T("serverName"), name), Dialogs.Labeled(Loc.T("serverAddress"), addr) },
        };
        var ok = await Dialogs.Form(w, Loc.T("serverEditTitle"), body, Loc.T("save"), Loc.T("cancel"), () =>
            string.IsNullOrWhiteSpace(name.Text) ? Loc.T("serverNameRequired")
            : string.IsNullOrWhiteSpace(addr.Text) ? Loc.T("serverAddrRequired") : null);
        if (!ok) return;
        s.Name = name.Text!.Trim();
        s.Address = addr.Text!.Trim();
        AppState.I.S.Save();
        w.ShowServers();
    }

    static async Task Remove(MainWindow w, ServerEntry s)
    {
        if (!await Dialogs.Confirm(w, Loc.T("delete"), Loc.T("serverRemoveText", s.Name, s.Address), Loc.T("delete"), Loc.T("cancel"), danger: true)) return;
        var st = AppState.I;
        st.S.Servers.RemoveAll(x => x.Id == s.Id);
        if (st.S.PreferredServerId == s.Id) { st.S.PreferredServerId = 0; st.S.PreferredProfile = ""; }
        st.S.Save();
        if (st.Server?.Id == s.Id) st.Disconnect();
        w.ShowServers();
    }
}
