using System.Globalization;

namespace SptLauncher;

/// <summary>Минимальный читатель/писатель .cfg-файлов BepInEx (формат вида [Секция] + "Ключ = Значение",
/// с "## комментариями" и "# Setting type: ..." строками вокруг). Не переписывает файл целиком —
/// находит нужную строку "Ключ = ..." внутри нужной секции и меняет в ней только значение после "=",
/// остальное (комментарии, порядок, остальные секции) остаётся как сгенерировал сам BepInEx.</summary>
/// <remarks>EN: Minimal reader/writer for BepInEx .cfg files (format like [Section] + "Key = Value",
/// with "## comments" and "# Setting type: ..." lines around them). Does not rewrite the whole file —
/// finds the needed "Key = ..." line inside the needed section and changes only the value after "=" in it,
/// everything else (comments, order, other sections) stays as BepInEx itself generated it.</remarks>
public static class BepInExConfig
{
    /// <summary>Секция → (Ключ → Значение), как есть, без преобразования типов.</summary>
    /// <remarks>EN: Section → (Key → Value), as-is, with no type conversion.</remarks>
    public static Dictionary<string, Dictionary<string, string>> Parse(string path)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return result;

        var section = "";
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;

            if (line.StartsWith("[") && line.EndsWith("]"))
            {
                section = line[1..^1];
                continue;
            }

            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim();

            if (!result.TryGetValue(section, out var dict))
            {
                dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                result[section] = dict;
            }
            dict[key] = value;
        }
        return result;
    }

    public static string GetString(Dictionary<string, Dictionary<string, string>> cfg, string section, string key, string def)
        => cfg.TryGetValue(section, out var d) && d.TryGetValue(key, out var v) ? v : def;

    public static float GetFloat(Dictionary<string, Dictionary<string, string>> cfg, string section, string key, float def)
        => float.TryParse(GetString(cfg, section, key, def.ToString(CultureInfo.InvariantCulture)),
            NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : def;

    public static bool GetBool(Dictionary<string, Dictionary<string, string>> cfg, string section, string key, bool def)
        => bool.TryParse(GetString(cfg, section, key, def.ToString()), out var b) ? b : def;

    /// <summary>Меняет значение одной строки "Ключ = ..." внутри секции, остальной файл не трогает.
    /// Если ключ/секция не найдены — молча ничего не делает (на случай расхождения версии мода).</summary>
    /// <remarks>EN: Changes the value of one "Key = ..." line inside a section, leaves the rest of the file untouched.
    /// If the key/section is not found — silently does nothing (in case of a mod version mismatch).</remarks>
    public static void SetValue(string path, string section, string key, string value)
    {
        if (!File.Exists(path)) return;
        var lines = File.ReadAllLines(path);

        var curSection = "";
        for (var i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
            {
                curSection = trimmed[1..^1];
                continue;
            }
            if (!string.Equals(curSection, section, StringComparison.OrdinalIgnoreCase)) continue;

            var eq = trimmed.IndexOf('=');
            if (eq <= 0) continue;
            var key2 = trimmed[..eq].Trim();
            if (!string.Equals(key2, key, StringComparison.OrdinalIgnoreCase)) continue;

            var idxEq = lines[i].IndexOf('=');
            lines[i] = lines[i][..(idxEq + 1)] + " " + value;
            File.WriteAllLines(path, lines);
            return;
        }
    }

    public static void SetFloat(string path, string section, string key, float value)
        => SetValue(path, section, key, value.ToString("0.###", CultureInfo.InvariantCulture));

    public static void SetBool(string path, string section, string key, bool value)
        => SetValue(path, section, key, value ? "true" : "false");
}
