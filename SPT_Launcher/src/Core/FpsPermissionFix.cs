using System.ComponentModel;
using System.Diagnostics;

namespace SptLauncher;

/// <summary>
/// Счётчику FPS (FpsMonitor/PresentMon) для ETW-трассировки кадров нужны права администратора ИЛИ
/// членство в встроенной группе Windows "Performance Log Users" — без этого PresentMon молча не даёт
/// ни одного кадра (см. FpsMonitor.WatchStartupAsync). Раньше единственным вариантом было объяснять
/// пользователю, как руками зайти в lusrmgr.msc и добавить себя в эту группу — не самый дружелюбный
/// квест для того, кто просто хочет видеть циферку FPS поверх игры.
///
/// Эта кнопка (Настройки → Счётчик FPS) делает то же самое одной командой за пользователя:
/// `net localgroup *S-1-5-32-559 "<имя>" /add` — вызывается с Verb="runas", поэтому Windows покажет
/// ОДИН запрос UAC именно на эту команду (не на весь лаунчер целиком и не навсегда). Группа задана по
/// SID (S-1-5-32-559 — встроенный, не зависящий от локализации Windows SID "Performance Log Users"),
/// а не по имени — на русской Windows отображаемое имя группы другое ("Пользователи журналов
/// производительности"), но команда `net localgroup *SID ...` принимает и имя, и `*SID` одинаково на
/// любой локализации.
///
/// Применяется не мгновенно: Windows должна перестроить токен прав пользователя, поэтому нужен
/// повторный вход в систему (или перезагрузка) — это обычное свойство членства в группах Windows, тут
/// обойти нечем, зато сделать это нужно только один раз.
/// </summary>
public static class FpsPermissionFix
{
    public static async Task<(bool ok, string message)> ApplyAsync()
    {
        try
        {
            var psi = new ProcessStartInfo("net")
            {
                Arguments = $"localgroup *S-1-5-32-559 \"{Environment.UserName}\" /add",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            using var p = Process.Start(psi);
            if (p == null) return (false, Loc.T("fpsFixStartErr"));
            await p.WaitForExitAsync();
            // net localgroup .../add возвращает 0 при успешном добавлении; если пользователь уже
            // состоит в группе — код не 0, но сама команда отработала (UAC пользователь уже прошёл),
            // поэтому трактуем это мягко — как "и так уже должно быть настроено", а не как ошибку.
            return p.ExitCode == 0 ? (true, Loc.T("fpsFixOk")) : (true, Loc.T("fpsFixMaybeAlready"));
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // ERROR_CANCELLED — пользователь сам нажал «Нет» в окне UAC, это не сбой, а осознанный отказ
            return (false, Loc.T("fpsFixCancelled"));
        }
        catch (Exception ex)
        {
            Log.Error("FpsPermissionFix", ex);
            return (false, Loc.T("fpsFixErr", ex.Message));
        }
    }
}
