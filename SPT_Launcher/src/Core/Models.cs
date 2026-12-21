using System.Text.Json.Nodes;

namespace SptLauncher;

public sealed class ModPage
{
    public string Name = "";
    public string HomePage = "";
    public string Description = "";
}

public sealed class MiniProfile
{
    public string Username = "";
    public string Nickname = "";
    public string Side = "";
    public int Level;
    public long Exp, PreviousExp, NextExp;
    public int MaxLevel;
    public string ProfileId = "";
    public string Edition = "";
    public string SptVersion = "";
    public bool Invalid;
    public bool HasCharacter => !Invalid && !string.IsNullOrWhiteSpace(Nickname);
    public long Roubles, Euros, Dollars, Gp;
    public JsonObject? StatsOverall, StatsPmc, StatsScav;

    public double XpFraction
    {
        get
        {
            var span = NextExp - PreviousExp;
            if (span <= 0) return Level >= MaxLevel && MaxLevel > 0 ? 1 : 0;
            return Math.Clamp((double)(Exp - PreviousExp) / span, 0, 1);
        }
    }

    // ---------- разбор JSON (регистр ключей не важен) ----------
    // EN: ---------- JSON parsing (key case doesn't matter) ----------
    public static MiniProfile From(JsonNode? n)
    {
        var o = n as JsonObject ?? new JsonObject();
        var p = new MiniProfile
        {
            Username = J.Str(o, "username"),
            Nickname = J.Str(o, "nickname"),
            Side = J.Str(o, "side"),
            // сервер SPT называет поля коротко: currlvl / currexp / prevexp / nextlvl / maxlvl
            // EN: the SPT server uses short field names: currlvl / currexp / prevexp / nextlvl / maxlvl
            Level = (int)J.NumAny(o, "currlvl", "currentLevel", "level"),
            Exp = J.NumAny(o, "currexp", "currentExp", "currentExperience"),
            PreviousExp = J.NumAny(o, "prevexp", "previousExp", "previousExperience"),
            NextExp = J.NumAny(o, "nextlvl", "nextLevelExp", "nextExp"),
            MaxLevel = (int)J.NumAny(o, "maxlvl", "maxLevel"),
            ProfileId = J.Str(o, "profileId"),
            Edition = J.Str(o, "edition"),
            Invalid = J.Bool(o, "invalidOrUnloadableProfile"),
        };
        if (J.Get(o, "sptData") is JsonObject spt) p.SptVersion = J.Str(spt, "version");
        if (J.Get(o, "profileCurrency") is JsonObject c)
        {
            p.Roubles = J.Num(c, "roubles"); p.Euros = J.Num(c, "euros");
            p.Dollars = J.Num(c, "dollars"); p.Gp = J.Num(c, "gp");
        }
        if (J.Get(o, "profileStats") is JsonObject st)
        {
            p.StatsOverall = J.Get(st, "overall") as JsonObject;
            p.StatsPmc = J.Get(st, "pmc") as JsonObject;
            p.StatsScav = J.Get(st, "scav") as JsonObject;
        }
        return p;
    }
}

/// <summary>Небольшие помощники для JsonNode с нечувствительными к регистру ключами.</summary>
/// <remarks>EN: Small helpers for JsonNode with case-insensitive keys.</remarks>
public static class J
{
    public static JsonNode? Get(JsonObject o, string key)
    {
        foreach (var kv in o) if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)) return kv.Value;
        return null;
    }

    public static string Str(JsonObject o, string key)
    {
        try { return Get(o, key)?.ToString() ?? ""; } catch { return ""; }
    }

    public static long Num(JsonObject o, string key)
    {
        var v = Get(o, key);
        if (v is null) return 0;
        try { return (long)Math.Round(v.GetValue<double>()); }
        catch { return long.TryParse(v.ToString(), out var l) ? l : 0; }
    }

    /// <summary>Первое найденное числовое поле из списка возможных имён.</summary>
    /// <remarks>EN: The first numeric field found from a list of possible names.</remarks>
    public static long NumAny(JsonObject o, params string[] keys)
    {
        foreach (var k in keys)
            if (Get(o, k) is not null) return Num(o, k);
        return 0;
    }

    public static bool Bool(JsonObject o, string key)
    {
        var v = Get(o, key);
        if (v is null) return false;
        try { return v.GetValue<bool>(); } catch { return bool.TryParse(v.ToString(), out var b) && b; }
    }

    /// <summary>Если ответ обёрнут как { "response": ... } — достаёт содержимое.</summary>
    /// <remarks>EN: If the response is wrapped as { "response": ... } — extracts the content.</remarks>
    public static JsonNode? Unwrap(JsonNode? n)
    {
        if (n is JsonObject o && Get(o, "response") is { } r) return r;
        return n;
    }
}
