using SPTarkov.Server.Core.Models.Spt.Mod;
using Range = SemanticVersioning.Range;
using Version = SemanticVersioning.Version;

namespace TailorTrader.Server;

/// <summary>
///     Обязательный паспорт мода для сервера SPT. Ровно одна реализация IModMetadata на сборку.
/// </summary>
public sealed class ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.stas.tailortrader";
    public string Name { get; init; } = "TailorTrader";
    public string Author { get; init; } = "Stas";
    public List<string>? Contributors { get; init; }
    public Version Version { get; init; } = new("1.0.0");

    // Подогнать под реальную версию сервера при сборке, если 5.0-BE потребует иначе.
    public Range SptVersion { get; init; } = new(">=5.0.0");

    public bool HasPrepatcher { get; init; } = false;
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, Range>? ModDependencies { get; init; }
    public string? Url { get; init; }
    public string License { get; init; } = "MIT";
}
