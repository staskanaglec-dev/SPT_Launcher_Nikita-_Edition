using System.Text.Json;
using System.Text.Json.Nodes;

namespace SptLauncher;

/// <summary>
/// Пропуск принудительного вступительного рейда («Ознакомление») на Ground Zero, который сервер
/// сам стартует каждому новому персонажу.
///
/// Как это устроено (разобрано через decompile SPTarkov.Server.Core.dll + базу сервера):
/// - В globals.json есть config.Tutorial.TutorAutoStartQuestId — ID квеста, который сервер
///   автоматически выдаёт («AutoStart») любому новому профилю сразу при создании персонажа.
/// - Условие выполнения этого квеста (templates/quests.json) — выйти из рейда (с любым статусом:
///   Survived/Runner/Killed/MIA/Left/Transit) на одной из локаций Sandbox_start/Sandbox/
///   Sandbox_high/Interchange — т.е. именно «сходи в рейд на Ground Zero».
/// - Пока этот квест не завершён, другие карты недоступны для выбора (это проверяется сервером/
///   клиентом именно по статусу этого квеста в профиле, отдельного «списка открытых карт» в
///   профиле нет — проверено: UnlockedInfo хранит только рецепты производства).
/// - Награды квеста (rewards.Success) — разблокировка Шорлайна (LocationUnlock — не требует
///   отдельной записи в профиле) и два трейдера (TraderUnlock + TraderDialogueUnlock — у них в
///   TradersInfo профиля поднимаются флаги unlocked/dialogueAvailable).
///
/// ВАЖНО (найдено после того, как первая версия этой правки не сработала — игра всё равно грузила
/// вступительный рейд): решение «грузить туториал или нет» принимает НЕ статус этого квеста, а
/// отдельный флаг верхнего уровня профиля — <c>profile.spt.tutorialCompleted</c> (bool). Это видно
/// из разобранного HTTP-хендлера ProfileCallbacks.GetTutorGameCheck → если в запросе клиента не
/// стоит его собственный skipTutorial, сервер отвечает LaunchTutorGame = !profile.spt.tutorialCompleted.
/// Правка статуса квеста полезна (она же выдаёт награды — трейдеров), но без этого флага игра всё
/// равно считает, что туториал не пройден. Теперь выставляем оба.
///
/// ID квеста и условий НЕ зашиваются в код — читаются динамически из базы сервера при каждом
/// вызове, чтобы не ломаться при обновлении SPT (разработчики меняют ID при вайпах/патчах).
/// Сервер должен быть остановлен (SeasonService это тоже требует) — иначе наша правка файла
/// профиля может быть перезаписана сервером и потеряна.
/// </summary>
/// <remarks>
/// EN: Skips the forced intro raid ("Intro") on Ground Zero that the server
/// auto-starts for every new character.
///
/// How it works (figured out by decompiling SPTarkov.Server.Core.dll + the server database):
/// - globals.json has config.Tutorial.TutorAutoStartQuestId — the ID of the quest the server
///   automatically assigns ("AutoStart") to any new profile right when the character is created.
/// - The completion condition for this quest (templates/quests.json) is to extract from a raid (with any status:
///   Survived/Runner/Killed/MIA/Left/Transit) on one of the locations Sandbox_start/Sandbox/
///   Sandbox_high/Interchange — i.e. exactly "go do a raid on Ground Zero".
/// - Until this quest is completed, other maps aren't selectable (this is checked by the server/
///   client based precisely on this quest's status in the profile; there's no separate "list of unlocked maps" in the
///   profile — verified: UnlockedInfo only stores crafting recipes).
/// - The quest's rewards (rewards.Success) are unlocking Shoreline (LocationUnlock — doesn't require
///   a separate entry in the profile) and two traders (TraderUnlock + TraderDialogueUnlock — for them the
///   unlocked/dialogueAvailable flags are raised in the profile's TradersInfo).
///
/// IMPORTANT (found after the first version of this fix didn't work — the game still loaded
/// the intro raid): the decision of "whether to load the tutorial or not" is made NOT by this quest's status, but by a
/// separate top-level profile flag — <c>profile.spt.tutorialCompleted</c> (bool). This can be seen
/// from the decompiled HTTP handler ProfileCallbacks.GetTutorGameCheck → if the client's own
/// skipTutorial isn't set in the request, the server responds with LaunchTutorGame = !profile.spt.tutorialCompleted.
/// Fixing the quest's status is useful (it's also what grants the rewards — the traders), but without this flag the game
/// still considers the tutorial not completed. We now set both.
///
/// The quest ID and conditions are NOT hardcoded — they're read dynamically from the server database on every
/// call, so as not to break when SPT updates (the developers change the IDs on wipes/patches).
/// The server must be stopped (SeasonService requires this too) — otherwise our edit of the
/// profile file might get overwritten by the server and lost.
/// </remarks>
public static class TutorialSkipService
{
    static string? ServerDir(Settings s)
    {
        var exe = ServerManager.FindExe(s);
        if (exe == null) return null;
        return Path.GetDirectoryName(exe);
    }

    static string? ProfilePath(Settings s, string profileId)
    {
        var dir = ServerDir(s);
        if (dir == null || string.IsNullOrWhiteSpace(profileId)) return null;
        var p = Path.Combine(dir, "user", "profiles", profileId + ".json");
        return File.Exists(p) ? p : null;
    }

    /// <summary>Результат проверки/правки — для текста тоста.</summary>
    /// <remarks>EN: The result of the check/fix — for the toast text.</remarks>
    public enum Result { AlreadyDone, Done, ServerRunning, NotFound, Error }

    public static (Result result, string message) Skip(Settings s, string profileId)
    {
        if (ServerManager.IsRunning) return (Result.ServerRunning, Loc.T("tutSkipServerRunning"));

        var serverDir = ServerDir(s);
        if (serverDir == null) return (Result.NotFound, Loc.T("errServerNotFound"));
        var profilePath = ProfilePath(s, profileId);
        if (profilePath == null) return (Result.NotFound, Loc.T("tutSkipProfileNotFound"));

        try
        {
            // 1) ID вступительного квеста — из globals.json, config.Tutorial.TutorAutoStartQuestId.
            // EN: 1) The intro quest's ID — from globals.json, config.Tutorial.TutorAutoStartQuestId.
            var globalsPath = Path.Combine(serverDir, "SPT_Data", "database", "globals.json");
            if (!File.Exists(globalsPath)) return (Result.Error, Loc.T("tutSkipGlobalsNotFound"));
            var globalsRoot = JsonNode.Parse(File.ReadAllText(globalsPath)) as JsonObject;
            var tutorial = globalsRoot != null && J.Get(globalsRoot, "config") is JsonObject cfg
                ? J.Get(cfg, "Tutorial") as JsonObject : null;
            var questId = tutorial != null ? J.Str(tutorial, "TutorAutoStartQuestId") : "";
            if (string.IsNullOrWhiteSpace(questId)) return (Result.Error, Loc.T("tutSkipQuestIdNotFound"));

            // 2) Сам квест (условия завершения + награды) — из templates/quests.json (большой файл).
            // EN: 2) The quest itself (completion conditions + rewards) — from templates/quests.json (a large file).
            var questsPath = Path.Combine(serverDir, "SPT_Data", "database", "templates", "quests.json");
            if (!File.Exists(questsPath)) return (Result.Error, Loc.T("tutSkipQuestsDbNotFound"));
            var questsRoot = JsonNode.Parse(File.ReadAllText(questsPath)) as JsonObject;
            var quest = questsRoot != null ? J.Get(questsRoot, questId) as JsonObject : null;
            if (quest == null) return (Result.Error, Loc.T("tutSkipQuestNotFound"));

            var conditions = J.Get(quest, "conditions") as JsonObject;
            var availableForFinish = conditions != null ? J.Get(conditions, "AvailableForFinish") as JsonArray : null;
            var completedIds = new List<string>();
            if (availableForFinish != null)
                foreach (var c in availableForFinish)
                    if (c is JsonObject co) completedIds.Add(J.Str(co, "id"));

            var rewardTraderUnlock = new List<string>();
            var rewardTraderDialogue = new List<string>();
            var rewards = J.Get(quest, "rewards") as JsonObject;
            var success = rewards != null ? J.Get(rewards, "Success") as JsonArray : null;
            if (success != null)
                foreach (var r in success)
                {
                    if (r is not JsonObject ro) continue;
                    var type = J.Str(ro, "type");
                    var target = J.Str(ro, "target");
                    if (string.IsNullOrWhiteSpace(target)) continue;
                    if (string.Equals(type, "TraderUnlock", StringComparison.OrdinalIgnoreCase)) rewardTraderUnlock.Add(target);
                    else if (string.Equals(type, "TraderDialogueUnlock", StringComparison.OrdinalIgnoreCase)) rewardTraderDialogue.Add(target);
                }

            // 3) Профиль игрока.
            // EN: 3) The player's profile.
            var profileText = File.ReadAllText(profilePath);
            var profileRoot = JsonNode.Parse(profileText) as JsonObject;
            var pmc = profileRoot != null && J.Get(profileRoot, "characters") is JsonObject chars
                ? J.Get(chars, "pmc") as JsonObject : null;
            if (pmc == null || profileRoot == null) return (Result.Error, Loc.T("tutSkipProfileBad"));

            // Главный флаг — именно его проверяет сервер (ProfileCallbacks.GetTutorGameCheck),
            // решая, грузить ли вступительный рейд. Если он уже true — делать больше нечего.
            // EN: The main flag — this is exactly what the server checks (ProfileCallbacks.GetTutorGameCheck)
            // when deciding whether to load the intro raid. If it's already true — there's nothing more to do.
            var spt = J.Get(profileRoot, "spt") as JsonObject;
            if (spt != null && J.Get(spt, "tutorialCompleted") is JsonValue tcv && tcv.GetValue<bool>())
                return (Result.AlreadyDone, Loc.T("tutSkipAlreadyDone"));

            var quests = J.Get(pmc, "Quests") as JsonArray;
            if (quests == null) { quests = new JsonArray(); pmc["Quests"] = quests; }

            JsonObject? entry = null;
            foreach (var q in quests)
                if (q is JsonObject qo && string.Equals(J.Str(qo, "qid"), questId, StringComparison.OrdinalIgnoreCase)) { entry = qo; break; }

            // Бэкап профиля перед правкой — это сохранение игрока, трогаем его только один раз и аккуратно.
            // EN: A profile backup before editing — this is the player's save, we touch it only once and carefully.
            File.Copy(profilePath, profilePath + ".before-tutorial-skip.bak", overwrite: true);

            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var completedArr = new JsonArray();
            foreach (var id in completedIds) completedArr.Add(JsonValue.Create(id));

            if (entry == null)
            {
                entry = new JsonObject
                {
                    ["qid"] = questId,
                    ["startTime"] = now,
                    ["status"] = 4,
                    ["statusTimers"] = new JsonObject { ["2"] = now, ["4"] = now },
                    ["completedConditions"] = completedArr,
                };
                quests.Add(entry);
            }
            else
            {
                entry["status"] = 4;
                entry["completedConditions"] = completedArr;
                var timers = J.Get(entry, "statusTimers") as JsonObject;
                if (timers == null) { timers = new JsonObject(); entry["statusTimers"] = timers; }
                if (J.Get(timers, "2") == null) timers["2"] = now;
                timers["4"] = now;
            }

            // Разблокировка трейдеров — то же, что обычное завершение квеста применило бы к TradersInfo.
            // EN: Unlocking traders — the same thing a normal quest completion would apply to TradersInfo.
            var tradersInfo = J.Get(pmc, "TradersInfo") as JsonObject;
            if (tradersInfo != null)
            {
                foreach (var tid in rewardTraderUnlock)
                    if (J.Get(tradersInfo, tid) is JsonObject t) t["unlocked"] = true;
                foreach (var tid in rewardTraderDialogue)
                    if (J.Get(tradersInfo, tid) is JsonObject t) t["dialogueAvailable"] = true;
            }

            if (spt == null) { spt = new JsonObject(); profileRoot["spt"] = spt; }
            spt["tutorialCompleted"] = true;

            File.WriteAllText(profilePath, profileRoot.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return (Result.Done, Loc.T("tutSkipDone"));
        }
        catch (Exception ex)
        {
            Log.Error("TutorialSkip", ex);
            return (Result.Error, Loc.T("tutSkipErr", ex.Message));
        }
    }
}
