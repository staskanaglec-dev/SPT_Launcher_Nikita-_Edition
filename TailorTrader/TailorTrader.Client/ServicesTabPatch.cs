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
            // Зум — через fieldOfView камеры "Camera_inventory" (найдена по дампу камер сцены, см.
            // Update_Postfix ниже). Сбрасываем кэш камеры на старте — другой экран мог сменить
            // активную камеру/вернуть ей исходный fov между показами.
            _previewCamera = null;

            // Убираем кнопку "раздеть" ("__fullyEquipped" toggle) — Стасян считает, что она тут не нужна,
            // показываем только полностью экипированного бойца. Сам toggle — часть UI-кнопки где-то в
            // иерархии; раз явного поля на саму кнопку нет, просто держим состояние принудительно "одет"
            // через Update_Postfix (на случай если где-то переключится) и прячем сам визуальный переключатель,
            // если найдём его по компонентам Toggle/Button в детях.
            HideUndressToggle(__instance.transform);
            DumpHeaderBarSiblings(__instance);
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
    // и вбок и обрезается рамкой превью. Нашли через дамп камер сцены настоящую камеру превью —
    // "Camera_inventory" (та единственная, что activeInHierarchy=true и рендерит в свою RenderTexture,
    // дистанция до модели ~0.5 — явно она). Зумим через fieldOfView (сужаем угол обзора — как
    // телеобъектив), а не физическим приближением камеры — с такой короткой дистанции легко
    // провалиться сквозь меш персонажа.
    private static Camera _previewCamera;
    private static float _previewCameraOriginalFov;
    private static Vector3 _previewCameraOriginalLocalPos;
    private const float MinFov = 8f; // максимальное приближение
    private const float FovZoomSpeed = 2.5f;

    // Стасян уточнил: приближать нужно к ВЕРХНЕЙ части фигуры (голова/броник/шлем) — штаны не трогаем.
    // Простое сужение fov крутит камеру вокруг её исходной оптической оси, а та целится примерно
    // в пояс (родной кадр — вся фигура целиком, значит центр кадра — где-то на поясе/бёдрах).
    // Поэтому вместе с сужением fov дополнительно поднимаем камеру по мировому "вверх" —
    // чем сильнее зум, тем выше точка, на которую целится центр кадра.
    private const float UpOffsetAtMaxZoom = 0.35f;

    private static Camera FindPreviewCamera()
    {
        var cameras = Camera.allCameras; // только активные камеры — дешевле, чем FindObjectsOfType(true)
        for (int i = 0; i < cameras.Length; i++)
        {
            var cam = cameras[i];
            if (cam == null) continue;
            if (cam.gameObject.name != "Camera_inventory") continue;
            if (cam.targetTexture == null) continue;
            if (!cam.gameObject.activeInHierarchy) continue;
            return cam;
        }

        return null;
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
            if (_previewCamera == null)
            {
                _previewCamera = FindPreviewCamera();
                if (_previewCamera != null)
                {
                    _previewCameraOriginalFov = _previewCamera.fieldOfView;
                    _previewCameraOriginalLocalPos = _previewCamera.transform.localPosition;
                    Plugin.Logger.LogInfo(
                        $"TailorTrader PROBE: камера превью найдена, исходный fov={_previewCameraOriginalFov}, localPos={_previewCameraOriginalLocalPos}");
                }
            }

            if (_previewCamera == null || !__instance._isOverPlayerModel)
            {
                return;
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Approximately(scroll, 0f))
            {
                return;
            }

            // Скролл вверх (scroll > 0) — приближение (меньше fov), вниз — отдаление, но не дальше
            // исходного обзора (чтобы не отдалить дальше, чем родной вид "вся фигура целиком").
            float newFov = Mathf.Clamp(
                _previewCamera.fieldOfView - scroll * FovZoomSpeed,
                MinFov,
                _previewCameraOriginalFov);
            _previewCamera.fieldOfView = newFov;

            // 0 — полностью отдалено (родной кадр, вся фигура), 1 — максимально приближено.
            // Поднимаем камеру по мировому Y пропорционально этому, чтобы в кадре оказался
            // верх тела (голова/броник), а не пояс/штаны.
            float zoomT = Mathf.InverseLerp(_previewCameraOriginalFov, MinFov, newFov);
            var pos = _previewCameraOriginalLocalPos;
            // ВАЖНО: эмпирически знак оказался обратным — Стасян подтвердил, что "+" целится в пах
            // (камера, судя по всему, смотрит под углом вниз, и подъём камеры при неизменном угле
            // лишь опускает точку прицела на теле ниже). Поэтому здесь "-", а не "+".
            pos.y -= zoomT * UpOffsetAtMaxZoom;
            _previewCamera.transform.localPosition = pos;
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: Update_Postfix (zoom) упал: {e}");
        }
    }

    // Возвращаем камере её исходный fov при закрытии экрана Маши — "Camera_inventory" переиспользуется
    // и другими экранами инвентаря, нельзя оставлять её суженной навсегда.
    [HarmonyPatch(typeof(TacticalClothingView), nameof(TacticalClothingView.Close))]
    [HarmonyPostfix]
    public static void Close_Postfix(TacticalClothingView __instance)
    {
        try
        {
            if (_previewCamera != null)
            {
                _previewCamera.fieldOfView = _previewCameraOriginalFov;
                _previewCamera.transform.localPosition = _previewCameraOriginalLocalPos;
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: Close_Postfix (zoom restore) упал: {e}");
        }
        finally
        {
            _previewCamera = null;
        }
    }

    // Поиск по ключевым словам среди 594 трансформов ничего не дал — значит кнопка названа
    // непредсказуемо (как и сами BEAR/USEC-иконки, которые тоже вряд ли содержат "bear"/"usec"
    // в имени GameObject-а). Она на том же ряду, что и _filterOffersDropdown (видно по скриншотам —
    // обе иконки и дропдаун "Все" в одном горизонтальном ряду в правом верхнем углу списка).
    // Берём родителя дропдауна и выводим ВСЕХ его прямых детей с компонентами — так опознаем точно.
    private static void DumpHeaderBarSiblings(TacticalClothingView instance)
    {
        try
        {
            var dropdown = instance._filterOffersDropdown;
            if (dropdown == null)
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: DumpHeaderBarSiblings — _filterOffersDropdown == null");
                return;
            }

            var parent = dropdown.transform.parent;
            if (parent == null)
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: DumpHeaderBarSiblings — у дропдауна нет родителя");
                return;
            }

            Plugin.Logger.LogInfo($"TailorTrader PROBE: ряд с фильтром — родитель=\"{parent.name}\", прямых детей: {parent.childCount}");
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                var comps = child.GetComponents<Component>().Select(c => c == null ? "null" : c.GetType().Name);
                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE:   сосед[{i}] GameObject=\"{child.name}\" activeSelf={child.gameObject.activeSelf} компоненты=[{string.Join(", ", comps)}]");
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: DumpHeaderBarSiblings упал: {e}");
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

            // Ни одной подходящей кнопки среди Button/Toggle не нашлось — значит "раздеть" сделана
            // не этими компонентами (может быть просто Image с EventTrigger/IPointerClickHandler,
            // как у иконок фильтра BEAR/USEC). Ищем по ИМЕНИ объекта среди ВСЕХ трансформов экрана
            // и для совпадений выводим полный список компонентов на них — так опознаем механизм.
            string[] keywords = { "full", "equip", "undress", "naked", "strip", "body", "nake", "gear" };
            var allTransforms = root.GetComponentsInChildren<Transform>(true);
            Plugin.Logger.LogInfo($"TailorTrader PROBE: всего трансформов в экране: {allTransforms.Length}, ищу по ключевым словам...");
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var t = allTransforms[i];
                if (t == null) continue;
                string lname = t.gameObject.name.ToLowerInvariant();

                bool match = false;
                foreach (var kw in keywords)
                {
                    if (lname.Contains(kw)) { match = true; break; }
                }
                if (!match) continue;

                var comps = t.GetComponents<Component>();
                var compNames = comps.Select(c => c == null ? "null" : c.GetType().Name);
                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE:   [по имени] GameObject=\"{t.gameObject.name}\" activeSelf={t.gameObject.activeSelf} компоненты=[{string.Join(", ", compNames)}]");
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
