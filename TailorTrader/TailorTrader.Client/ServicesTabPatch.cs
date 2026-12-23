using System.Linq;
using EFT;
using EFT.Achievements;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.Trading;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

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
    public static async void Show_Postfix(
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

            // PlayerModelView.Show(...) асинхронный (грузит бандлы и строит модель не мгновенно) —
            // дожидаемся реального завершения, прежде чем лезть в рендереры, иначе их ещё не будет.
            await playerModelView.Show(profile, inventoryController, null, 0f, null, false);

            Plugin.Logger.LogInfo("TailorTrader PROBE: PlayerModelView.Show() завершился — это та самая ВИДИМАЯ модель. Перебираю рендереры внутри неё...");
            DumpVisibleModelRenderers(playerModelView.transform);

            // Нашли настоящий шлем: обычный (не skinned) MeshRenderer "item_equipment_helmet_crye_airframe_LOD0/1"
            // со своим материалом — отдельно от головы персонажа. Красим его в тестовую текстуру cyber.png,
            // чтобы проверить весь путь целиком именно на видимом превью в "Услугах".
            ApplyTestHelmetTexture(playerModelView.transform);

            // Вращение (XCoordRotation/_rotator) — родное, уже работает само по себе (подтвердил Стасян).
            // Зума в этом экране у игры вообще нет (ни на _rotator, ни на PlayerModelView) — крутилка
            // "LMB [лупа]" относится к старой логике примерки шмоток, нам не подходит. Первая попытка
            // (масштаб модели) визуально ломалась (раздувание/обрезка) — отключена, ищем настоящую
            // камеру превью через DumpCameras (Update_Postfix ниже), сбрасываем флаг на старте.
            _camerasDumped = false;

            // Убираем кнопку "раздеть" ("__fullyEquipped" toggle) — Стасян считает, что она тут не нужна,
            // показываем только полностью экипированного бойца. Сам toggle — часть UI-кнопки где-то в
            // иерархии; раз явного поля на саму кнопку нет, просто держим состояние принудительно "одет"
            // через Update_Postfix (на случай если где-то переключится) и прячем сам визуальный переключатель,
            // если найдём его по компонентам Toggle/Button в детях.
            HideUndressToggle(__instance.transform);
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: Show_Postfix упал: {e}");
        }
    }

    // Зум по колесу мыши, пока курсор над превью модели. Своя реализация через масштаб модели —
    // родного зума в этом экране у игры нет вообще (ни на _rotator/XCoordRotation, ни на PlayerModelView).
    // ПЕРВАЯ ПОПЫТКА (масштаб модели) оказалась НЕРАБОЧЕЙ по сути: масштаб тянется от своего же
    // transform.position (это точка у ног), поэтому модель при увеличении "раздувается" вверх
    // и вбок и обрезается рамкой превью — визуально выглядит как сломанный зум. Это подтвердил
    // Стасян скриншотами: персонаж именно раздувается/обрезается, а не нормально приближается.
    // Правильный зум — двигать саму камеру превью (dolly) или её FOV, а не тянуть меш.
    // Сначала нужно найти эту камеру в сцене — TacticalClothingView.Show() о ней вообще не
    // знает (среди полей класса её нет, значит это отдельный объект). Ищем все живые Camera
    // в сцене и логируем, чтобы по имени/настройкам (RenderTexture, culling mask, позиция
    // относительно модели) опознать нужную — раньше гадать нельзя.
    private static bool _camerasDumped;

    private static void DumpCameras(Transform playerModelRoot)
    {
        try
        {
            var cameras = UnityEngine.Object.FindObjectsOfType<Camera>(true);
            Plugin.Logger.LogInfo($"TailorTrader PROBE: Camera в сцене: {cameras.Length}");
            for (int i = 0; i < cameras.Length; i++)
            {
                var cam = cameras[i];
                if (cam == null) continue;

                string rt = cam.targetTexture != null ? cam.targetTexture.name : "null";
                var pos = cam.transform.position;
                float distToModel = playerModelRoot != null
                    ? Vector3.Distance(pos, playerModelRoot.position)
                    : -1f;

                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE:   Camera[{i}] GameObject=\"{cam.gameObject.name}\" enabled={cam.enabled} activeInHierarchy={cam.gameObject.activeInHierarchy} " +
                    $"orthographic={cam.orthographic} fov={cam.fieldOfView} nearClip={cam.nearClipPlane} cullingMask={cam.cullingMask} " +
                    $"targetTexture={rt} pos={pos} distToModel={distToModel}");
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: DumpCameras упал: {e}");
        }
    }

    [HarmonyPatch(typeof(TacticalClothingView), "Update")]
    [HarmonyPostfix]
    public static void Update_Postfix(TacticalClothingView __instance)
    {
        var trader = __instance._trader;
        if (trader == null || trader.Id != Plugin.TailorTraderId)
        {
            return;
        }

        try
        {
            var playerModelView = __instance._playerModelView;
            if (playerModelView == null)
            {
                return;
            }

            // Разовый дамп камер сцены при первом наведении на модель после открытия экрана —
            // не спамим в лог каждый кадр, достаточно один раз, чтобы опознать камеру превью.
            if (!_camerasDumped && __instance._isOverPlayerModel)
            {
                _camerasDumped = true;
                DumpCameras(playerModelView.transform);
            }

            // Зум временно ОТКЛЮЧЁН (не трогаем масштаб/позицию модели) — пока не найдём
            // настоящую камеру превью, любой "зум" через модель будет визуально ломаться.
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: Update_Postfix (zoom) упал: {e}");
        }
    }

    // ДИАГНОСТИКА: ищем кнопку/тогл "раздеть" (__fullyEquipped) по компонентам Toggle/Button в детях
    // экрана, чтобы потом прицельно её спрятать — вслепую гадать с именами не стоит.
    private static void HideUndressToggle(Transform root)
    {
        try
        {
            var toggles = root.GetComponentsInChildren<UnityEngine.UI.Toggle>(true);
            Plugin.Logger.LogInfo($"TailorTrader PROBE: Toggle-компонентов в экране: {toggles.Length}");
            for (int i = 0; i < toggles.Length; i++)
            {
                var t = toggles[i];
                if (t == null) continue;
                Plugin.Logger.LogInfo($"TailorTrader PROBE:   Toggle[{i}] GameObject=\"{t.gameObject.name}\" activeSelf={t.gameObject.activeSelf}");
            }

            var buttons = root.GetComponentsInChildren<UnityEngine.UI.Button>(true);
            Plugin.Logger.LogInfo($"TailorTrader PROBE: Button-компонентов в экране: {buttons.Length}");
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                if (b == null) continue;
                Plugin.Logger.LogInfo($"TailorTrader PROBE:   Button[{i}] GameObject=\"{b.gameObject.name}\" activeSelf={b.gameObject.activeSelf}");
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: HideUndressToggle упал: {e}");
        }
    }

    private static void ApplyTestHelmetTexture(Transform root)
    {
        try
        {
            var tex = TextureUtil.LoadPng("stickers", "airframe", "cyber.png");
            if (tex == null)
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: ApplyTestHelmetTexture — тестовая текстура не загрузилась.");
                return;
            }

            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            int applied = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                // Только сама "скорлупа" шлема — не рельсы/липучку (rail_shroud/velcro), у них свои
                // материалы и это отдельная проба, не весь комплект сразу.
                if (!r.gameObject.name.StartsWith("item_equipment_helmet_crye_airframe_LOD")) continue;

                var mat = r.material; // своя копия материала, не трогаем других
                mat.mainTexture = tex;
                applied++;

                Plugin.Logger.LogInfo($"TailorTrader PROBE: текстура применена на шлем, GameObject=\"{r.gameObject.name}\"");
            }

            if (applied == 0)
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: ApplyTestHelmetTexture — ни один рендерер шлема не найден.");
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: ApplyTestHelmetTexture упал: {e}");
        }
    }

    private static void DumpVisibleModelRenderers(Transform root)
    {
        try
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Plugin.Logger.LogInfo($"TailorTrader PROBE: [видимая модель] рендереров внутри: {renderers.Length}");

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;

                string matNames = "";
                try
                {
                    var mats = r.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (m > 0) matNames += ", ";
                        matNames += mats[m] != null ? mats[m].name : "null";
                    }
                }
                catch { matNames = "?"; }

                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE:   [видимая модель] renderer[{i}] GameObject=\"{r.gameObject.name}\" type={r.GetType().Name} materials=[{matNames}]");
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: DumpVisibleModelRenderers упал: {e}");
        }
    }

    // ДИАГНОСТИКА: ServicesDictionary/GetEligibleServices в ETraderServiceType — закрытый список ровно
    // из 8 игровых механик (ExUsecLoyalty/ZryachiyAid/.../StoryCardBarter), к "тактической одежде"
    // отношения не имеющий (см. переписку — ранее так же выяснили про TraderServiceType). Значит
    // TacticalClothingView.CheckAvailable/Show не вызываются вообще не из-за customization_seller,
    // а потому что конкретный объект TacticalClothingView либо не существует в сцене для нашего
    // трейдера, либо экран его просто не перебирает. Проверяем, есть ли он в сцене ВООБЩЕ (активный
    // или нет) в момент открытия "Услуги" у Маши — чтобы понять, с чем вообще работать дальше.
    [HarmonyPatch(typeof(ServicesScreen), nameof(ServicesScreen.Show))]
    [HarmonyPostfix]
    public static void ServicesScreenShow_Postfix(
        ServicesScreen __instance,
        Trader trader,
        Profile profile,
        InventoryController inventoryController,
        IHealthController healthController,
        QuestBook quests,
        AchievementsBook achievements,
        ItemUiContext context,
        IEftSession session)
    {
        if (trader == null || trader.Id != Plugin.TailorTraderId)
        {
            return;
        }

        try
        {
            var found = UnityEngine.Object.FindObjectsOfType<TacticalClothingView>(true);
            Plugin.Logger.LogInfo(
                $"TailorTrader PROBE: ServicesScreen.Show для Маши — TacticalClothingView в сцене: {found.Length}");

            if (found.Length == 0)
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: TacticalClothingView не найден в сцене — активировать нечего.");
                return;
            }

            var view = found[0];

            // Активация этого конкретного объекта у "родных" трейдеров (Барахольщика), судя по всему,
            // захардкожена где-то в другом месте (не через CheckAvailable — он для нашего трейдера ни
            // разу не вызывается). Поэтому включаем и показываем его сами, вручную, в обход этой логики.
            view.gameObject.SetActive(true);

            var offlineHealthController = healthController as OfflineHealthController;
            if (offlineHealthController == null)
            {
                Plugin.Logger.LogWarning(
                    $"TailorTrader PROBE: healthController не приводится к OfflineHealthController (реальный тип: {healthController?.GetType().Name ?? "null"})");
            }

            view.Show(trader, profile, inventoryController, offlineHealthController, quests, achievements, context, session);
            __instance._currentServiceView = view;

            Plugin.Logger.LogInfo("TailorTrader PROBE: TacticalClothingView активирован и показан вручную для Маши.");
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: ServicesScreenShow_Postfix упал: {e}");
        }
    }
}
