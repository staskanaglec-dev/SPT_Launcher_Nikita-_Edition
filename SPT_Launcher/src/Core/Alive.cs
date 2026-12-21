namespace SptLauncher;

/// <summary>
/// «Чёрный ящик»: фоновый таймер раз в 3 с пишет в файл время жизни процесса и последний отклик окна.
/// На следующем запуске из него видно, когда именно и в каком состоянии процесс перестал жить.
/// </summary>
/// <remarks>EN: "Black box": a background timer every 3 seconds writes the process lifetime and the window's last response to a file.
/// On the next launch, it shows exactly when and in what state the process stopped living.</remarks>
public static class Alive
{
    static string FilePath => Path.Combine(Settings.Dir, "SPT_Launcher-alive.txt");
    static Timer? _timer;
    static long _uiStampTicks = DateTime.Now.Ticks;
    static volatile string _windowState = "start";

    /// <summary>Вызывается из UI-потока каждую секунду: «окно отзывается» + его состояние.</summary>
    /// <remarks>EN: Called from the UI thread every second: "window is responding" + its state.</remarks>
    public static void UiBeat(string windowState)
    {
        Interlocked.Exchange(ref _uiStampTicks, DateTime.Now.Ticks);
        _windowState = windowState;
    }

    /// <summary>Если прошлый сеанс оставил запись — переносим её в лог.</summary>
    /// <remarks>EN: If the previous session left a record — carry it over into the log.</remarks>
    public static void ReportPrevious()
    {
        try
        {
            if (File.Exists(FilePath)) Log.Note("Последняя запись «чёрного ящика» прошлого сеанса: " + File.ReadAllText(FilePath).Trim());
        }
        catch { }
    }

    public static void Start()
    {
        _timer = new Timer(_ => Write(), null, TimeSpan.Zero, TimeSpan.FromSeconds(3));
    }

    static void Write()
    {
        try
        {
            var ui = new DateTime(Interlocked.Read(ref _uiStampTicks));
            File.WriteAllText(FilePath, $"процесс жив: {DateTime.Now:yyyy-MM-dd HH:mm:ss}; UI отозвался: {ui:HH:mm:ss}; окно: {_windowState}");
        }
        catch { }
    }

    /// <summary>Штатный выход — запись больше не нужна.</summary>
    /// <remarks>EN: Normal exit — the record is no longer needed.</remarks>
    public static void Stop()
    {
        try { _timer?.Dispose(); File.Delete(FilePath); } catch { }
    }
}
