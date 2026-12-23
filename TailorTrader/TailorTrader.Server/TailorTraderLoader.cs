using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Routers;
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
    ImageRouter imageRouter,
    ModHelper modHelper,
    LocaleTable locales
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
            // ВАЖНО: без этого поля (даже пустого списка) CustomizationController.GetTraderSuits()
            // получает suits == null, из-за чего matchingSuits остаётся null и сервер бросает
            // исключение (видно в логе клиента как "Data Processing Error" на запросе
            // /client/trading/customization/<id>/all/offers — сервер отвечает 200 с ПУСТЫМ телом,
            // клиент не может это распарсить и бесконечно ретраит запрос с нарастающей задержкой).
            // Пустой список — валидный ответ "у трейдера пока нет расцветок одежды через
            // стандартный магазин кастомизации" (наши скины продаются через свою отдельную систему).
            Suits = new List<Suit>(),
        };

        // Аватар трейдера. Клиент запрашивает его по пути из base.json -> "avatar" (с расширением .png),
        // НО сам сервер при обработке запроса СНАЧАЛА отрезает расширение файла (см. ImageRouter.CanHandle/
        // HandleAsync -> FileUtil.StripExtension) и только потом ищет маршрут по ключу. Поэтому маршрут
        // нужно регистрировать БЕЗ расширения — иначе ключи не совпадут и запрос будет "unhandled" (404).
        // Именно так ванильный сервер регистрирует все образы из SPT_Data/images (см. ImageRouteImporter.cs).
        var avatarPath = IoPath.Combine(modFolder, "Resources", "tailor_avatar.png");
        if (File.Exists(avatarPath))
        {
            imageRouter.AddRoute("/files/trader/avatar/tailor", avatarPath);
        }
        else
        {
            logger.Warning($"TailorTrader: не найден файл аватара ({avatarPath}) — трейдер будет без портрета.");
        }

        AddLocaleEntries();

        logger.Info("TailorTrader: трейдер-портной зарегистрирован.");

        return Task.CompletedTask;
    }

    // ВАЖНО: всплывающая подсказка при наведении на иконку трейдера (Nickname/Location/Description)
    // берётся НЕ из base.json, а отдельно из глобальной локализации по ключам "<id> Nickname",
    // "<id> Location", "<id> Description" (подтверждено скриншотом Стасяна: без этих ключей клиент
    // показывает подсказку буквально как "<id> Nickname" и т.п. — локализация не нашла перевод и
    // вывела сам ключ как есть). base.json's "name"/"surname"/"location" — это отдельные поля,
    // которые используются в ДРУГИХ местах UI (список трейдеров, экран торговли) и НЕ влияют на эту
    // подсказку. locales.Global — лениво загружаемый словарь по языку (LazyLoad<T>) — мутировать
    // напрямую нельзя (это пересчитывается заново при каждом обращении и не сохранится), поэтому
    // регистрируем трансформер (тот же паттерн, что и CustomItemService.AddToLocaleDbs в самом ядре
    // сервера), который добавляет наши три ключа при каждой фактической загрузке словаря для
    // КАЖДОГО языка, какие есть у сервера — чтобы подсказка работала не только на русском.
    private void AddLocaleEntries()
    {
        const string nickname = "Маша";
        const string location = "Где-то на Таможне";
        const string description = "Спекулянт при бутике дизайнерской брони. Подберёт стиль на любой вкус — были бы деньги и броня.";

        foreach (var language in locales.Languages)
        {
            if (!locales.Global.TryGetValue(language.Key, out var lazyLoad))
            {
                continue;
            }

            lazyLoad.AddTransformer(localeData =>
            {
                localeData![$"{TailorTraderId} Nickname"] = nickname;
                localeData[$"{TailorTraderId} Location"] = location;
                localeData[$"{TailorTraderId} Description"] = description;
                return localeData;
            });
        }
    }
}
