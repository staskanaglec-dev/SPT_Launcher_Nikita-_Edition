using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SptLauncher;

/// <summary>Сохранённое смещение/масштаб одного зарегистрированного элемента интерфейса (Сервисный режим).</summary>
/// <remarks>EN: The saved offset/scale of one registered UI element (Service Mode).</remarks>
public sealed class ElementLayout
{
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
    public double Scale { get; set; } = 1.0;
}

/// <summary>Хранилище Сервисного режима: пароль (хранится как соль+хэш, не текстом), смещения/масштабы
/// элементов, список подменённых файлов (только для отображения — настоящий источник истины — файлы
/// в папке service_mode_overrides, см. AssetOverrides). Отдельный файл от SPT_Launcher.json, чтобы его
/// можно было удалить одним файлом и сбросить Сервисный режим, не трогая обычные настройки.</summary>
/// <remarks>EN: Service Mode storage: password (stored as salt+hash, not plain text), element
/// offsets/scales, the list of replaced files (for display only — the real source of truth is the files
/// in the service_mode_overrides folder, see AssetOverrides). A separate file from SPT_Launcher.json, so it
/// can be deleted as one file to reset Service Mode without touching the regular settings.</remarks>
public sealed class ServiceModeData
{
    public string PasswordHash { get; set; } = "";
    public string PasswordSalt { get; set; } = "";
    public Dictionary<string, ElementLayout> Elements { get; set; } = new();
    public List<string> ReplacedAssets { get; set; } = new();
    /// <summary>Пользовательский порядок разделов списка (например, разделов на странице «Настройки») —
    /// ключ списка (например "settings") → список ключей разделов в нужном порядке. См.
    /// LayoutService.GetSectionOrder/SetSectionOrder.</summary>
    /// <remarks>EN: The user's custom order for a list of sections (e.g. the sections on the Settings
    /// page) — list key (e.g. "settings") → the list of section keys in the wanted order. See
    /// LayoutService.GetSectionOrder/SetSectionOrder.</remarks>
    public Dictionary<string, List<string>> SectionOrders { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore] public bool HasPassword => !string.IsNullOrEmpty(PasswordHash);

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    public static string FilePath => Path.Combine(Settings.Dir, "ServiceMode.json");

    public static ServiceModeData Load()
    {
        try { return JsonSerializer.Deserialize<ServiceModeData>(File.ReadAllText(FilePath)) ?? new ServiceModeData(); }
        catch { return new ServiceModeData(); }
    }

    public void Save()
    {
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json)); }
        catch (Exception ex) { Log.Error("Save ServiceMode", ex); }
    }

    public void SetPassword(string plain)
    {
        PasswordSalt = Guid.NewGuid().ToString("N");
        PasswordHash = Hash(plain, PasswordSalt);
        Save();
    }

    public bool CheckPassword(string plain) => HasPassword && Hash(plain, PasswordSalt) == PasswordHash;

    static string Hash(string plain, string salt)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(salt + ":" + plain));
        return Convert.ToHexString(bytes);
    }
}
