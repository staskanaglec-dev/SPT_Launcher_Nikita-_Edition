using System.Linq;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace TailorTrader.Client;

// Клиентская часть "Маши" (трейдер-портной). Пока только каркас — сам трейдер уже
// регистрируется серверной частью (TailorTrader.Server), а здесь будет:
//   1. Подстановка её портрета в тех местах, где клиент рисует его из своих
//      собственных ассет-бандлов (круглая иконка в списке трейдеров, сцена в окне
//      торговли) — обычный "avatar" через ImageRouterService на эти места не влияет.
//   2. Перехват покупки у неё конкретного товара/"услуги" и применение выбранной
//      текстуры/материала на надетую броню/шлем игрока.
// Harmony-патчи для обеих задач ещё не написаны — сначала ищем в Assembly-CSharp.dll
// точные классы/методы (рендер портрета трейдера и применение материала на gear),
// чтобы патчить прицельно, а не наугад.
[BepInPlugin("com.stas.tailortrader.client", "TailorTrader (Masha)", "1.0.0")]
public class Plugin : BasePlugin
{
    internal static ManualLogSource Logger;

    // Должен совпадать с TailorTraderLoader.TailorTraderId на сервере.
    internal const string TailorTraderId = "3a59b087d05bb6f15cf3db14";

    public override void Load()
    {
        Logger = Log;

        var asm = System.Reflection.Assembly.GetExecutingAssembly();

        // Диагностика: проверяем, не падает ли сама asm.GetTypes() из-за IL2CPP-специфики
        // (известная засада BepInEx/Il2CppInterop — Harmony может тихо проглотить такое
        // исключение внутри PatchAll() и просто ничего не запатчить).
        try
        {
            var types = asm.GetTypes();
            Logger.LogInfo($"TailorTrader: asm.GetTypes() -> {types.Length} типов, из них: "
                + string.Join(", ", types.Where(t => t != null).Select(t => t.Name)));
        }
        catch (System.Reflection.ReflectionTypeLoadException rtle)
        {
            Logger.LogError($"TailorTrader: asm.GetTypes() упал с ReflectionTypeLoadException. "
                + $"Загружено успешно: {rtle.Types.Count(t => t != null)} из {rtle.Types.Length}.");
            foreach (var le in rtle.LoaderExceptions)
            {
                Logger.LogError($"TailorTrader:   LoaderException: {le}");
            }
        }
        catch (System.Exception e)
        {
            Logger.LogError($"TailorTrader: asm.GetTypes() упал с {e}");
        }

        var harmony = new Harmony("com.stas.tailortrader.client");

        // ВЫЯСНИЛИ: PatchAll() (автосканирование по атрибутам [HarmonyPatch(typeof(...))])
        // с IL2CPP-типами в этой сборке BepInEx/HarmonyX ничего не находит и не патчит —
        // ни одной ошибки, ни одного патча (видно по диагностике asm.GetTypes() выше: типы
        // нашлись, но PatchAll дальше просто ничего не делал). Известная засада этой связки —
        // атрибуты, ссылающиеся на IL2CPP-типы, не всегда корректно читаются при автосканировании.
        // Поэтому патчим вручную, через AccessTools/Patch() — тот же typeof(), но не как
        // аргумент атрибута, а обычный код, резолвится надёжно.
        void SafePatch(string label, System.Reflection.MethodInfo original, HarmonyMethod postfix)
        {
            try
            {
                if (original == null)
                {
                    Logger.LogError($"TailorTrader: не нашли метод для патча \"{label}\" (AccessTools вернул null).");
                    return;
                }

                harmony.Patch(original, postfix: postfix);
                Logger.LogInfo($"TailorTrader: запатчен метод {label}");
            }
            catch (System.Exception e)
            {
                Logger.LogError($"TailorTrader: не удалось запатчить \"{label}\": {e}");
            }
        }

        SafePatch(
            "ServicesScreen.CheckAvailableServices",
            AccessTools.Method(typeof(EFT.UI.ServicesScreen), nameof(EFT.UI.ServicesScreen.CheckAvailableServices)),
            new HarmonyMethod(typeof(ServicesTabPatch), nameof(ServicesTabPatch.CheckAvailableServices_Postfix)));

        SafePatch(
            "TacticalClothingView.CheckAvailable",
            AccessTools.Method(typeof(EFT.UI.TacticalClothingView), nameof(EFT.UI.TacticalClothingView.CheckAvailable)),
            new HarmonyMethod(typeof(ServicesTabPatch), nameof(ServicesTabPatch.CheckAvailable_Postfix)));

        SafePatch(
            "VestSkin.ApplySkin",
            AccessTools.Method(typeof(EFT.Visual.VestSkin), nameof(EFT.Visual.VestSkin.ApplySkin)),
            new HarmonyMethod(typeof(SkinHookProbePatch), nameof(SkinHookProbePatch.VestSkin_ApplySkin_Postfix)));

        SafePatch(
            "HeadSkin.ApplySkin",
            AccessTools.Method(typeof(EFT.Visual.HeadSkin), nameof(EFT.Visual.HeadSkin.ApplySkin)),
            new HarmonyMethod(typeof(SkinHookProbePatch), nameof(SkinHookProbePatch.HeadSkin_ApplySkin_Postfix)));

        SafePatch(
            "TorsoSkin.ApplySkin",
            AccessTools.Method(typeof(EFT.Visual.TorsoSkin), nameof(EFT.Visual.TorsoSkin.ApplySkin)),
            new HarmonyMethod(typeof(SkinHookProbePatch), nameof(SkinHookProbePatch.TorsoSkin_ApplySkin_Postfix)));

        SafePatch(
            "BackpackSkin.ApplySkin",
            AccessTools.Method(typeof(EFT.Visual.BackpackSkin), nameof(EFT.Visual.BackpackSkin.ApplySkin)),
            new HarmonyMethod(typeof(SkinHookProbePatch), nameof(SkinHookProbePatch.BackpackSkin_ApplySkin_Postfix)));

        Logger.LogInfo("TailorTrader.Client: Load() done.");
    }
}
