using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace SptLauncher;

/// <summary>Профили выбранного сервера: вход, создание, удаление, копирование ID.</summary>
/// <remarks>EN: Profiles of the selected server: login, creation, deletion, copying the ID.</remarks>
public static class ProfilesPage
{
    public static Control Build(MainWindow w)
    {
        var st = AppState.I;
        var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var p in st.Profiles) wrap.Children.Add(Card(w, p));

        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(Ui.Title(
            Loc.T("profilesTitle", st.Server?.Name ?? ""),
            Ui.Btn(Loc.T("refresh"), () => _ = Refresh(w)),
            Ui.Btn(Loc.T("profileCreate"), () => _ = Create(w), accent: true),
            Ui.Btn(Loc.T("disconnect"), () => { st.Disconnect(); w.ShowServers(); })));
        if (st.Profiles.Count == 0) content.Children.Add(Ui.Txt(Loc.T("profilesEmpty"), 14, Ui.Muted));
        content.Children.Add(wrap);
        return new ScrollViewer { Content = new Border { Padding = new Thickness(24), Child = content } };
    }

    static Control Card(MainWindow w, MiniProfile p)
    {
        var title = p.HasCharacter ? p.Nickname : p.Username;
        var sub = p.Invalid ? Loc.T("profileInvalid")
            : p.HasCharacter ? $"{Loc.T("profileLevel", p.Level)} · {p.Side} · {p.Edition}"
            : $"{Loc.T("profileNoChar")} · {p.Edition}";

        var info = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                Ui.Txt(title, 17, bold: true),
                Ui.Txt("@" + p.Username, 12, Ui.Muted),
                Ui.Txt(sub, 13, p.Invalid ? Ui.Danger : Ui.Muted),
                Ui.Txt(p.ProfileId, 11, Ui.Muted, mono: true),
            },
        };
        if (p.HasCharacter)
            info.Children.Add(new ProgressBar { Minimum = 0, Maximum = 1, Value = p.XpFraction, Height = 6, Foreground = Ui.Accent, Margin = new Thickness(0, 4, 0, 0) });

        var open = Ui.Btn(Loc.Lang == "ru" ? "Войти" : "Open", () => _ = w.LoginAsync(p), accent: true);
        open.IsEnabled = !p.Invalid;
        var actions = Ui.Row(6, open,
            Ui.Btn(Loc.T("profileCopyId"), () => _ = CopyId(w, p)),
            Ui.Btn(Loc.T("delete"), () => _ = Remove(w, p), danger: true));
        actions.Margin = new Thickness(0, 8, 0, 0);

        var card = Ui.Card(new StackPanel { Spacing = 4, Children = { info, actions } });
        card.Width = 330;
        card.Margin = new Thickness(0, 0, 12, 12);
        return card;
    }

    static async Task CopyId(MainWindow w, MiniProfile p)
    {
        if (w.Clipboard != null) await w.Clipboard.SetTextAsync(p.ProfileId);
        w.Toast(Loc.T("profileCopied"));
    }

    static async Task Refresh(MainWindow w)
    {
        try { await AppState.I.RefreshProfilesAsync(); w.ShowProfiles(); }
        catch (Exception ex) { await Dialogs.Error(w, ex.Message); }
    }

    static async Task Create(MainWindow w)
    {
        var st = AppState.I;
        var login = Dialogs.Input("");
        var ed = new ComboBox { ItemsSource = st.Editions, HorizontalAlignment = HorizontalAlignment.Stretch, SelectedIndex = st.Editions.Count > 0 ? 0 : -1 };
        var body = new StackPanel
        {
            Spacing = 10,
            Children = { Dialogs.Labeled(Loc.T("profileLogin"), login), Dialogs.Labeled(Loc.T("profileEdition"), ed) },
        };
        var ok = await Dialogs.Form(w, Loc.T("profileCreateTitle"), body, Loc.T("create"), Loc.T("cancel"), () =>
            (login.Text ?? "").Trim().Length < 3 ? Loc.T("errLoginShort")
            : ed.SelectedItem is null ? Loc.T("errPickEdition")
            : st.Profiles.Any(x => x.Username.Equals(login.Text!.Trim(), StringComparison.OrdinalIgnoreCase)) ? Loc.T("errProfileExists") : null);
        if (!ok) return;

        var name = login.Text!.Trim();
        try
        {
            if (!await st.Api!.RegisterAsync(name, (string)ed.SelectedItem!)) { await Dialogs.Error(w, Loc.T("errRegister")); return; }
            await st.RefreshProfilesAsync();
            var created = st.Profiles.FirstOrDefault(x => x.Username == name);
            if (created != null) await w.LoginAsync(created); else w.ShowProfiles();
        }
        catch (Exception ex) { await Dialogs.Error(w, ex.Message); }
    }

    static async Task Remove(MainWindow w, MiniProfile p)
    {
        var st = AppState.I;
        if (!await Dialogs.Confirm(w, Loc.T("profileRemoveTitle"), Loc.T("profileRemoveText", p.HasCharacter ? p.Nickname : p.Username, p.ProfileId), Loc.T("delete"), Loc.T("cancel"), danger: true)) return;
        try
        {
            if (!await st.Api!.RemoveAsync(p.Username)) { await Dialogs.Error(w, Loc.T("errRemove")); return; }
            if (st.S.PreferredProfile == p.Username && st.S.PreferredServerId == st.Server?.Id) { st.S.PreferredProfile = ""; st.S.Save(); }
            await st.RefreshProfilesAsync();
            w.ShowProfiles();
        }
        catch (Exception ex) { await Dialogs.Error(w, ex.Message); }
    }
}
