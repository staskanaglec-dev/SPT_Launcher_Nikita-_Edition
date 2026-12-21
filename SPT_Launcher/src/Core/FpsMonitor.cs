using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace SptLauncher;

/// <summary>Счётчик FPS поверх игры через встроенный PresentMon (Assets.PresentMonExe) — он сам
/// ничего не рисует, только открывает ETW-трассировку презентации кадров нужного процесса и пишет
/// в stdout по CSV-строке на кадр (--output_stdout); FpsMonitor читает эти строки и сам считает
/// сглаженный FPS (скользящее окно 1 секунда). Рисует число FpsOverlayWindow.
///
/// Для ETW-трассировки нужны права администратора ИЛИ членство в группе Windows "Performance Log
/// Users" — без них PresentMon не даёт ни одной строки с кадром и просто продолжает молча висеть
/// (не падает с кодом ошибки), поэтому отказ по правам определяем сами — если за несколько секунд
/// НИ ОДНОГО кадра вообще не пришло, считаем это отказом в доступе (WatchStartupAsync).
///
/// Отдельная проблема — PresentMon может перестать отдавать кадры ПОСРЕДИ сессии, уже после того как
/// данные пошли: либо тихо упасть (процесс завершается сам), либо у него рвётся сама ETW-трассировка
/// (например, на смене режима экрана при заходе в рейд) — процесс при этом остаётся висеть, просто
/// больше ничего не пишет. Второй случай снаружи неотличим от "всё хорошо, просто сейчас статичная
/// картинка" (кадры были бы, даже если ничего не меняется на экране — Present всё равно вызывается),
/// поэтому сторожевой таймер (WatchdogTick) считает зависанием именно отсутствие кадров дольше
/// StaleMs при ещё живой игре — и просто перезапускает PresentMon заново, ограниченное число раз.</summary>
/// <remarks>
/// EN: FPS counter overlaying the game via the bundled PresentMon (Assets.PresentMonExe) — it does not
/// draw anything itself, it only opens an ETW frame-presentation trace for the target process and writes
/// one CSV line per frame to stdout (--output_stdout); FpsMonitor reads these lines and computes the
/// smoothed FPS itself (a 1-second sliding window). FpsOverlayWindow draws the number.
///
/// ETW tracing requires administrator rights OR membership in the Windows "Performance Log
/// Users" group — without them PresentMon doesn't give a single frame line and just silently hangs
/// (doesn't crash with an error code), so we detect the permission denial ourselves — if, after a few
/// seconds, NOT A SINGLE frame has arrived, we treat this as access denied (WatchStartupAsync).
///
/// A separate problem is that PresentMon can stop delivering frames IN THE MIDDLE of a session, after
/// data has already started flowing: either it quietly dies (the process exits on its own), or its own ETW trace
/// breaks (e.g. on a screen mode change when entering a raid) — the process then stays alive, it
/// just stops writing anything. The second case is externally indistinguishable from "everything is fine, it's
/// just a static picture right now" (there would be frames even if nothing changes on screen — Present is still called),
/// so the watchdog timer (WatchdogTick) treats the absence of frames for longer than
/// StaleMs while the game is still alive as a hang — and simply restarts PresentMon, a limited number of times.
/// </remarks>
public static class FpsMonitor
{
    static Process? _proc;
    static int _gamePid;
    static int _restartCount;
    static bool _everGotData;
    static System.Threading.Timer? _watchdog;
    static readonly object Lock = new();
    static readonly Queue<(long T, double FrameMs)> Window = new();
    static bool _headerSeen;
    static int _valueIdx = -1, _droppedIdx = -1;
    static long _lastRaiseMs = -10_000;
    static long _lastDataMs = -10_000;
    static readonly Stopwatch Sw = Stopwatch.StartNew();
    const int StaleMs = 6000;
    const int WatchdogIntervalMs = 2000;
    const int MaxRestarts = 5;
    // Раньше тут было 3с — а реальный EFT с BepInEx/IL2CPP-патчингом нередко доходит до первого
    // отрисованного кадра куда дольше (десятки секунд, см. скриншот с консолью BepInEx посреди
    // патчинга) — за 3с лаунчер ошибочно принимал "игра ещё грузится" за "нет прав администратора".
    // EN: This used to be 3s — but a real EFT with BepInEx/IL2CPP patching often takes much longer
    // to reach the first rendered frame (tens of seconds, see the screenshot of the BepInEx console mid-
    // patching) — at 3s the launcher wrongly mistook "the game is still loading" for "no administrator rights".
    const int StartupGraceMs = 45_000;
    const int StartupPollMs = 2000;

    /// <summary>Текущий сглаженный FPS — не чаще ~5 раз в секунду, не на каждый кадр.</summary>
    /// <remarks>EN: Current smoothed FPS — no more often than ~5 times per second, not on every frame.</remarks>
    public static event Action<double>? FpsUpdated;
    /// <summary>Готовый для показа пользователю текст ошибки (нет прав, не нашли файл, счётчик
    /// отключился после нескольких неудачных перезапусков и т.п.).</summary>
    /// <remarks>EN: Error text ready to show the user (no permissions, file not found, the counter
    /// disabled itself after several failed restarts, etc.).</remarks>
    public static event Action<string>? Failed;

    public static bool IsRunning => _proc is { HasExited: false };

    public static void Start(int gamePid)
    {
        _gamePid = gamePid;
        _restartCount = 0;
        _everGotData = false;
        _lastDataMs = Sw.ElapsedMilliseconds;
        StartInternal();
        _watchdog?.Dispose();
        _watchdog = new System.Threading.Timer(_ => WatchdogTick(), null, WatchdogIntervalMs, WatchdogIntervalMs);
    }

    /// <summary>Запускает (или перезапускает, убив прежний процесс) PresentMon для _gamePid. Не
    /// трогает _gamePid/_restartCount/_everGotData/часики — ими управляют Start/Stop/WatchdogTick.</summary>
    /// <remarks>EN: Starts (or restarts, killing the previous process) PresentMon for _gamePid. Does not
    /// touch _gamePid/_restartCount/_everGotData/the timer — those are managed by Start/Stop/WatchdogTick.</remarks>
    static void StartInternal()
    {
        var old = _proc;
        _proc = null;
        if (old != null)
        {
            try { if (!old.HasExited) old.Kill(entireProcessTree: true); } catch { }
            try { old.Dispose(); } catch { }
        }

        var exe = Assets.ExtractTool(Assets.PresentMonExe);
        if (exe == null) { Log.Error("FpsMonitor: не удалось извлечь PresentMon.exe на диск."); Failed?.Invoke(Loc.T("fpsExtractErr")); return; }
        Log.Note($"FpsMonitor: запускаю {exe} для pid {_gamePid}.");

        var psi = new ProcessStartInfo(exe)
        {
            // --no_console_stats: иначе PresentMon параллельно с CSV-строками шлёт в тот же stdout
            // живую таблицу-«индикатор» (перерисовывается на месте), которая ломает построчный разбор.
            // --stop_existing_session: без него, если предыдущий PresentMon убили не штатно (Kill,
            // крах лаунчера, просто два теста подряд) и его ETW-сессия "PresentMon" осталась висеть,
            // КАЖДЫЙ следующий запуск падает сразу с "a trace session named PresentMon is already
            // running" (код выхода 6) — реальная причина, которую поймали в SPT_Launcher-error.log.
            // Этот флаг сам прибивает зависшую сессию перед стартом новой.
            // (--no_csv убрал: сам PresentMon ругается, что его нельзя сочетать с --output_stdout.)
            // EN: --no_console_stats: otherwise PresentMon sends, alongside the CSV lines, a live
            // "indicator" table to the same stdout (redrawn in place), which breaks line-by-line parsing.
            // --stop_existing_session: without it, if the previous PresentMon was killed abnormally (Kill,
            // a launcher crash, just two tests in a row) and its "PresentMon" ETW session was left hanging,
            // EVERY subsequent launch immediately fails with "a trace session named PresentMon is already
            // running" (exit code 6) — the real cause that was caught in SPT_Launcher-error.log.
            // This flag itself kills the stale session before starting a new one.
            // (--no_csv was removed: PresentMon itself complains that it cannot be combined with --output_stdout.)
            Arguments = $"--process_id {_gamePid} --output_stdout --no_console_stats --terminate_on_proc_exit --stop_existing_session",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(exe)!,
        };
        try
        {
            lock (Lock) { Window.Clear(); _headerSeen = false; _valueIdx = -1; _droppedIdx = -1; }
            var proc = Process.Start(psi);
            if (proc == null) { Log.Error("FpsMonitor: Process.Start(PresentMon) вернул null."); Failed?.Invoke(Loc.T("fpsStartErr", "?")); return; }
            _proc = proc;
            _ = PumpAsync(proc);
            _ = PumpErrAsync(proc);
            _ = WatchStartupAsync(proc);
        }
        catch (Exception ex)
        {
            Log.Error("FpsMonitor start", ex);
            Failed?.Invoke(Loc.T("fpsStartErr", ex.Message));
        }
    }

    public static void Stop()
    {
        _gamePid = 0; // сигнал: это намеренная остановка, WatchdogTick больше ничего не перезапускает
        // EN: signal: this is an intentional stop, WatchdogTick will no longer restart anything
        _watchdog?.Dispose();
        _watchdog = null;
        var p = _proc;
        _proc = null;
        if (p == null) return;
        try { if (!p.HasExited) p.Kill(entireProcessTree: true); }
        catch (Exception ex) { Log.Error("FpsMonitor stop", ex); }
        try { p.Dispose(); } catch { }
        lock (Lock) { Window.Clear(); }
    }

    /// <summary>Раз в WatchdogIntervalMs проверяет, не пропали ли кадры у ещё живой игры, и если
    /// да — перезапускает PresentMon. Если кадров не было ВООБЩЕ ни разу с момента Start — ничего не
    /// делает: это обычно нехватка прав (см. WatchStartupAsync), перезапуск её не лечит.</summary>
    /// <remarks>EN: Once every WatchdogIntervalMs checks whether frames have stopped arriving for a still-alive game, and if
    /// so — restarts PresentMon. If there have been NO frames AT ALL since Start — does nothing:
    /// this is usually a lack of permissions (see WatchStartupAsync), and a restart doesn't fix that.</remarks>
    static void WatchdogTick()
    {
        if (_gamePid == 0 || !_everGotData) return;
        bool gameAlive;
        try { gameAlive = !Process.GetProcessById(_gamePid).HasExited; } catch { gameAlive = false; }
        if (!gameAlive) return; // игра сама закрылась — остановкой займётся обычный путь (MainWindow.StopFpsOverlay)
        // EN: the game closed by itself — the normal path (MainWindow.StopFpsOverlay) will handle stopping

        if (Sw.ElapsedMilliseconds - _lastDataMs < StaleMs) return; // кадры идут нормально
        // EN: frames are arriving normally

        if (_restartCount >= MaxRestarts)
        {
            Failed?.Invoke(Loc.T("fpsCrashedHint"));
            _watchdog?.Dispose();
            _watchdog = null;
            return;
        }
        _restartCount++;
        _lastDataMs = Sw.ElapsedMilliseconds; // не перезапускать на каждом тике, пока новый процесс не успел дать данные
        // EN: don't restart on every tick while the new process hasn't had time to give data yet
        Log.Note($"FpsMonitor: кадры не приходят {StaleMs}мс — перезапуск PresentMon ({_restartCount}/{MaxRestarts}).");
        StartInternal();
    }

    /// <summary>Проверяет каждые StartupPollMs, не пошли ли уже кадры, и только если за весь StartupGraceMs
    /// их так и не появилось (а процесс всё ещё жив и это всё ещё "наш" proc, не перезапущенный позже)
    /// — считает это нехваткой прав. Раньше была одна проверка через 3с, из-за чего обычная долгая
    /// загрузка игры (патчинг BepInEx/IL2CPP) ложно принималась за ошибку прав.</summary>
    /// <remarks>EN: Checks every StartupPollMs whether frames have started arriving, and only if after the entire StartupGraceMs
    /// none have appeared (and the process is still alive and is still "our" proc, not restarted since)
    /// — treats this as a lack of permissions. There used to be a single check after 3s, which caused a normal long
    /// game load (BepInEx/IL2CPP patching) to be falsely taken for a permissions error.</remarks>
    static async Task WatchStartupAsync(Process proc)
    {
        var waited = 0;
        while (waited < StartupGraceMs)
        {
            await Task.Delay(StartupPollMs);
            waited += StartupPollMs;
            if (!ReferenceEquals(_proc, proc)) return; // уже перезапустили/остановили — эта проверка устарела
            // EN: already restarted/stopped — this check is stale

            bool gotData;
            lock (Lock) gotData = Window.Count > 0;
            if (gotData) return; // кадры пошли — всё в порядке, дальше это уже забота WatchdogTick
            // EN: frames started arriving — all good, from here it's WatchdogTick's concern

            if (proc.HasExited)
            {
                try { Log.Error($"FpsMonitor: PresentMon завершился сам за первые {waited}мс, код выхода {proc.ExitCode}, данных не было."); }
                catch { }
                return; // процесс упал — это не про права, пусть обычный путь (Stop/перезапуск игры) разбирается
                // EN: the process crashed — this isn't about permissions, let the normal path (Stop/game restart) handle it
            }
        }

        if (ReferenceEquals(_proc, proc))
        {
            bool gotData;
            lock (Lock) gotData = Window.Count > 0;
            if (gotData) return;
            Log.Note($"FpsMonitor: за {StartupGraceMs}мс не пришло ни одного кадра — похоже, нет прав администратора / Performance Log Users.");
            Failed?.Invoke(Loc.T("fpsAdminHint"));
        }
    }

    /// <summary>Читает stderr PresentMon и просто пишет в лог лаунчера (диагностика). Критично не
    /// столько ради текста, сколько ради самого факта чтения: мы запускаем процесс с
    /// RedirectStandardError=true, и если этот поток никто не вычитывает, а PresentMon туда что-то
    /// напишет — труба переполняется, и PresentMon виснет на попытке записи (классический deadlock
    /// при редиректе обоих потоков без вычитывания одного из них). Раньше это могло быть причиной и
    /// вечного "--", и зависания посреди сессии.</summary>
    /// <remarks>EN: Reads PresentMon's stderr and just writes it to the launcher's log (diagnostics). What's critical is not
    /// so much the text, but the very fact of reading it: we start the process with
    /// RedirectStandardError=true, and if nobody drains this stream and PresentMon writes something
    /// to it — the pipe fills up and PresentMon hangs trying to write (a classic deadlock
    /// when both streams are redirected but one of them isn't read). This used to be the cause of both
    /// a permanent "--" and a hang in the middle of a session.</remarks>
    static async Task PumpErrAsync(Process proc)
    {
        try
        {
            string? line;
            while ((line = await proc.StandardError.ReadLineAsync()) != null)
            {
                if (!ReferenceEquals(proc, _proc)) break;
                if (line.Length > 0) Log.Error("PresentMon stderr: " + line);
            }
        }
        catch { }
    }

    static async Task PumpAsync(Process proc)
    {
        try
        {
            string? line;
            while ((line = await proc.StandardOutput.ReadLineAsync()) != null)
            {
                if (!ReferenceEquals(proc, _proc)) break; // уже остановили/перезапустили — этот поток устарел
                // EN: already stopped/restarted — this stream is stale
                HandleLine(line);
            }
        }
        catch { }
        // строки кончились (процесс сам закрылся/упал) — больше тут ничего не делаем, зависание
        // подхватит WatchdogTick (если игра всё ещё работает) и перезапустит PresentMon заново.
        // EN: lines ran out (the process closed/crashed on its own) — we do nothing else here, the hang
        // will be picked up by WatchdogTick (if the game is still running) and PresentMon will be restarted.
    }

    static void HandleLine(string line)
    {
        var cols = line.Split(',');
        if (!_headerSeen)
        {
            // первая строка — заголовок CSV. MsBetweenPresents — это частота ВЫЗОВОВ Present() самой
            // игрой; на заставках/загрузочных экранах без ограничения кадров игра может звать его
            // гораздо чаще, чем монитор физически успевает обновляться, — раздувая число до
            // бессмысленных величин (была видна пара скриншотов с 999 ровно на такой заставке).
            // MsBetweenDisplayChange — время между РЕАЛЬНЫМИ сменами картинки на экране: само
            // ограничено герцовкой монитора, и именно эта метрика официально рекомендована как "то,
            // что реально видит игрок" при генерации кадров (Smooth Motion/DLSS FG) — досчитанные
            // кадры реально показываются на экране и честно в неё попадают, в отличие от лишних
            // Present()-вызовов, которые до экрана не доходят. Если колонки почему-то нет —
            // откатываемся на старую MsBetweenPresents.
            // EN: the first line is the CSV header. MsBetweenPresents is the rate of the game's own
            // CALLS to Present(); on intros/loading screens without a frame limit the game can call it
            // much more often than the monitor can physically refresh — inflating the number to
            // meaningless values (a couple of screenshots were seen showing exactly 999 on such an intro).
            // MsBetweenDisplayChange is the time between REAL image changes on screen: it's itself
            // limited by the monitor's refresh rate, and this metric is officially recommended as "what
            // the player actually sees" during frame generation (Smooth Motion/DLSS FG) — generated
            // frames are actually shown on screen and honestly counted in it, unlike extra
            // Present() calls that never reach the screen. If this column is missing for some reason —
            // we fall back to the old MsBetweenPresents.
            int msPresents = -1, msDisplayChange = -1;
            for (int i = 0; i < cols.Length; i++)
            {
                if (string.Equals(cols[i], "MsBetweenPresents", StringComparison.OrdinalIgnoreCase)) msPresents = i;
                if (string.Equals(cols[i], "MsBetweenDisplayChange", StringComparison.OrdinalIgnoreCase)) msDisplayChange = i;
                if (string.Equals(cols[i], "Dropped", StringComparison.OrdinalIgnoreCase)) _droppedIdx = i;
            }
            _valueIdx = msDisplayChange >= 0 ? msDisplayChange : msPresents;
            _headerSeen = true;
            return;
        }
        if (_valueIdx < 0 || _valueIdx >= cols.Length) return;
        if (!double.TryParse(cols[_valueIdx], NumberStyles.Float, CultureInfo.InvariantCulture, out var frameMs) || frameMs <= 0) return;

        // дошли до реальной строки с кадром (не заголовок, не мусор) — считаем, что соединение живое,
        // независимо от фильтра Dropped ниже (иначе сторож мог бы решить, что всё зависло, даже
        // когда PresentMon исправно шлёт только отброшенные/дублирующиеся кадры).
        // EN: we've reached a real frame line (not a header, not garbage) — we consider the connection alive,
        // regardless of the Dropped filter below (otherwise the watchdog could decide everything hung, even
        // when PresentMon is reliably sending only dropped/duplicate frames).
        _everGotData = true;
        _lastDataMs = Sw.ElapsedMilliseconds;

        if (_droppedIdx >= 0 && _droppedIdx < cols.Length && cols[_droppedIdx] == "1") return;

        double fps;
        lock (Lock)
        {
            var now = Sw.ElapsedMilliseconds;
            Window.Enqueue((now, frameMs));
            while (Window.Count > 0 && now - Window.Peek().T > 1000) Window.Dequeue();
            if (now - _lastRaiseMs < 200) return; // не чаще ~5 раз/сек — глазу и так достаточно
            // EN: no more often than ~5 times/sec — that's plenty for the eye
            // Пока в окне мало замеров (только что началось окно/разрыв в кадрах — например, на
            // стыке загрузочного экрана, где PresentMon иногда ловит единичные вырожденные
            // интервалы) медиана из 1-2 значений — это по сути то же самое "одно число выдаём за
            // статистику", что было с MinFrameMs. Просто не обновляем показания, пока не наберётся
            // достаточно кадров для осмысленной медианы — экран держит последнее известное число.
            // EN: While there are few samples in the window (the window just started / a gap in frames — e.g. at
            // the boundary of a loading screen, where PresentMon sometimes catches single degenerate
            // intervals), a median of 1-2 values is essentially the same "passing off one number as
            // statistics" problem that existed with MinFrameMs. We simply don't update the reading until
            // enough frames have accumulated for a meaningful median — the screen keeps the last known number.
            if (Window.Count < 4) return;
            _lastRaiseMs = now;
            // МЕДИАНА интервалов в окне, а не среднее арифметическое. Раньше тут был фильтр,
            // отбрасывавший кадры с интервалом < 1мс как "технический глюк (дублирующийся флип)" —
            // но на деле это резало НАСТОящие кадры, досчитанные NVIDIA Smooth Motion (это
            // драйверная, не игровая генерация кадров — PresentMon их всё равно видит как обычные
            // Present, просто интервалы у них неидеально ровные, иногда заметно короче соседних).
            // Другая программа на этом же PresentMon-2.6.1 показывает их честно — значит, резать
            // короткие интервалы было моей ошибкой, а не особенностью самого PresentMon. Медиана
            // устойчива к единичному настоящему глюку (одна аномалия среди полусотни кадров погоды
            // не делает), но не выкидывает generation-кадры, которых в потоке примерно половина, а
            // не редкие выбросы.
            // EN: The MEDIAN of intervals in the window, not the arithmetic mean. There used to be a filter here
            // that discarded frames with an interval < 1ms as a "technical glitch (duplicate flip)" —
            // but in fact this was cutting out REAL frames generated by NVIDIA Smooth Motion (this is
            // driver-side, not game-side, frame generation — PresentMon still sees them as ordinary
            // Present calls, their intervals just aren't perfectly even, sometimes noticeably shorter than neighbors).
            // Another program using the same PresentMon-2.6.1 shows them honestly — so cutting
            // short intervals was my own mistake, not a quirk of PresentMon itself. The median is
            // resistant to a single genuine glitch (one anomaly among fifty frames doesn't make weather),
            // but doesn't throw out generation frames, which make up roughly half of the stream, not
            // rare outliers.
            var sorted = Window.Select(x => x.FrameMs).OrderBy(x => x).ToArray();
            var mid = sorted.Length / 2;
            var median = sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2.0;
            fps = median > 0 ? 1000.0 / median : 0;
        }
        FpsUpdated?.Invoke(fps);
    }
}
