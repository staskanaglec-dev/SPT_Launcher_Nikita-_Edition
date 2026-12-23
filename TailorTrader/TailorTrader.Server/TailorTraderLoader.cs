using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Image;
using IoPath = System.IO.Path;

namespace TailorTrader.Server;

/// <summary>
///     Точка входа серверной части "портного". Регистрирует нового NPC-трейдера в TradersTable
///     ДО того как встроенный TraderCallbacks (OnLoadOrder.TraderCallbacks) разберёт все таблицы трейдеров —
///     поэтому используем именно зарезервированный для этого служебный приоритет TraderRegistration.
///
///     Пока это только "скелет": трейдер появится в игре, будет доступен, но ассортимент — заглушка.
///     Реальные позиции (подмена текстур на броне/шлемах) добавим отдельно, когда определимся с форматом
///     "услуги" (кастомный предмет-токен на слот брони, либо полноценный сервис через TraderServices).
/// </summary>
[Injectable(TypePriority = OnLoadOrder.TraderRegistration)]
public class TailorTraderLoader(
    ISptLogger<TailorTraderLoader> logger,
    TradersTable tradersTable,
    ImageRouterService imageRouterService,
    ModHelper modHelper
) : IOnLoad
{
    // Фиксированный ID — не менять между версиями мода, иначе игроки потеряют прогресс/репутацию у трейдера.
    public static readonly MongoId TailorTraderId = new("3a59b087d05bb6f15cf3db14");

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var modFolder = modHelper.GetAbsolutePathToModFolder();

        var baseData = modHelper.GetJsonDataFromFile<TraderBase>(IoPath.Combine(modFolder, "db"), "base.json");
        var assort = modHelper.GetJsonDataFromFile<TraderAssort>(IoPath.Combine(modFolder, "db"), "assort.json");
        var dialogue = modHelper.GetJsonDataFromFile<Dictionary<string, List<string>?>>(IoPath.Combine(modFolder, "db"), "dialogue.json");
        var questAssort = modHelper.GetJsonDataFromFile<Dictionary<string, Dictionary<MongoId, MongoId>>>(
            IoPath.Combine(modFolder, "db"),
            "questassort.json"
        );

        tradersTable[TailorTraderId] = new Trader
        {
            Base = baseData,
            Assort = assort,
            Dialogue = dialogue,
            QuestAssort = questAssort,
        };

        // Аватар трейдера. Клиент запрашивает его по этому же пути (см. base.json -> "avatar").
        var avatarPath = IoPath.Combine(modFolder, "Resources", "tailor_avatar.png");
        if (File.Exists(avatarPath))
        {
            imageRouterService.AddRoute("/files/trader/avatar/tailor.png", avatarPath);
        }
        else
        {
            logger.Warning($"TailorTrader: не найден файл аватара ({avatarPath}) — трейдер будет без портрета.");
        }

        logger.Info("TailorTrader: трейдер-портной зарегистрирован.");

        return Task.CompletedTask;
    }
}
