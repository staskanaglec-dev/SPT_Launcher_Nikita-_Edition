using Avalonia;

namespace SptLauncher;

public static class Program
{
    static string RunningMarker => Path.Combine(Settings.Dir, "SPT_Launcher.running");

    [STAThread]
    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error("Fatal", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { Log.Error("Unobserved task", e.Exception); e.SetObserved(); };

        using var single = new SingleInstance();
        if (!single.IsFirst) { single.SignalFirst(); return; }
        App.Single = single;

        // если прошлый сеанс не удалил маркер — он завершился аварийно (вылет нативного кода, убит процесс и т.п.)
        // EN: if the previous session didn't remove the marker, it ended abnormally (native crash, process killed, etc.)
        try
        {
            if (File.Exists(RunningMarker))
            {
                Log.Note("Предыдущий сеанс завершился без штатного выхода (падение, завершение процесса извне или процесс был убит).");
                Alive.ReportPrevious();
            }
            File.WriteAllText(RunningMarker, DateTime.Now.ToString("O"));
        }
        catch { }

        Log.Note($"Запуск: {BuildInfo.Text}; {Environment.OSVersion}; отрисовка={Settings.Load().Renderer}");
        Alive.Start();
        try { BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
        catch (Exception ex) { Log.Error("Startup", ex); throw; }
        finally { Alive.Stop(); try { File.Delete(RunningMarker); } catch { } Log.Note("Штатный выход."); }
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var b = AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
        if (OperatingSystem.IsWindows())
        {
            // самый старый и совместимый способ вывода окна (без DirectComposition) — с ним окно не «моргает» и не пропадает
            // EN: the oldest and most compatible way to present the window (without DirectComposition) — with it, the window doesn't "flicker" or disappear
            var opts = new Win32PlatformOptions { CompositionMode = new[] { Win32CompositionMode.RedirectionSurface } };
            if (Settings.Load().Renderer != "gpu") opts.RenderingMode = new[] { Win32RenderingMode.Software };
            b = b.With(opts);
        }
        return b;
    }
}
