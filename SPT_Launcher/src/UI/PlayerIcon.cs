using Avalonia.Media.Imaging;

namespace SptLauncher;

/// <summary>Аватар игрока: последняя по номеру картинка из SPT_Runtime\user\sptappdata\live\PlayerIcons.</summary>
/// <remarks>EN: Player avatar: the image with the highest number from SPT_Runtime\user\sptappdata\live\PlayerIcons.</remarks>
public static class PlayerIcon
{
    static readonly string[] Exts = { ".png", ".jpg", ".jpeg", ".webp", ".bmp" };
    static string? _cachePath;
    static DateTime _cacheStamp;
    static Bitmap? _cacheBmp;

    /// <summary>Ищет папку PlayerIcons рядом с лаунчером, сервером и игрой.</summary>
    /// <remarks>EN: Looks for the PlayerIcons folder next to the launcher, the server, and the game.</remarks>
    public static string? FindDir(Settings s)
    {
        var roots = new List<string>();
        var exe = ServerManager.FindExe(s);
        if (exe != null) roots.Add(Path.GetDirectoryName(exe)!);

        var b = Settings.Dir.TrimEnd(Path.DirectorySeparatorChar);
        roots.Add(b);
        roots.Add(Path.Combine(b, "SPT_Runtime"));
        var parent = Directory.GetParent(b)?.FullName;
        if (parent != null) { roots.Add(parent); roots.Add(Path.Combine(parent, "SPT_Runtime")); }
        var game = s.ResolveGameDir();
        roots.Add(game);
        roots.Add(Path.Combine(game, "SPT_Runtime"));

        foreach (var r in roots)
        {
            var d = Path.Combine(r, "user", "sptappdata", "live", "PlayerIcons");
            if (Directory.Exists(d)) return d;
        }
        return null;
    }

    /// <summary>Файл с наибольшим числом в имени (108.png → 109.png); если чисел нет — самый новый по дате.</summary>
    /// <remarks>EN: The file with the highest number in its name (108.png → 109.png); if there are no numbers, the most recently modified one.</remarks>
    public static string? FindLatest(string dir)
    {
        try
        {
            var files = Directory.EnumerateFiles(dir)
                .Where(f => Exts.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .ToList();
            if (files.Count == 0) return null;

            var numbered = files
                .Select(f => (File: f, Ok: long.TryParse(Path.GetFileNameWithoutExtension(f), out var n), N: n))
                .Where(x => x.Ok)
                .OrderByDescending(x => x.N)
                .ToList();
            if (numbered.Count > 0) return numbered[0].File;
            return files.OrderByDescending(File.GetLastWriteTimeUtc).First();
        }
        catch (Exception ex) { Log.Error("PlayerIcon scan", ex); return null; }
    }

    /// <summary>Картинка для аватара или null, если папки/файлов нет. Файл читается целиком — он не блокируется.</summary>
    /// <remarks>EN: The avatar image, or null if the folder/files don't exist. The file is read in full — it isn't kept locked.</remarks>
    public static Bitmap? GetLatest(Settings s)
    {
        var dir = FindDir(s);
        var file = dir == null ? null : FindLatest(dir);
        if (file == null) return null;
        try
        {
            var stamp = File.GetLastWriteTimeUtc(file);
            if (_cacheBmp != null && _cachePath == file && _cacheStamp == stamp) return _cacheBmp;
            using var ms = new MemoryStream(File.ReadAllBytes(file));
            _cacheBmp = new Bitmap(ms);
            _cachePath = file; _cacheStamp = stamp;
            Log.Info("PlayerIcon: " + file);
            return _cacheBmp;
        }
        catch (Exception ex) { Log.Error("PlayerIcon load", ex); return null; }
    }
}
