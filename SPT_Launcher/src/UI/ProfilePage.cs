using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System.Text.Json.Nodes;

namespace SptLauncher;

/// <summary>Страница профиля: уровень, валюта, статистика, запуск игры (с вайпом по желанию).</summary>
/// <remarks>EN: Profile page: level, currency, stats, launching the game (with an optional wipe).</remarks>
public static class ProfilePage
{
    public static Control Build(MainWindow w)
    {
        var st = AppState.I;
        var p = st.Active;
        if (p == null) return ProfilesPage.Build(w);

        var wipe = new CheckBox { Content = Loc.T("wipeCheckbox"), Foreground = Ui.Fg };
        var play = Ui.Btn(Loc.T("startGame"), () => { Sfx.PlayStart(); _ = w.StartGameAsync(wipe.IsChecked == true); }, accent: true, minWidth: 180, hoverSound: false);
        play.FontSize = 16;
        play.Padding = new Thickness(20, 10);
        wipe.IsCheckedChanged += (_, _) => ((Button)play).Content = Loc.T(wipe.IsChecked == true ? "wipeAndStart" : "startGame");

        var head = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                Ui.Txt(p.HasCharacter ? p.Nickname : p.Username, 24, bold: true),
                Ui.Txt($"@{p.Username} · {p.Edition} · {p.Side}", 13, Ui.Muted),
                Ui.Txt(p.HasCharacter ? Loc.T("profileLevel", p.Level) : Loc.T("profileNoChar"), 14),
            },
        };
        if (p.HasCharacter)
        {
            head.Children.Add(new ProgressBar { Minimum = 0, Maximum = 1, Value = p.XpFraction, Height = 8, Foreground = Ui.Accent, Margin = new Thickness(0, 6, 0, 0) });
            head.Children.Add(Ui.Txt(Loc.T("xpProgress", Ui.Money(p.Exp), Ui.Money(p.NextExp)), 12, Ui.Muted));
        }

        var money = Ui.Row(18,
            Ui.Txt("₽ " + Ui.Money(p.Roubles), 14), Ui.Txt("$ " + Ui.Money(p.Dollars), 14),
            Ui.Txt("€ " + Ui.Money(p.Euros), 14), Ui.Txt("GP " + Ui.Money(p.Gp), 14));

        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = Loc.T("statsOverall"), Content = Stats(p.StatsOverall) });
        tabs.Items.Add(new TabItem { Header = Loc.T("statsPmc"), Content = Stats(p.StatsPmc) });
        tabs.Items.Add(new TabItem { Header = Loc.T("statsScav"), Content = Stats(p.StatsScav) });

        var launch = new StackPanel
        {
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Left,
            Children = { wipe, play },
        };

        // Кнопка настроек NicknameIcon — только если мод реально установлен (включён или
        // выключен, не важно) в папке текущей игры, иначе кнопке просто некуда вести.
        // DLL может лежать как прямо в plugins, так и во вложенной папке (BepInEx/plugins/NicknameIcon/...),
        // поэтому ищем рекурсивно, как и сама страница "Моды" (см. ModsPage.BuildClientSection).
        // EN: The NicknameIcon settings button — only shown if the mod is actually installed (enabled or
        // disabled, doesn't matter) in the current game folder, otherwise the button would have nowhere to go.
        // The DLL can live either directly in plugins or in a nested folder (BepInEx/plugins/NicknameIcon/...),
        // so we search recursively, same as the "Mods" page itself (see ModsPage.BuildClientSection).
        var gameDir = st.S.ResolveGameDir();
        var pluginsDir = Path.Combine(gameDir, "BepInEx", "plugins");
        var hasNicknameIcon = Directory.Exists(pluginsDir) && Directory.GetFiles(pluginsDir, "NicknameIcon.dll*", SearchOption.AllDirectories).Length > 0;

        var titleButtons = new List<Control> { Ui.Btn(Loc.T("refresh"), () => _ = w.ReloadActiveAsync()) };
        if (hasNicknameIcon)
            titleButtons.Add(Ui.Btn(Loc.T("niTitle"), () => w.ShowNicknameIconSettings(gameDir, () => w.ShowProfile())));
        titleButtons.Add(Ui.Btn(Loc.T("profileLogout"), () => { st.Active = null; w.ShowProfiles(); }));

        var content = new StackPanel
        {
            Spacing = 14,
            Children =
            {
                Ui.Title(Loc.T("playerTitle"), titleButtons.ToArray()),
                Ui.Card(new StackPanel { Spacing = 10, Children = { head, money } }),
                Ui.Card(launch),
                Ui.Card(tabs),
            },
        };
        if (p.HasCharacter)
            content.Children.Add(Ui.Card(new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    Ui.Txt(Loc.T("tutSkipHint"), 13, Ui.Muted, wrap: true),
                    Ui.Row(10,
                        Ui.Btn(Loc.T("serverStopBtn"), () =>
                        {
                            if (!ServerManager.IsRunning) { w.Toast(Loc.T("serverStopNotRunning")); return; }
                            ServerManager.Stop();
                            w.Toast(Loc.T("serverStopped"));
                        }),
                        Ui.Btn(Loc.T("tutSkip"), () =>
                        {
                            var (result, message) = TutorialSkipService.Skip(st.S, p.ProfileId);
                            w.Toast(message, result is TutorialSkipService.Result.Error or TutorialSkipService.Result.ServerRunning or TutorialSkipService.Result.NotFound);
                        })),
                },
            }));
        return new ScrollViewer { Content = new Border { Padding = new Thickness(24), Child = content } };
    }

    static readonly (string Key, string Json)[] Rows =
    {
        ("raids", "raids"), ("runThrough", "runThrough"), ("survived", "survived"), ("awol", "awol"),
        ("kia", "kia"), ("mia", "mia"), ("kills", "kills"), ("kd", "kd"),
        ("survivalRate", "survivalRate"), ("leaveRate", "leaveRate"), ("avgLife", "averageLifeSpan"),
        ("survStreak", "survivalsInARow"), ("online", "online"), ("accountLife", "accountLifetime"),
    };

    static Control Stats(JsonObject? o)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(6) };
        var i = 0;
        foreach (var (key, json) in Rows)
        {
            g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var v = o == null ? "—" : J.Str(o, json);
            if (string.IsNullOrWhiteSpace(v)) v = "—";
            var l = Ui.Txt(Loc.T(key), 13, Ui.Muted); l.Margin = new Thickness(0, 4);
            var r = Ui.Txt(v, 13, bold: true); r.Margin = new Thickness(0, 4); r.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetRow(l, i); Grid.SetRow(r, i); Grid.SetColumn(r, 1);
            g.Children.Add(l); g.Children.Add(r);
            i++;
        }
        return g;
    }
}
