using System.Diagnostics;

namespace SptLauncher;

/// <summary>Проверки перед стартом, запуск игры, очистка кэша и диагностика.</summary>
/// <remarks>EN: Pre-launch checks, starting the game, cache cleanup and diagnostics.</remarks>
public static class GameService
{
    const string GameExe = "EscapeFromTarkov.exe";

    // ---------- запуск ----------
    // EN: ---------- launch ----------
    /// <summary>Ищет клиентский мод: сначала по пути выбранной сборки, затем по известным именам обеих сборок.</summary>
    /// <remarks>EN: Looks for the client mod: first by the selected build's path, then by the known names of both builds.</remarks>
    static string? FindCore(string gameDir, SptFlavor flavor)
    {
        var exact = Path.Combine(gameDir, flavor.CoreRelativePath);
        if (File.Exists(exact)) return exact;

        var plugins = Path.Combine(gameDir, "BepInEx", "plugins");
        if (!Directory.Exists(plugins)) return null;
        var names = SptFlavor.All.Select(f => f.CoreDll).ToArray();
        try
        {
            return Directory.EnumerateFiles(plugins, "*.dll", SearchOption.AllDirectories)
                .FirstOrDefault(f => names.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase));
        }
        catch { return null; }
    }

    /// <summary>Возвращает ошибку (и тогда процесса нет) либо процесс и необязательное предупреждение.</summary>
    /// <remarks>EN: Returns an error (and then there's no process) or a process and an optional warning.</remarks>
    public static (string? Error, Process? Proc, string? Warning) Start(Settings s, ServerEntry server, string sessionToken, string serverVersion)
    {
        var dir = s.ResolveGameDir();
        var exe = Path.Combine(dir, GameExe);
        if (!File.Exists(exe)) return (Loc.T("errGameExe", GameExe) + "\n" + dir, null, null);

        var core = FindCore(dir, s.Flavor);
        if (core == null) return (Loc.T("errNoCore", Path.Combine(dir, s.Flavor.CoreRelativePath)), null, null);

        // несовпадение версий не блокирует запуск: у форков схема версий может отличаться
        // EN: a version mismatch doesn't block launch: forks may have a different versioning scheme
        string? warning = null;
        var clientVer = FileVersion(core);
        if (!VersionsCompatible(serverVersion, clientVer)) warning = Loc.T("errVersion", serverVersion, clientVer);

        if (s.ClearCacheOnLaunch) CleanTemp(out _);

        var args = $"-force-gfx-jobs native -token={sessionToken} " +
                   $"-config={{'BackendUrl':'{server.BaseUrl}','Version':'live','MatchingVersion':'live'}}";
        Log.Info($"Launch: {exe} {args}");
        try
        {
            var p = Process.Start(new ProcessStartInfo(exe, args) { WorkingDirectory = dir, UseShellExecute = false });
            return p == null ? (Loc.T("errStartGame", "?"), null, null) : (null, p, warning);
        }
        catch (Exception ex)
        {
            Log.Error("Start game", ex);
            return (Loc.T("errStartGame", ex.Message), null, null);
        }
    }

    /// <summary>Версия установленной игры из EscapeFromTarkov.exe или null, если игры нет.</summary>
    /// <remarks>EN: The version of the installed game from EscapeFromTarkov.exe, or null if the game isn't installed.</remarks>
    public static string? GetGameVersion(Settings s)
    {
        var exe = Path.Combine(s.ResolveGameDir(), GameExe);
        if (!File.Exists(exe)) return null;
        var v = FileVersion(exe);
        return string.IsNullOrWhiteSpace(v) ? null : v;
    }

    static string FileVersion(string path)
    {
        try { var v = FileVersionInfo.GetVersionInfo(path); return v.ProductVersion ?? v.FileVersion ?? ""; }
        catch { return ""; }
    }

    /// <summary>Сравниваем major.minor.patch; если одну из версий не разобрать — не блокируем запуск.</summary>
    /// <remarks>EN: Compares major.minor.patch; if one of the versions can't be parsed — we don't block launch.</remarks>
    static bool VersionsCompatible(string server, string client)
    {
        if (!Parse(server, out var a) || !Parse(client, out var b)) return true;
        return a.Major == b.Major && a.Minor == b.Minor && a.Build == b.Build;
    }

    static bool Parse(string s, out Version v)
    {
        v = new Version();
        var m = System.Text.RegularExpressions.Regex.Match(s ?? "", @"\d+\.\d+\.\d+");
        return m.Success && Version.TryParse(m.Value, out v!);
    }

    // ---------- диагностика ----------
    // EN: ---------- diagnostics ----------
    static string Docs => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    static string SptSettings(Settings s) => Path.Combine(s.ResolveGameDir(), "user", "sptsettings");
    /// <summary>Папка с JSON-файлами настроек самой игры (Graphics/Sound/PostFx/Game/Control.ini —
    /// несмотря на расширение, внутри обычный JSON), которые игра сама пишет при сохранении в своём
    /// меню настроек. Публичный алиас той же папки, что и приватный SptSettings выше — см. GameSettingsPage.</summary>
    /// <remarks>EN: Folder with the game's own settings JSON files (Graphics/Sound/PostFx/Game/Control.ini —
    /// despite the extension, plain JSON inside), which the game writes itself when saving in its own
    /// settings menu. A public alias for the same folder as the private SptSettings above — see GameSettingsPage.</remarks>
    public static string GameSettingsDir(Settings s) => SptSettings(s);

    public static bool LoadLiveSettings(Settings s, out string error)
    {
        try
        {
            var src = Path.Combine(Docs, "Escape from Tarkov", "Settings");
            if (!Directory.Exists(src)) { error = src; return false; }
            var dst = SptSettings(s);
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            error = ""; return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    public static bool ClearGameSettings(Settings s, out string error)
    {
        try
        {
            var d = SptSettings(s);
            if (Directory.Exists(d)) foreach (var f in Directory.GetFiles(d)) File.Delete(f);
            error = ""; return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    public static bool CleanTemp(out string error)
    {
        try
        {
            var t = Path.Combine(Path.GetTempPath(), "Battlestate Games");
            if (Directory.Exists(t)) Directory.Delete(t, true);
            error = ""; return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    /// <summary>Собирает хвосты логов игры, сервера и лаунчера в один текст.</summary>
    /// <remarks>EN: Collects the tails of the game, server and launcher logs into one text.</remarks>
    public static (string Text, int Count) CollectLogs(Settings s)
    {
        var dir = s.ResolveGameDir();
        var files = new List<string>
        {
            Path.Combine(dir, "BepInEx", "LogOutput.log"),
            ServerManager.LogPath,
            Path.Combine(Settings.Dir, "SPT_Launcher-error.log"),
        };
        var sb = new System.Text.StringBuilder();
        var n = 0;
        foreach (var f in files.Where(File.Exists))
        {
            n++;
            sb.AppendLine($"===== {f} =====");
            try
            {
                using var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var r = new StreamReader(fs);
                var lines = r.ReadToEnd().Split('\n');
                foreach (var l in lines.Skip(Math.Max(0, lines.Length - 400))) sb.AppendLine(l.TrimEnd('\r'));
            }
            catch (Exception ex) { sb.AppendLine("(" + ex.Message + ")"); }
        }
        return (sb.ToString(), n);
    }

    public static void OpenUrl(string url)
    {
        // как и в оригинале: наружу открываем только http/https
        // EN: same as in the original: we only open http/https externally
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != "http" && u.Scheme != "https")) return;
        try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Error("Open url", ex); }
    }
}
