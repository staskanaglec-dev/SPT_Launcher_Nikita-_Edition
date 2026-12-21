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
/// <remarks>
/// EN: The FPS counter (FpsMonitor/PresentMon) needs administrator rights OR
/// membership in the built-in Windows "Performance Log Users" group for ETW frame tracing — without this PresentMon silently gives
/// not a single frame (see FpsMonitor.WatchStartupAsync). Previously the only option was to explain
/// to the user how to manually open lusrmgr.msc and add themselves to this group — not the friendliest
/// quest for someone who just wants to see an FPS number over the game.
///
/// This button (Settings → FPS Counter) does the same thing with a single command on the user's behalf:
/// `net localgroup *S-1-5-32-559 "<name>" /add` — invoked with Verb="runas", so Windows will show
/// ONE UAC prompt specifically for this command (not for the whole launcher and not forever). The group is specified by
/// SID (S-1-5-32-559 — the built-in, Windows-localization-independent SID for "Performance Log Users"),
/// not by name — on Russian Windows the group's display name is different ("Пользователи журналов
/// производительности"), but the `net localgroup *SID ...` command accepts both the name and `*SID` identically on
/// any localization.
///
/// It doesn't take effect instantly: Windows has to rebuild the user's permission token, so a
/// re-login (or reboot) is required — this is a normal property of Windows group membership, there's
/// no way around it, but it only needs to be done once.
/// </remarks>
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
            // EN: net localgroup .../add returns 0 on successful addition; if the user is already
            // a member of the group — the code is not 0, but the command itself ran (UAC was already passed),
            // so we treat this leniently — as "it should already be configured anyway", not as an error.
            return p.ExitCode == 0 ? (true, Loc.T("fpsFixOk")) : (true, Loc.T("fpsFixMaybeAlready"));
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // ERROR_CANCELLED — пользователь сам нажал «Нет» в окне UAC, это не сбой, а осознанный отказ
            // EN: ERROR_CANCELLED — the user themselves clicked "No" in the UAC prompt, this is not a failure but a deliberate refusal
            return (false, Loc.T("fpsFixCancelled"));
        }
        catch (Exception ex)
        {
            Log.Error("FpsPermissionFix", ex);
            return (false, Loc.T("fpsFixErr", ex.Message));
        }
    }
}
