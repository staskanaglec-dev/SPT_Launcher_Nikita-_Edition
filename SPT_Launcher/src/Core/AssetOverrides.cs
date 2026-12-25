namespace SptLauncher;

/// <summary>Сервисный режим: подмена вшитых в exe (embedded resource) картинок/звуков файлами с диска —
/// подменить сам вшитый в сборку ресурс на лету нельзя, поэтому рядом с лаунчером заводится отдельная
/// папка, и файл в ней с ТЕМ ЖЕ именем, что у встроенного ресурса (например "logo.png"), имеет приоритет
/// над ним при каждом чтении (см. правки в Assets.Load/Sfx.Load). Удаление файла из этой папки возвращает
/// оригинал — сами встроенные ресурсы никогда не трогаются и не перезаписываются.</summary>
/// <remarks>EN: Service Mode: overriding images/sounds embedded in the exe (embedded resources) with files
/// from disk — the assembly-embedded resource itself can't be swapped at runtime, so a separate folder is
/// kept next to the launcher, and a file in it under the SAME name as the embedded resource (e.g.
/// "logo.png") takes priority over it on every read (see the changes in Assets.Load/Sfx.Load). Deleting the
/// file from this folder restores the original — the embedded resources themselves are never touched or
/// overwritten.</remarks>
public static class AssetOverrides
{
    public static string Dir => Path.Combine(Settings.Dir, "service_mode_overrides");
    public static string PathFor(string resourceName) => Path.Combine(Dir, resourceName);
    public static bool Has(string resourceName) => File.Exists(PathFor(resourceName));

    public static Stream? Open(string resourceName)
    {
        try { var p = PathFor(resourceName); return File.Exists(p) ? File.OpenRead(p) : null; }
        catch { return null; }
    }

    public static void Install(string resourceName, string sourceFilePath)
    {
        Directory.CreateDirectory(Dir);
        File.Copy(sourceFilePath, PathFor(resourceName), overwrite: true);
    }

    public static void Remove(string resourceName)
    {
        try { var p = PathFor(resourceName); if (File.Exists(p)) File.Delete(p); } catch { }
    }
}
