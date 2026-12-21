using System.Reflection;

namespace SptLauncher;

/// <summary>Чтобы по лаунчеру было видно, какая именно сборка запущена.</summary>
/// <remarks>EN: So the launcher shows which exact build is running.</remarks>
public static class BuildInfo
{
    public static string Text
    {
        get
        {
            try
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "?";
                var exe = Environment.ProcessPath;
                var built = exe != null && File.Exists(exe) ? File.GetLastWriteTime(exe).ToString("yyyy-MM-dd HH:mm") : "?";
                return $"v{v}, файл от {built}";
            }
            catch { return "?"; }
        }
    }
}
