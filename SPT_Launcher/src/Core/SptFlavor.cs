namespace SptLauncher;

/// <summary>Параметры конкретной сборки SPT (взяты из оригинальных лаунчеров: класс Dropfiles).</summary>
public sealed class SptFlavor
{
    public string Key = "", Name = "";
    /// <summary>Файл клиентского мода и папка внутри BepInEx\plugins.</summary>
    public string CoreDll = "", PluginFolder = "";
    /// <summary>SptVersionCompiledFor и SptCommitTag из лаунчера.</summary>
    public string Version = "", CommitTag = "";
    /// <summary>Надпись «Издание» на главном экране по умолчанию.</summary>
    public string EditionLabel = "";

    public string CoreRelativePath => Path.Combine("BepInEx", "plugins", PluginFolder, CoreDll);

    public static readonly SptFlavor Spt = new()
    {
        Key = "spt", Name = "SPT 4.1.7 (40743, 2ef1a5a)",
        CoreDll = "spt-core.dll", PluginFolder = "spt",
        Version = "4.1.7", CommitTag = "2ef1a5a",
        EditionLabel = "SPT-4.1.7-40743-2ef1a5a",
    };

    public static readonly SptFlavor Tushonka = new()
    {
        Key = "tushonka", Name = "SP-Tushonka 5.0.0",
        CoreDll = "SPTushonka.Core.dll", PluginFolder = "sptushonka",
        Version = "5.0.0", CommitTag = "abc123a",
        EditionLabel = "SPT-BLEEDINGEDGEMODS-5.0.0",
    };

    public static readonly SptFlavor[] All = { Spt, Tushonka };

    public static SptFlavor Find(string? key) => All.FirstOrDefault(f => f.Key == key) ?? Spt;
}
