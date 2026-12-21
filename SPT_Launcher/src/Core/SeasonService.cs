using System.Text.Json;
using System.Text.Json.Nodes;

namespace SptLauncher;

/// <summary>
/// Принудительная смена времени года на SPT-сервере — без мода GiveUI и без чат-команд
/// "itsonlysnowalan"/"givemesunshine". Эти команды (их же использует GiveUI) были разобраны
/// декомпиляцией SPTarkov.Server.Core.dll: они на лету меняют поле WeatherConfig.OverrideSeason
/// в памяти сервера, которое GetActiveWeatherSeason() честно подставляет в погоду любого рейда —
/// само по себе это рабочий код. Но так как это значение лежит только в оперативной памяти и
/// сервер читает configs/weather.json ровно один раз при старте, изменение живёт лишь до
/// перезапуска сервера, а часть вещей (внешний вид ботов, сезонный товар у торговцев), которые
/// применяются один раз при старте через PostDbLoadService, при живой чат-команде вообще не
/// пересчитываются — отсюда и жалобы "ни у кого не работает": эффект либо не виден (нужен новый
/// рейд), либо пропадает после первого же перезапуска сервера, либо никогда не касается ботов/
/// торговцев.
///
/// Мы вместо этого правим сам файл configs/weather.json (ключ overrideSeason) — тот самый, который
/// сервер читает при старте в тот же WeatherConfig. Это переживает перезапуск и подхватывается
/// ПОЛНОСТЬЮ (включая внешний вид ботов и торговцев), но только при следующем запуске сервера —
/// поэтому после смены сезона нужно перезапустить сервер (кнопка рядом в настройках это делает).
/// <remarks>
/// EN: Forces a season change on the SPT server — without the GiveUI mod and without the chat commands
/// "itsonlysnowalan"/"givemesunshine". These commands (which GiveUI itself uses) were figured out by
/// decompiling SPTarkov.Server.Core.dll: they change the WeatherConfig.OverrideSeason field on the fly
/// in the server's memory, which GetActiveWeatherSeason() honestly plugs into the weather of any raid —
/// on its own that's working code. But since this value only lives in RAM and
/// the server reads configs/weather.json exactly once at startup, the change only lasts until the
/// server restarts, and part of the things (bot appearance, seasonal trader goods), which are
/// applied once at startup via PostDbLoadService, aren't recalculated at all by a live chat command —
/// hence the complaints of "it doesn't work for anyone": the effect is either not visible (a new
/// raid is needed), or disappears after the very first server restart, or never touches bots/
/// traders at all.
///
/// Instead, we edit the configs/weather.json file itself (the overrideSeason key) — the very same one that
/// the server reads at startup into that same WeatherConfig. This survives a restart and is picked up
/// COMPLETELY (including bot and trader appearance), but only on the next server launch —
/// so after changing the season you need to restart the server (the button next to it in settings does this).
/// </remarks>
public static class SeasonService
{
    /// <summary>SeasonType сервера (SPTarkov.Server.Core.Models.Enums) — значения подтверждены
    /// декомпиляцией (ForceSnowMessageHandler=2, ForceSummerMessageHandler=0) и самим файлом
    /// weather.json → seasonDates (так же пронумерованы остальные).</summary>
    /// <remarks>EN: The server's SeasonType (SPTarkov.Server.Core.Models.Enums) — values confirmed
    /// by decompilation (ForceSnowMessageHandler=2, ForceSummerMessageHandler=0) and by the
    /// weather.json → seasonDates file itself (the rest are numbered the same way).</remarks>
    public static readonly (int Value, string Key)[] Seasons =
    {
        (0, "seasonSummer"),
        (1, "seasonAutumn"),
        (2, "seasonWinter"),
        (3, "seasonSpring"),
        (5, "seasonSpringEarly"),
        (4, "seasonStorm"),
    };

    public static string? WeatherJsonPath(Settings s)
    {
        var exe = ServerManager.FindExe(s);
        if (exe == null) return null;
        var dir = Path.GetDirectoryName(exe);
        if (dir == null) return null;
        var p = Path.Combine(dir, "SPT_Data", "configs", "weather.json");
        return File.Exists(p) ? p : null;
    }

    /// <summary>Текущее принудительное значение (null — автоматически по дате) или null при ошибке/отсутствии файла.</summary>
    /// <remarks>EN: The current forced value (null — automatic by date) or null on error/missing file.</remarks>
    public static bool TryGetCurrent(Settings s, out int? season, out string error)
    {
        season = null;
        error = "";
        var path = WeatherJsonPath(s);
        if (path == null) { error = Loc.T("seasonFileNotFound"); return false; }
        try
        {
            var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            if (root == null) { error = Loc.T("seasonFileBad"); return false; }
            if (root.TryGetPropertyValue("overrideSeason", out var v) && v != null)
                season = v.GetValue<int>();
            return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    /// <summary>Пишет overrideSeason (null = снять принудительный сезон, вернуться к автоопределению по дате).
    /// Трогает только этот один ключ — остальной файл (сезоны по датам, настройки ускорения и т.д.) не меняется.</summary>
    /// <remarks>EN: Writes overrideSeason (null = clear the forced season, return to automatic date-based detection).
    /// Touches only this one key — the rest of the file (seasons by date, acceleration settings, etc.) is unchanged.</remarks>
    public static bool SetOverride(Settings s, int? season, out string error)
    {
        error = "";
        var path = WeatherJsonPath(s);
        if (path == null) { error = Loc.T("seasonFileNotFound"); return false; }
        try
        {
            var text = File.ReadAllText(path);
            var root = JsonNode.Parse(text) as JsonObject;
            if (root == null) { error = Loc.T("seasonFileBad"); return false; }
            root["overrideSeason"] = season.HasValue ? JsonValue.Create(season.Value) : null;
            File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }
}
