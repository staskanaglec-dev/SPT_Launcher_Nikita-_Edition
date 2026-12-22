using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using System.Text.Json;

namespace SptLauncher;

/// <summary>Подвкладка «Моды» в разделе «Серверы» (см. ServersPage): список серверных модов
/// (папки с package.json в user/mods у SPT.Server.exe) и клиентских модов (*.dll в BepInEx/plugins
/// в папке игры), с переключателем вкл/выкл для каждого.
///
/// Доступно только для того, что реально лежит на этом компьютере — список серверов в лаунчере это
/// просто адреса (host:port, см. ServerEntry), у внешнего/сетевого сервера файлов здесь нет. Поэтому
/// серверные моды смотрим по локальному SPT.Server.exe (ServerManager.FindExe), а клиентские — по
/// папке игры (Settings.ResolveGameDir), а не по выбранному в списке серверу.
///
/// Включение/выключение — обычный для этой экосистемы приём без правки кода мода:
/// - серверный мод (папка) переносится между user/mods и соседней user/mods.disabled
///   (сервер при старте сканирует только user/mods);
/// - клиентский мод (dll) переименовывается Plugin.dll «in/out» .disabled
///   (BepInEx грузит только файлы с расширением .dll).
/// </summary>
/// <remarks>EN: The "Mods" sub-tab under "Servers" (see ServersPage): a list of server mods
/// (folders with package.json in user/mods for SPT.Server.exe) and client mods (*.dll in BepInEx/plugins
/// in the game folder), with an on/off toggle for each.
///
/// Only available for what is actually present on this machine — the server list in the launcher is
/// just addresses (host:port, see ServerEntry); an external/network server has no files accessible here.
/// That's why server mods are checked via the local SPT.Server.exe (ServerManager.FindExe), while client
/// mods are checked via the game folder (Settings.ResolveGameDir), not via the selected server entry.
///
/// Toggling on/off is the usual trick for this ecosystem that doesn't touch the mod's code:
/// - a server mod (folder) is moved between user/mods and the sibling user/mods.disabled
///   (the server only scans user/mods on startup);
/// - a client mod (dll) gets Plugin.dll renamed "in/out" of .disabled
///   (BepInEx only loads files with the .dll extension).
/// </remarks>
public static class ModsPage
{
    sealed class ModRow
    {
        public string Name = "";
        public string Sub = "";
        public bool Enabled;
        public Action<bool> Toggle = _ => { };

        /// <summary>Необязательная кнопка-шестерёнка у строки мода — свой редактор конфига
        /// (сейчас есть только для NicknameIcon, см. NicknameIconSettingsPage).</summary>
        /// <remarks>EN: Optional gear button next to a mod row — its own config editor
        /// (currently only present for NicknameIcon, see NicknameIconSettingsPage).</remarks>
        public Action? Settings;
    }

    public static Control Build(MainWindow w)
    {
        var host = new ContentControl();
        void Refresh() => host.Content = new StackPanel
        {
            Spacing = 20,
            Children = { BuildServerSection(Refresh, w), BuildClientSection(Refresh, w) },
        };
        Refresh();
        return new ScrollViewer { Content = new Border { Padding = new Thickness(24, 0, 24, 24), Child = host } };
    }

    // ---------- серверные моды (user/mods у SPT.Server.exe) ----------
    // EN: ---------- server mods (user/mods for SPT.Server.exe) ----------

    static Control BuildServerSection(Action refresh, MainWindow w)
    {
        var s = AppState.I.S;
        var exe = ServerManager.FindExe(s);
        if (exe == null)
            return Section(Loc.T("modsServerTitle"), Ui.Txt(Loc.T("errServerNotFound"), 13, Ui.Muted, wrap: true));

        var serverDir = Path.GetDirectoryName(exe)!;
        var modsDir = Path.Combine(serverDir, "user", "mods");
        var disabledDir = Path.Combine(serverDir, "user", "mods.disabled");

        var rows = new List<ModRow>();
        void Scan(string dir, bool enabled)
        {
            if (!Directory.Exists(dir)) return;
            foreach (var d in Directory.GetDirectories(dir).OrderBy(x => x))
            {
                var (name, sub) = ReadServerModInfo(d);
                var dirCopy = d;
                rows.Add(new ModRow
                {
                    Name = name,
                    Sub = sub,
                    Enabled = enabled,
                    Toggle = v =>
                    {
                        try
                        {
                            var targetBase = v ? modsDir : disabledDir;
                            Directory.CreateDirectory(targetBase);
                            var dest = Path.Combine(targetBase, Path.GetFileName(dirCopy));
                            if (!string.Equals(dest, dirCopy, StringComparison.OrdinalIgnoreCase))
                            {
                                if (Directory.Exists(dest)) { w.Toast(Loc.T("modsNameConflict"), true); refresh(); return; }
                                Directory.Move(dirCopy, dest);
                            }
                            w.Toast(Loc.T("setSaved"));
                        }
                        catch (Exception ex) { Log.Error("toggle server mod", ex); w.Toast(ex.Message, true); }
                        refresh();
                    },
                });
            }
        }
        Scan(modsDir, true);
        Scan(disabledDir, false);

        if (rows.Count == 0)
            return Section(Loc.T("modsServerTitle"), Ui.Txt(serverDir, 12, Ui.Muted, mono: true, wrap: true), Ui.Txt(Loc.T("modsEmpty"), 13, Ui.Muted));

        var items = new List<Control> { Ui.Txt(serverDir, 12, Ui.Muted, mono: true, wrap: true) };
        items.AddRange(rows.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Select(Row));
        return Section(Loc.T("modsServerTitle"), items.ToArray());
    }

    static (string name, string sub) ReadServerModInfo(string dir)
    {
        var name = Path.GetFileName(dir);
        var sub = "";
        try
        {
            var pkg = Path.Combine(dir, "package.json");
            if (File.Exists(pkg))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(pkg));
                var root = doc.RootElement;
                if (root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(n.GetString()))
                    name = n.GetString()!;
                string? ver = root.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                string? author = root.TryGetProperty("author", out var a) && a.ValueKind == JsonValueKind.String ? a.GetString() : null;
                sub = string.Join("   ", new[] { ver != null ? "v" + ver : null, author }.Where(x => !string.IsNullOrWhiteSpace(x)));
            }
        }
        catch { /* битый/отсутствующий package.json — просто покажем имя папки */ }
        /* EN: broken/missing package.json — just show the folder name */
        return (name, sub);
    }

    // ---------- клиентские моды (BepInEx/plugins в папке игры) ----------
    // EN: ---------- client mods (BepInEx/plugins in the game folder) ----------

    static Control BuildClientSection(Action refresh, MainWindow w)
    {
        var s = AppState.I.S;
        var gameDir = s.ResolveGameDir();
        var pluginsDir = Path.Combine(gameDir, "BepInEx", "plugins");
        if (!Directory.Exists(pluginsDir))
            return Section(Loc.T("modsClientTitle"), Ui.Txt(Loc.T("modsNoPlugins"), 13, Ui.Muted, wrap: true));

        var rows = new List<ModRow>();
        foreach (var f in Directory.GetFiles(pluginsDir, "*.dll*", SearchOption.AllDirectories).OrderBy(x => x))
        {
            var enabled = f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
            var disabled = f.EndsWith(".dll.disabled", StringComparison.OrdinalIgnoreCase);
            if (!enabled && !disabled) continue;
            var name = Path.GetFileNameWithoutExtension(enabled ? f : f[..^".disabled".Length]);
            var sub = Path.GetRelativePath(pluginsDir, f);
            var fileCopy = f;
            rows.Add(new ModRow
            {
                // BossSense переименован в "BD-Scourge sound detected" только для отображения —
                // сам файл/папка/GUID остались прежними (BossSense.dll), чтобы не ломать уже
                // собранное на ПК и не терять существующий .cfg.
                // EN: BossSense is renamed to "BD-Scourge sound detected" for display only — the
                // actual file/folder/GUID stay the same (BossSense.dll), so nothing already built
                // on the PC breaks and the existing .cfg isn't lost.
                Name = string.Equals(name, "BossSense", StringComparison.OrdinalIgnoreCase) ? "BD-Scourge sound detected" : name,
                Sub = sub,
                Enabled = enabled,
                Toggle = v =>
                {
                    try
                    {
                        var isDisabledNow = fileCopy.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
                        var dest = v
                            ? (isDisabledNow ? fileCopy[..^".disabled".Length] : fileCopy)
                            : (isDisabledNow ? fileCopy : fileCopy + ".disabled");
                        if (!string.Equals(dest, fileCopy, StringComparison.OrdinalIgnoreCase))
                        {
                            if (File.Exists(dest)) { w.Toast(Loc.T("modsNameConflict"), true); refresh(); return; }
                            File.Move(fileCopy, dest);
                        }
                        w.Toast(Loc.T("setSaved"));
                    }
                    catch (Exception ex) { Log.Error("toggle client mod", ex); w.Toast(ex.Message, true); }
                    refresh();
                },
                // Моды со своим редактором конфига прямо в лаунчере — остальные просто не
                // получают шестерёнку (Settings остаётся null).
                // EN: Mods with their own config editor right in the launcher — other mods
                // simply don't get a gear button (Settings stays null).
                Settings = string.Equals(name, "NicknameIcon", StringComparison.OrdinalIgnoreCase)
                    ? () => w.ShowNicknameIconSettings(gameDir, () => w.ShowServers())
                    : string.Equals(name, "BossSense", StringComparison.OrdinalIgnoreCase)
                        ? () => w.ShowBossSenseSettings(gameDir, () => w.ShowServers())
                        : null,
            });
        }

        if (rows.Count == 0)
            return Section(Loc.T("modsClientTitle"), Ui.Txt(pluginsDir, 12, Ui.Muted, mono: true, wrap: true), Ui.Txt(Loc.T("modsEmpty"), 13, Ui.Muted));

        var items = new List<Control> { Ui.Txt(pluginsDir, 12, Ui.Muted, mono: true, wrap: true) };
        items.AddRange(rows.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Select(Row));
        return Section(Loc.T("modsClientTitle"), items.ToArray());
    }

    // ---------- общие мелочи ----------
    // EN: ---------- shared helpers ----------

    static Control Row(ModRow m)
    {
        var sw = new ToggleSwitch { IsChecked = m.Enabled, OnContent = "", OffContent = "" };
        sw.IsCheckedChanged += (_, _) => m.Toggle(sw.IsChecked == true);
        var texts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(Ui.Txt(m.Name, 14, wrap: true));
        if (!string.IsNullOrEmpty(m.Sub)) texts.Children.Add(Ui.Txt(m.Sub, 12, Ui.Muted, mono: true, wrap: true));

        var right = Ui.Row(10, sw);
        var openSettings = m.Settings;
        if (openSettings != null)
        {
            var gearBtn = new Button
            {
                Content = Icons.Gear(Ui.Muted),
                Background = Avalonia.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4),
                Cursor = new Cursor(StandardCursorType.Hand),
                VerticalAlignment = VerticalAlignment.Center,
            };
            gearBtn.Click += (_, _) => openSettings();
            right.Children.Insert(0, gearBtn);
        }

        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 4) };
        g.Children.Add(texts);
        Grid.SetColumn(right, 1);
        g.Children.Add(right);
        return g;
    }

    static Control Section(string title, params Control[] items)
    {
        var p = new StackPanel { Spacing = 10 };
        p.Children.Add(Ui.Txt(title.ToUpperInvariant(), 13, Ui.Accent, bold: true));
        foreach (var i in items) p.Children.Add(i);
        return Ui.Card(p);
    }
}
