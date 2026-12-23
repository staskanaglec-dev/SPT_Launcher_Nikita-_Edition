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
        try
        {
            // ВАЖНО: PatchAll() без аргумента полагается на Assembly.GetCallingAssembly(),
            // а в BepInEx/IL2CppInterop это не всегда резолвится в саму сборку плагина —
            // поэтому указываем сборку явно.
            harmony.PatchAll(asm);
            var patchedMethods = harmony.GetPatchedMethods();
            foreach (var m in patchedMethods)
            {
                Logger.LogInfo($"TailorTrader: запатчен метод {m.DeclaringType?.FullName}.{m.Name}");
            }
        }
        catch (System.Exception e)
        {
            Logger.LogError($"TailorTrader: PatchAll() упал с исключением: {e}");
        }

        Logger.LogInfo("TailorTrader.Client: Load() done.");
    }
}
