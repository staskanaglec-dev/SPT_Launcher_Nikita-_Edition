namespace SptLauncher;

/// <summary>Защита от второго экземпляра: второй процесс будит первый и завершается.</summary>
/// <remarks>EN: Protection against a second instance: the second process wakes the first and exits.</remarks>
public sealed class SingleInstance : IDisposable
{
    const string MutexName = "Local\\SPT_Launcher.Single";
    const string EventName = "Local\\SPT_Launcher.Activate";
    readonly Mutex _mutex;
    readonly EventWaitHandle _event;
    readonly bool _owner;
    volatile bool _stop;

    public SingleInstance()
    {
        _mutex = new Mutex(true, MutexName, out _owner);
        _event = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
    }

    public bool IsFirst => _owner;

    /// <summary>Сообщает уже запущенному лаунчеру, что надо показать окно.</summary>
    /// <remarks>EN: Tells the already-running launcher that it needs to show its window.</remarks>
    public void SignalFirst() { try { _event.Set(); } catch { } }

    public void Listen(Action onActivate)
    {
        var t = new Thread(() =>
        {
            while (!_stop)
            {
                if (_event.WaitOne(500) && !_stop) onActivate();
            }
        }) { IsBackground = true, Name = "SingleInstanceListener" };
        t.Start();
    }

    public void Dispose()
    {
        _stop = true;
        try { if (_owner) _mutex.ReleaseMutex(); } catch { }
        _mutex.Dispose(); _event.Dispose();
    }
}
