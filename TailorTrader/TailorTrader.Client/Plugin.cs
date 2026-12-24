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
        void SafePatch(string label, System.Reflection.MethodInfo original, HarmonyMethod postfix, HarmonyMethod prefix = null)
        {
            try
            {
                if (original == null)
                {
                    Logger.LogError($"TailorTrader: не нашли метод для патча \"{label}\" (AccessTools вернул null).");
                    return;
                }

                harmony.Patch(original, prefix: prefix, postfix: postfix);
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
            "TacticalClothingView.Show",
            AccessTools.Method(typeof(EFT.UI.TacticalClothingView), nameof(EFT.UI.TacticalClothingView.Show)),
            new HarmonyMethod(typeof(ServicesTabPatch), nameof(ServicesTabPatch.Show_Postfix)));

        SafePatch(
            "TacticalClothingView.Update",
            AccessTools.Method(typeof(EFT.UI.TacticalClothingView), "Update"),
            new HarmonyMethod(typeof(ServicesTabPatch), nameof(ServicesTabPatch.Update_Postfix)));

        SafePatch(
            "TacticalClothingView.Close",
            AccessTools.Method(typeof(EFT.UI.TacticalClothingView), nameof(EFT.UI.TacticalClothingView.Close)),
            new HarmonyMethod(typeof(ServicesTabPatch), nameof(ServicesTabPatch.Close_Postfix)));

        // Расследование "ПКМ прячет экипировку" (см. комментарии в ServicesTabPatch.cs): перехватить
        // сам клик не вышло ни через сеттер set__fullyEquipped (Harmony: "IL Compile Error" — IL2CPP
        // не даёт так патчить), ни через лямбды _Show_b__42_0/1 (заинлайнены, patch в обход) — оба
        // патча и их регистрация здесь удалены как тупиковые. Рабочее решение — откат последствий
        // прямо в Update_Postfix (который и так патчится ниже), без отдельного патча на клик.

        // ВАЖНО: переключение между торговцами ВНУТРИ уже открытого экрана "Тактическая одежда"
        // не вызывает ни Show(), ни Close() повторно — подтверждено логами (откат в Update()
        // срабатывал слишком поздно/не срабатывал вовсе). Судя по дампу методов, именно
        // ShowOffers(Trader trader) — это то, что реально вызывается при смене торговца (подгружает
        // предложения нового трейдера). Патчим его ПРЕФИКСОМ: получаем новый trader ДО того, как
        // что-либо начнёт перерисовываться, и если это не Маша — сразу откатываем зум/расширение.
        // ВРЕМЕННО ОТКЛЮЧЕНО: проверяем, не сам ли факт патчинга ЭТОГО async Task-метода (через
        // Harmony+IL2CPP) ломает клики/скролл у списка товаров — подтверждено, что ShowOffers
        // реально ни разу не вызывается при переключении торговца (видно по логу — только
        // CheckAvailable срабатывает), так что сам прификс тут ни при чём, но патчинг async-метода
        // в IL2CPP может повреждать его внутреннее состояние просто самим фактом патча.
        // SafePatch(
        //     "TacticalClothingView.ShowOffers",
        //     AccessTools.Method(typeof(EFT.UI.TacticalClothingView), nameof(EFT.UI.TacticalClothingView.ShowOffers)),
        //     null,
        //     new HarmonyMethod(typeof(ServicesTabPatch), nameof(ServicesTabPatch.ShowOffers_Prefix)));

        SafePatch(
            "ServicesScreen.Show",
            AccessTools.Method(typeof(EFT.UI.ServicesScreen), nameof(EFT.UI.ServicesScreen.Show)),
            new HarmonyMethod(typeof(ServicesTabPatch), nameof(ServicesTabPatch.ServicesScreenShow_Postfix)));

        // VestSkin/HeadSkin/BackpackSkin сами ApplySkin() не объявляют — он унаследован как есть
        // от обобщённого CustomSkin<T> (подтверждено логом: "Patch the declared method ...
        // CustomSkin<VestSkinData>::ApplySkin() instead"), поэтому патчим именно закрытый
        // generic-метод на CustomSkin<T>, а не на самом подклассе. TorsoSkin — исключение,
        // у него есть собственный override, поэтому его патчим как раньше.
        SafePatch(
            "CustomSkin<VestSkinData>.ApplySkin",
            AccessTools.Method(typeof(EFT.Visual.CustomSkin<EFT.Visual.VestSkinData>), "ApplySkin"),
            new HarmonyMethod(typeof(SkinHookProbePatch), nameof(SkinHookProbePatch.VestSkin_ApplySkin_Postfix)));

        SafePatch(
            "CustomSkin<HeadSkinData>.ApplySkin",
            AccessTools.Method(typeof(EFT.Visual.CustomSkin<EFT.Visual.HeadSkinData>), "ApplySkin"),
            new HarmonyMethod(typeof(SkinHookProbePatch), nameof(SkinHookProbePatch.HeadSkin_ApplySkin_Postfix)));

        SafePatch(
            "TorsoSkin.ApplySkin",
            AccessTools.Method(typeof(EFT.Visual.TorsoSkin), nameof(EFT.Visual.TorsoSkin.ApplySkin)),
            new HarmonyMethod(typeof(SkinHookProbePatch), nameof(SkinHookProbePatch.TorsoSkin_ApplySkin_Postfix)));

        SafePatch(
            "CustomSkin<BackpackSkinData>.ApplySkin",
            AccessTools.Method(typeof(EFT.Visual.CustomSkin<EFT.Visual.BackpackSkinData>), "ApplySkin"),
            new HarmonyMethod(typeof(SkinHookProbePatch), nameof(SkinHookProbePatch.BackpackSkin_ApplySkin_Postfix)));

        // ВРЕМЕННАЯ ДИАГНОСТИКА: расследуем, где именно рвётся цепочка вращения модели
        // после скрытия оружия (см. комментарии в RotationChainProbePatch.cs). Предыдущий
        // раунд диагностики показал, что сам _dragTrigger жив и подписка на onDrag на
        // месте — значит проблема либо в доставке события от EventSystem, либо внутри
        // самого XCoordRotation.Rotate(). Патчим всю цепочку: DragTrigger.OnDrag ->
        // TacticalClothingView.OnDrag -> XCoordRotation.Rotate.
        SafePatch(
            "DragTrigger.OnDrag",
            AccessTools.Method(typeof(EFT.UI.DragTrigger), nameof(EFT.UI.DragTrigger.OnDrag)),
            new HarmonyMethod(typeof(RotationChainProbePatch), nameof(RotationChainProbePatch.DragTrigger_OnDrag_Postfix)));

        SafePatch(
            "TacticalClothingView.OnDrag",
            AccessTools.Method(typeof(EFT.UI.TacticalClothingView), nameof(EFT.UI.TacticalClothingView.OnDrag)),
            new HarmonyMethod(typeof(RotationChainProbePatch), nameof(RotationChainProbePatch.TacticalClothingView_OnDrag_Postfix)));

        SafePatch(
            "XCoordRotation.Rotate",
            AccessTools.Method(typeof(EFT.Utilities.XCoordRotation), nameof(EFT.Utilities.XCoordRotation.Rotate)),
            new HarmonyMethod(typeof(RotationChainProbePatch), nameof(RotationChainProbePatch.XCoordRotation_Rotate_Postfix)),
            new HarmonyMethod(typeof(RotationChainProbePatch), nameof(RotationChainProbePatch.XCoordRotation_Rotate_Prefix)));

        // IL2CPP сам сказал в предупреждении при патче Rotate(float) выше: этот метод
        // инлайнится, реально зовётся SetRotation(Single) — и диагностика подтвердила:
        // ни одного "Rotate() ВЫЗВАН" за весь тест, хотя OnDrag срабатывал десятки раз.
        // Патчим SetRotation напрямую.
        SafePatch(
            "XCoordRotation.SetRotation",
            AccessTools.Method(typeof(EFT.Utilities.XCoordRotation), nameof(EFT.Utilities.XCoordRotation.SetRotation)),
            new HarmonyMethod(typeof(RotationChainProbePatch), nameof(RotationChainProbePatch.XCoordRotation_SetRotation_Postfix)),
            new HarmonyMethod(typeof(RotationChainProbePatch), nameof(RotationChainProbePatch.XCoordRotation_SetRotation_Prefix)));

        Logger.LogInfo("TailorTrader.Client: Load() done.");
    }
}
