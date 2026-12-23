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
}
