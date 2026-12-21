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
public static class SeasonService
{
    /// <summary>SeasonType сервера (SPTarkov.Server.Core.Models.Enums) — значения подтверждены
    /// декомпиляцией (ForceSnowMessageHandler=2, ForceSummerMessageHandler=0) и самим файлом
    /// weather.json → seasonDates (так же пронумерованы остальные).</summary>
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
