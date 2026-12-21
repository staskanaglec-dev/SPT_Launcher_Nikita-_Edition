using System.Diagnostics;

namespace SptLauncher;

/// <summary>Запуск внешней программы (например, редактора профиля) из лаунчера.</summary>
/// <remarks>EN: Launching an external program (e.g. a profile editor) from the launcher.</remarks>
public static class ToolService
{
    public const string ModeButton = "button";
    public const string ModeOnStart = "onStart";
    public const string ModeBeforeGame = "beforeGame";

    static Process? _proc;
    static bool _startedByUs;

    /// <summary>Путь из настроек; если пусто — ищем phoenix-drx.exe рядом с лаунчером.</summary>
    /// <remarks>EN: The path from settings; if empty — look for phoenix-drx.exe next to the launcher.</remarks>
    public static string? ResolvePath(Settings s)
    {
        if (!string.IsNullOrWhiteSpace(s.ToolPath)) return File.Exists(s.ToolPath) ? s.ToolPath : null;
        foreach (var d in new[] { Settings.Dir, Path.Combine(Settings.Dir, "tools") })
        {
            var f = Path.Combine(d, "phoenix-drx.exe");
            if (File.Exists(f)) return f;
        }
        return null;
    }

    public static bool IsConfigured(Settings s) => ResolvePath(s) != null;

    public static string DisplayName(Settings s)
    {
        var p = ResolvePath(s) ?? s.ToolPath;
        return string.IsNullOrWhiteSpace(p) ? "Tool" : Path.GetFileNameWithoutExtension(p);
    }

    public static bool IsRunning => _proc is { HasExited: false };

    /// <summary>Возвращает текст ошибки или null. Если программа уже запущена — ничего не делает.</summary>
    /// <remarks>EN: Returns the error text or null. If the program is already running — does nothing.</remarks>
    public static string? Start(Settings s)
    {
        var path = ResolvePath(s);
        if (path == null) return Loc.T("toolNotSet");
        if (IsRunning) return null;
        try
        {
            var psi = new ProcessStartInfo(path)
            {
                Arguments = s.ToolArgs ?? "",
                WorkingDirectory = Path.GetDirectoryName(path)!,
                UseShellExecute = true, // если у программы манифест «от администратора», Windows сама покажет запрос
                // EN: if the program has an "as administrator" manifest, Windows will show the prompt itself
            };
            _proc = Process.Start(psi);
            _startedByUs = _proc != null;
            return _proc == null ? Loc.T("toolErr", DisplayName(s), "?") : null;
        }
        catch (Exception ex)
        {
            Log.Error("Start tool", ex);
            return ex.Message;
        }
    }

    /// <summary>Закрывает программу, только если её запустили мы.</summary>
    /// <remarks>EN: Closes the program, but only if we are the ones who started it.</remarks>
    public static void Stop()
    {
        try
        {
            if (_startedByUs && _proc is { HasExited: false })
            {
                if (!_proc.CloseMainWindow()) _proc.Kill(entireProcessTree: true);
                else if (!_proc.WaitForExit(3000)) _proc.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex) { Log.Error("Stop tool", ex); }
        _proc = null; _startedByUs = false;
    }
}
