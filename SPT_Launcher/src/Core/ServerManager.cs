using System.Text;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace SptLauncher;

/// <summary>Запуск и остановка локального SPT.Server.exe.</summary>
/// <remarks>EN: Starting and stopping the local SPT.Server.exe.</remarks>
public static class ServerManager
{
    static Process? _proc;
    public static string LogPath => Path.Combine(Settings.Dir, "SPT_Launcher-server.log");

    const int BufferLines = 600;
    static readonly List<string> Buffer = new();
    static readonly object BufferLock = new();
    /// <summary>true, если сервер запущен сейчас в режиме системной консоли (её вывод лаунчер не перехватывает).</summary>
    /// <remarks>EN: true if the server is currently running in system console mode (the launcher doesn't capture its output).</remarks>
    public static bool ConsoleMode { get; private set; }
    public static bool IsRunning => _proc is { HasExited: false };
    public static event Action? LogChanged;

    // строка лога похожая на ошибку — по ней зажигается красное свечение на вкладке «Сервер» (см.
    // MainWindow.AddTab/AttachErrorGlow), пока пользователь не откроет эту вкладку.
    //
    // Основной признак — ANSI-код КРАСНОГО цвета (\x1b[31m / \x1b[91m и т.п.), которым сам сервер SPT
    // красит строки ошибок в консоли (это видно в реальном окне cmd — как раз его и просил ловить
    // пользователь, «загоралась если есть строки красным цветом»): так не важно, на каком языке текст.
    // Плюс запасной вариант по ключевым словам (на случай если цвет почему-то не долетел нераскрашенным
    // через перехват вывода) — английские error/exception/fatal и русские корни ошибка/исключение/
    // критическ(ий/ая), без учёта окончаний и регистра.
    // EN: a log line that looks like an error — it triggers the red glow on the "Server" tab (see
    // MainWindow.AddTab/AttachErrorGlow), until the user opens that tab.
    //
    // The main indicator is the ANSI RED color code (\x1b[31m / \x1b[91m etc.), which the SPT server itself
    // uses to color error lines in the console (this is visible in the real cmd window — this is exactly what the
    // user asked to be caught, "it lit up if there are lines in red color"): so it doesn't matter what language the text is in.
    // Plus a fallback by keywords (in case the color somehow didn't arrive uncolored
    // through the output capture) — the English error/exception/fatal and the Russian roots ошибка/исключение/
    // критическ(ий/ая), regardless of endings and case.
    static readonly Regex ErrorLine = new(
        "\\x1b\\[[0-9;]*(31|91)m|error|exception|fatal|ошибк|исключени|критическ",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    // Ложное срабатывание (найдено пользователем): мод SVM логирует строки вида "...Ignoring; Not an
    // error, don't report it." — сам текст прямо говорит "это не ошибка", но в нём буквально есть
    // подстрока "error", и наша простая проверка выше на неё и реагирует. Отдельно отсекаем такие
    // явные самоописанные "не-ошибки" (английское "not an error" / русское "не ошибка", что встретится).
    // EN: A false positive (found by a user): the SVM mod logs lines like "...Ignoring; Not an
    // error, don't report it." — the text itself explicitly says "this is not an error", but it literally contains
    // the substring "error", and our simple check above reacts to it. We separately filter out such
    // explicit self-described "non-errors" (English "not an error" / Russian "не ошибка", whichever appears).
    static readonly Regex NotActuallyAnError = new(
        "not an error|не\\s+явля\\w*\\s+ошибк\\w*|не\\s+ошибк\\w*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    /// <summary>true, если с момента открытия вкладки «Сервер» (или запуска сервера) в логе встретилась строка-ошибка.</summary>
    /// <remarks>EN: true if an error line has appeared in the log since the "Server" tab was opened (or the server started).</remarks>
    public static bool HasError { get; private set; }
    /// <summary>Сбрасывается при открытии вкладки «Сервер» — пользователь «увидел» ошибку.</summary>
    /// <remarks>EN: Reset when the "Server" tab is opened — the user has "seen" the error.</remarks>
    public static void ClearError() { HasError = false; LogChanged?.Invoke(); }

    /// <summary>Копия накопленных строк для страницы «Сервер» в теме лаунчера.</summary>
    /// <remarks>EN: A copy of the accumulated lines for the "Server" page in the launcher's theme.</remarks>
    public static List<string> SnapshotLog() { lock (BufferLock) return new List<string>(Buffer); }

    public static string? FindExe(Settings s)
    {
        if (!string.IsNullOrWhiteSpace(s.ServerExe) && File.Exists(s.ServerExe)) return s.ServerExe;
        var b = Settings.Dir.TrimEnd(Path.DirectorySeparatorChar);
        var parent = Directory.GetParent(b)?.FullName;
        var candidates = new List<string> { b, Path.Combine(b, "SPT_Runtime") };
        if (parent != null) candidates.AddRange(new[] { parent, Path.Combine(parent, "SPT_Runtime") });
        foreach (var d in candidates)
        {
            var f = Path.Combine(d, "SPT.Server.exe");
            if (File.Exists(f)) return f;
        }
        return null;
    }

    /// <summary>Запускает сервер и ждёт ответа на ping до 3 минут. Возвращает текст ошибки или null.</summary>
    /// <remarks>EN: Starts the server and waits for a ping response for up to 3 minutes. Returns the error text or null.</remarks>
    public static async Task<string?> EnsureRunningAsync(Settings s, SptApi api, IProgress<string> progress, CancellationToken ct)
    {
        var exe = FindExe(s);
        if (exe == null) return Loc.T("errServerNotFound");

        if (_proc is not { HasExited: false })
        {
            progress.Report(Loc.T("stepStart"));
            try
            {
                ConsoleMode = s.ServerViewMode == "consoleWindow";
                lock (BufferLock) Buffer.Clear();
                HasError = false; // новый запуск — старая ошибка больше не актуальна
                // EN: a new launch — the old error is no longer relevant
                if (!ConsoleMode)
                {
                    // скрытое окно: читаем вывод сами, в UTF-8 (сервер SPT пишет в UTF-8; иначе кириллица превращается в «кракозябры»)
                    // EN: hidden window: we read the output ourselves, in UTF-8 (the SPT server writes in UTF-8; otherwise Cyrillic turns into "mojibake")
                    var psi = new ProcessStartInfo(exe)
                    {
                        WorkingDirectory = Path.GetDirectoryName(exe)!,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8,
                    };
                    // Сервер красит консоль через Spectre.Console — а эта библиотека по умолчанию
                    // ПОЛНОСТЬЮ отключает ANSI-цвета, как только видит, что stdout перенаправлен в
                    // канал (не настоящий терминал), т.е. именно в нашем случае перехвата вывода.
                    // Проверено: в захваченном логе (SPT_Launcher-server.log) нет вообще ни одного
                    // байта \x1b — сервер не присылает цвет, а не что мы его неправильно разбираем.
                    // Spectre.Console документированно делает одно исключение: если видит переменную
                    // окружения GITHUB_ACTIONS=true (так он подыгрывает раннерам CI), он включает ANSI
                    // принудительно, даже при перенаправлённом выводе. Подсовываем её дочернему
                    // процессу только для этого — реального GitHub Actions тут, конечно, нет.
                    // EN: The server colors the console via Spectre.Console — and by default this library
                    // COMPLETELY disables ANSI colors as soon as it sees that stdout is redirected to a
                    // pipe (not a real terminal), i.e. exactly our case of capturing the output.
                    // Verified: there isn't a single \x1b byte at all in the captured log
                    // (SPT_Launcher-server.log) — the server isn't sending color, it's not that we parse it incorrectly.
                    // Spectre.Console documents one exception: if it sees the
                    // GITHUB_ACTIONS=true environment variable (this is how it plays along with CI runners), it forces
                    // ANSI on, even with redirected output. We feed it to the child
                    // process only for this reason — there is, of course, no real GitHub Actions here.
                    psi.EnvironmentVariables["GITHUB_ACTIONS"] = "true";
                    File.WriteAllText(LogPath, "");
                    _proc = Process.Start(psi);
                    if (_proc == null) return Loc.T("errServerNotFound");
                    _proc.OutputDataReceived += (_, e) => Append(e.Data);
                    _proc.ErrorDataReceived += (_, e) => Append(e.Data);
                    _proc.BeginOutputReadLine();
                    _proc.BeginErrorReadLine();
                }
                else
                {
                    // системное окно консоли: запускаем через cmd и переключаем её на кодовую страницу UTF-8 (65001)
                    // заранее — иначе русский текст в этом окне тоже выходит «кракозябрами» (кодировка консоли по умолчанию не UTF-8)
                    //
                    // БАГ (сервер падал с кодом 1 именно в этом режиме): раньше команда собиралась через
                    // ArgumentList — а .NET сам оборачивает КАЖДЫЙ элемент списка в свои кавычки по Win32-
                    // правилам (экранирует вложенные " как \"). У нашей строки внутри уже были свои кавычки
                    // вокруг пути к exe — в сумме получалось 4 кавычки в одном аргументе. У cmd.exe для /c
                    // есть старое правило: если после /c строка начинается и заканчивается на кавычку, а
                    // кавычек не ровно две — cmd отрезает первый символ (открывающую кавычку) и ПОСЛЕДНИЙ
                    // символ-кавычку во всей строке, где бы она ни была, а не только в конце. В результате
                    // у пути к SPT.Server.exe обрезался хвост (нужная закрывающая кавычка после .exe), путь
                    // съезжал, команда не находилась — cmd тут же выходил с кодом 1. Фикс: собираем строку
                    // команды сами и кладём её в Arguments (без ArgumentList) — тогда .NET её не трогает и
                    // кавычки остаются ровно там, где мы их поставили (одна пара — вокруг пути к exe).
                    // EN: system console window: we launch via cmd and switch it to the UTF-8 code page (65001)
                    // beforehand — otherwise Russian text in this window also comes out as "mojibake" (the console's default encoding isn't UTF-8)
                    //
                    // BUG (the server crashed with code 1 specifically in this mode): the command used to be built via
                    // ArgumentList — and .NET itself wraps EACH list element in its own quotes per Win32
                    // rules (escaping nested " as \"). Our string already had its own quotes inside
                    // around the exe path — in total that produced 4 quotes in one argument. cmd.exe's /c
                    // has an old rule: if after /c the string starts and ends with a quote, and
                    // the number of quotes isn't exactly two — cmd strips the first character (the opening quote) and the LAST
                    // quote character anywhere in the whole string, not just at the end. As a result,
                    // the tail of the SPT.Server.exe path got cut off (the needed closing quote after .exe), the path
                    // shifted, the command wasn't found — cmd immediately exited with code 1. Fix: we build the
                    // command string ourselves and put it in Arguments (without ArgumentList) — then .NET doesn't touch it and
                    // the quotes stay exactly where we put them (one pair — around the exe path).
                    var psi = new ProcessStartInfo("cmd.exe")
                    {
                        Arguments = "/c chcp 65001>nul && \"" + exe + "\"",
                        WorkingDirectory = Path.GetDirectoryName(exe)!,
                        UseShellExecute = false,
                        CreateNoWindow = false,
                    };
                    _proc = Process.Start(psi);
                    if (_proc == null) return Loc.T("errServerNotFound");
                    lock (BufferLock) Buffer.Add(Loc.T("serverConsoleNote"));
                    LogChanged?.Invoke();
                }
            }
            catch (Exception ex)
            {
                Log.Error("Start server", ex);
                return ex.Message;
            }
        }

        var deadline = DateTime.UtcNow.AddMinutes(3);
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            if (_proc is { HasExited: true }) return Loc.T("errServerCrashed", _proc.ExitCode, LogPath);
            if (await api.PingAsync(ct, 2)) return null;
            await Task.Delay(1000, ct);
        }
        return Loc.T("errServerTimeout", LogPath);
    }

    static void Append(string? line)
    {
        if (line == null) return;
        try { lock (typeof(ServerManager)) File.AppendAllText(LogPath, line + Environment.NewLine); } catch { }
        lock (BufferLock)
        {
            Buffer.Add(line);
            if (Buffer.Count > BufferLines) Buffer.RemoveRange(0, Buffer.Count - BufferLines);
        }
        if (ErrorLine.IsMatch(line) && !NotActuallyAnError.IsMatch(line)) HasError = true;
        LogChanged?.Invoke();
    }

    public static void Stop()
    {
        try
        {
            if (_proc is { HasExited: false }) _proc.Kill(entireProcessTree: true);
        }
        catch (Exception ex) { Log.Error("Stop server", ex); }
        _proc = null;
    }
}
