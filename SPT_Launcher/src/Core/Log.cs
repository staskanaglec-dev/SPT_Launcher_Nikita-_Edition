namespace SptLauncher;

public static class Log
{
    public static bool Debug;
    static readonly object L = new();
    static string P => Path.Combine(Settings.Dir, "SPT_Launcher-error.log");

    public static void Info(string m) { if (Debug) Write("INFO", m); }
    public static void Note(string m) => Write("NOTE", m);
    public static void Error(string m, Exception? ex = null) => Write("ERROR", ex == null ? m : $"{m}: {ex}");

    static void Write(string lvl, string m)
    {
        try { lock (L) File.AppendAllText(P, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{lvl}] {m}{Environment.NewLine}"); } catch { }
    }
}
