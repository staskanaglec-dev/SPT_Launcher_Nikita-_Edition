using EFT;
using EFT.Achievements;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.Trading;
using EFT.UI;
using HarmonyLib;

namespace TailorTrader.Client;

// Этап 1 ("проверка проводки"): заставляем родной экран "Тактическая одежда" (TacticalClothingView,
// EFT.UI, см. переписку — это один из нескольких готовых ServiceView-компонентов на ServicesScreen)
// считать себя доступным для Маши, чтобы вкладка "УСЛУГИ" у неё вообще стала активной и открывалась.
// Сам экран пока остаётся ВАНИЛЬНЫМ (покажет реальную "тактическую одежду" — рубашки/штаны), это
// ожидаемо и неправильно для итоговой фичи, это лишь проверка, что хук доходит до нужного места.
// Следующий шаг (после подтверждения, что вкладка реально появилась) — патчи на GetOffers/BuyOffer/
// EquipItem/UpdateCustomization, которые подменят источник данных на наши рескины и применение —
// на CustomSkin<T>.ApplySkin() (см. SkinHookProbePatch.cs) вместо подмены тела персонажа.
public static class ServicesTabPatch
{
    // Похоже, именно этот метод решает, светится ли сама кнопка "УСЛУГИ" в принципе —
    // клиент (эта конкретная сборка SPTushonka/BLEEDINGEDGE) ни разу не запросил
    // /singleplayer/moddedTraders за две сессии, т.е. про CustomizationSeller=true у
    // МОДОВЫХ трейдеров он, похоже, вообще не узнаёт тем путём, каким положено по SDK.
    [HarmonyPatch(typeof(ServicesScreen), nameof(ServicesScreen.CheckAvailableServices))]
    [HarmonyPostfix]
    public static void CheckAvailableServices_Postfix(Trader trader, ref bool __result)
    {
        // ВРЕМЕННО: логируем БЕЗ УСЛОВИЯ по id — проверяем, вообще ли долетает хук хоть
        // для какого-то трейдера (например для Барахольщика, у которого Услуги точно работают),
        // прежде чем разбираться, почему для Маши он не срабатывает.
        Plugin.Logger.LogInfo(
            $"TailorTrader PROBE: ServicesScreen.CheckAvailableServices(trader={trader?.Id ?? "null"}) -> {__result}");

        if (trader != null && trader.Id == Plugin.TailorTraderId)
        {
            __result = true;
        }
    }

    [HarmonyPatch(typeof(TacticalClothingView), nameof(TacticalClothingView.CheckAvailable))]
    [HarmonyPostfix]
    public static void CheckAvailable_Postfix(Trader trader, ref bool __result)
    {
        Plugin.Logger.LogInfo(
            $"TailorTrader PROBE: TacticalClothingView.CheckAvailable(trader={trader?.Id ?? "null"}) -> {__result}");

        if (trader != null && trader.Id == Plugin.TailorTraderId)
        {
            __result = true;
        }
    }

    // Этап 2: у Маши этот экран не должен показывать "голое тело под одежду" (ванильная логика
    // Show() собирает _emptyProfile для примерки шмоток) — нам нужен РЕАЛЬНЫЙ профиль игрока с его
    // настоящим снаряжением (ради этого всё и затевалось — см. переписку: игрок не видит свою
    // раскраску в рейде от первого лица, только в меню). PlayerModelView.Show(profile, inventoryController, ...)
    // это тот же обобщённый рендер, что и на экране "Персонаж" — он умеет рисовать реальную экипировку.
    // Пока не трогаем ванильную логику Show() (чтобы не сломать внутреннее состояние экрана), а просто
    // ПОСТФИКСОМ перерисовываем 3D-модель настоящими profile/inventoryController, которые и так были
    // переданы в этот самый Show() изначально.
    public static void Show_Postfix(
        TacticalClothingView __instance,
        Trader trader,
        Profile profile,
        InventoryController inventoryController)
    {
        if (trader == null || trader.Id != Plugin.TailorTraderId)
        {
            return;
        }

        try
        {
            var playerModelView = __instance._playerModelView;
            if (playerModelView == null)
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: Show_Postfix — _playerModelView == null");
                return;
            }

            Plugin.Logger.LogInfo("TailorTrader PROBE: Show_Postfix для Маши — перерисовываем 3D-модель реальным профилем игрока");
            playerModelView.Show(profile, inventoryController, null, 0f, null, false);
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: Show_Postfix упал: {e}");
        }
    }
}
