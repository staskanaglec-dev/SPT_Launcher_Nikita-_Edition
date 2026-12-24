using System.Linq;
using EFT;
using EFT.Achievements;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.Trading;
using EFT.UI;
using HarmonyLib;
using TMPro;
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
        // ДИАГНОСТИКА: проверяем сам факт вызова Show() при переключении между вкладками торговцев.
        Plugin.Logger.LogInfo(
            $"TailorTrader PROBE: Show_Postfix СРАБОТАЛ (trader={trader?.Id ?? "null"}). _previewCamera(кэш)={(_previewCamera == null ? "null" : "не null")}");

        // ВАЖНО: этот экран (TacticalClothingView) общий для ВСЕХ торговцев — Show() вызывается
        // заново при переключении между вкладками/торговцами, а Close() при этом не всегда успевает
        // отработать (если юнити просто подменяет контент того же объекта). Поэтому расширение
        // PlayerModelPreview и зум камеры, применённые на экране Маши, могут "утечь" на экран
        // другого торговца (подтвердил Стасян скриншотом Барахольщика). Чтобы так не было —
        // откатываем их БЕЗУСЛОВНО на КАЖДОМ Show(), для любого торговца, ДО проверки "это Маша?".
        RestoreCameraAndPanelWidenIfNeeded();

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

            // Запоминаем именно ЭТОТ inventoryController и profile — нужны позже (RMB-обработчик и
            // Close_Postfix) для SetWeaponRemovedFromInventory И для повторного вызова настоящего
            // playerModelView.Show(...) (см. комментарий у места использования в Update_Postfix —
            // ShowPreview() оказался лёгким переключателем видимости, а НЕ полной пересборкой из
            // актуальных данных инвентаря, поэтому обычный ShowPreview() не видит изменение слота).
            _inventoryControllerForWeapon = inventoryController;
            _profileForWeapon = profile;

            // PlayerModelView.Show(...) асинхронный (грузит бандлы и строит модель не мгновенно) —
            // дожидаемся реального завершения, прежде чем лезть в рендереры, иначе их ещё не будет.
            // ПОСЛЕДНИЙ параметр — animateWeapon. Был false — из-за этого PlayerModelView.ModelPlayerPoser
            // (MenuPlayerPoser, нужен для DropWeapon()/IdleReady(), см. TryApplyWeaponPose) не создаётся
            // вообще (лог подтвердил: "ModelPlayerPoser == null"). Включаем true, чтобы поза при скрытии
            // оружия по ПКМ реально менялась — если появится лишняя анимация (покачивание и т.п.),
            // будем разбираться отдельно.
            await playerModelView.Show(profile, inventoryController, null, 0f, null, true);

            Plugin.Logger.LogInfo("TailorTrader PROBE: PlayerModelView.Show() завершился — это та самая ВИДИМАЯ модель. Перебираю рендереры внутри неё...");
            DumpVisibleModelRenderers(playerModelView.transform);

            // Нашли настоящий шлем: обычный (не skinned) MeshRenderer "item_equipment_helmet_crye_airframe_LOD0/1"
            // со своим материалом — отдельно от головы персонажа. Красим его в тестовую текстуру cyber.png,
            // чтобы проверить весь путь целиком именно на видимом превью в "Услугах". Одноразовый вызов
            // ЗДЕСЬ почти всегда ловит момент, когда рендереров ещё 0 (та же гонка состояний, что была
            // у прицела зума, — лог это подтвердил: за всю сессию ни разу не было "текстура применена",
            // только "ни один рендерер airframe-шлема не найден"). Поэтому убрали отсюда — применяем
            // теперь надёжно, с повтором по кадрам, в Update_Postfix (см. _helmetTextureApplied там же).

            // Вращение (XCoordRotation/_rotator) — родное, уже работает само по себе (подтвердил Стасян).
            // Камера/панели уже откачены выше, в RestoreCameraAndPanelWidenIfNeeded() — сбрасываем
            // только кэш камеры, чтобы Update_Postfix заново нашёл её и закэшировал СВЕЖИЙ (не
            // испорченный) fov/поворот именно для этого открытия экрана Маши.
            _previewCamera = null;

            // Убираем кнопку "раздеть" ("__fullyEquipped" toggle) — Стасян считает, что она тут не нужна,
            // показываем только полностью экипированного бойца. Сам toggle — часть UI-кнопки где-то в
            // иерархии; раз явного поля на саму кнопку нет, просто держим состояние принудительно "одет"
            // через Update_Postfix (на случай если где-то переключится) и прячем сам визуальный переключатель,
            // если найдём его по компонентам Toggle/Button в детях.
            HideUndressToggle(__instance.transform);
            DumpHeaderBarSiblings(__instance);

            // РАЗГАДКА предыдущей "поломки": ни __instance.transform, ни
            // _filterOffersDropdown.transform.parent НЕ ведут к настоящему корню с прямыми детьми
            // Header/Preview/PlayerModelPreview/Lists/Control (_filterOffersDropdown.transform.parent
            // указывает на узел "Header", а не на сам корень — проверено логом). Единственный
            // надёжный путь — через сам RawImage превью (по его targetTexture), а он находится
            // только когда камера уже найдена, в Update_Postfix. Поэтому расширение и дамп панелей
            // теперь вызываются оттуда (см. DumpPreviewRawImage/_panelFixApplied), а не здесь.
            _panelFixApplied = false;
            // Клон строки-кнопки списка услуг — свежий при каждом открытии экрана, переименовываем
            // заново (см. комментарий у _rowSearchDone в Update_Postfix).
            _rowSearchDone = false;
            // Прицел зума на шлем — модель иногда ещё не загружена к этому моменту (лог подтвердил:
            // "рендереров внутри: 0" сразу после await Show()), поэтому ищем не один раз здесь, а
            // каждый кадр в Update_Postfix, пока не найдём (см. _helmetSearchDone там же).
            _helmetSearchDone = false;
            // Тестовая текстура шлема — та же история: применяем не один раз здесь (см. выше), а
            // повторно по кадрам в Update_Postfix, пока не получится (см. _helmetTextureApplied там же).
            _helmetTextureApplied = false;
            // "Weapon_root" (для скрытия оружия по ПКМ) — тоже свежий поиск при каждом открытии
            // экрана, и оружие должно начинаться ВИДИМЫМ при каждом новом открытии.
            _weaponRootSearchDone = false;
            _weaponRootForHiding = null;
            _weaponRootCandidateCount = 0;
            _weaponHiddenForMasha = false;
            // Свежее открытие экрана — оружие ещё никуда не убиралось в эту сессию (на всякий
            // случай сбрасываем, хотя Close_Postfix и так должен был это сделать на выходе).
            _savedPrimaryWeaponItem = null;
            _savedSecondaryWeaponItem = null;
            _weaponSlotsEmptied = false;
            // Свежее открытие — сбрасываем отслеживание мыши для ручного привода вращения,
            // чтобы первый кадр не посчитал огромную дельту от позиции курсора из прошлой сессии.
            _lastMousePosForManualRotation = null;
            // Свежее открытие — камера должна начинаться с исходного (ванильного) угла обзора,
            // а не с того, что осталось от прошлого визита к Маше.
            _cameraOrbitYawDegrees = 0f;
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
    private static Quaternion _previewCameraOriginalLocalRot;
    // Та же защита от бага "перезаписали исходное значение уже изменённым", что и для
    // _previewRect/_previewFrameRect ниже: запоминаем, ДЛЯ КАКОЙ камеры уже закэшированы
    // Original*-поля, и не перезаписываем их повторно для той же самой камеры, даже если
    // _previewCamera успел обнулиться по какой-то другой причине, пока реального отката не было.
    private static Camera _previewCameraOriginalCapturedFor;
    private const float MinFov = 8f; // максимальное приближение
    private const float FovZoomSpeed = 2.5f;

    // true, когда расширение PlayerModelPreview/дамп панелей уже выполнены для текущего открытия
    // экрана (сбрасывается в Show_Postfix, выполняется один раз в Update_Postfix, когда настоящий
    // корень Header/Preview/PlayerModelPreview/Lists/Control найден через RawImage).
    private static bool _panelFixApplied;

    // Диагностика: ищет кнопку-строку списка "Услуги" с текстом "Тактическая одежда" — сбрасывается
    // в Show_Postfix, выполняется один раз в Update_Postfix (на Show() объект ещё не готов).
    private static bool _rowSearchDone;

    // Повторный поиск шлема для прицела зума, пока не найдём — см. комментарий у места сброса
    // (Show_Postfix) и у места использования (Update_Postfix).
    private static bool _helmetSearchDone;
    private static bool _helmetTextureApplied;

    // Диагностика бага "ПКМ прячет экипировку" — см. комментарий у места использования ниже.
    private static bool _lastFullyEquippedProbe = true;

    // Шаг 2 (независимо от отката экипировки выше): переключается по ПКМ, пока не находим и не
    // прячем реальный рендерер оружия — см. комментарий у места использования.
    internal static bool _weaponHiddenForMasha;

    // Вращение модели ломается после скрытия оружия через playerModelView.Show() в обход
    // полного TacticalClothingView.Show(). Предыдущие попытки чинить — см. историю git
    // (переинициализация _rotator, повторный вызов полного Show(), ручной SetRotation()
    // без/с принудительным применением transform — обе провалились, см. комментарий в
    // Update_Postfix). Текущий подход (3-я попытка) — вместо вращения модели крутим камеру
    // по орбите вокруг неё (подсмотрено в стороннем моде ImprovedCustomizationUI).
    private static Vector3? _lastMousePosForManualRotation;

    // Градусов поворота камеры по орбите на 1 пиксель движения мыши. Взято как отправная
    // точка из реализации стороннего мода ImprovedCustomizationUI (PreviewCamera.OnFreeLookDrag:
    // _yaw += delta.x * 0.3f) — там тот же сценарий (вращение превью персонажа мышью), так что
    // их подобранная чувствительность — разумная стартовая точка. Можно подправить после теста.
    private const float CameraOrbitDegreesPerPixel = 0.3f;

    // Накопленный угол орбиты камеры (наша замена сломанного вращения модели). Копится от
    // перетаскивания мышью, применяется АБСОЛЮТНО (не инкрементально) к исходным локальным
    // pos/rot камеры каждый кадр — см. комментарий в Update_Postfix. Сбрасывается в 0 только
    // при свежем открытии экрана Маши (Show_Postfix), НЕ сбрасывается при ПКМ/смене оружия —
    // так что в отличие от ванильного вращения угол обзора переживает переключение оружия.
    private static float _cameraOrbitYawDegrees;

    // Во сколько раз увеличиваем горизонтальный радиус орбиты относительно исходного (0.49 —
    // подобран под фронтальный кадр, см. комментарий в Update_Postfix). 2.2 — отправная точка,
    // можно подправить после теста (больше — камера на боковых углах дальше от модели, "безопаснее",
    // но весь кадр при повороте немного отъезжает назад/меняет масштаб).
    private const float CameraOrbitRadiusMultiplier = 2.2f;

    // Throttle для диагностического лога орбиты камеры (см. Update_Postfix) — чтобы не спамить
    // лог каждый кадр, пишем не чаще раза в ~0.5с.
    private static float _lastCameraOrbitDiagLogTime = -999f;

    // Нашли по логу (путь до receiver-меша "weapon_tochmash_sr3m_9x39_LOD0"): весь ствол со всеми
    // модами (прицел/глушитель/приклад/магазин/цевье и т.д.) висит одним поддеревом под объектом
    // "Weapon_root" — это ОБЩЕЕ имя узла оружейного рига (не завязано на конкретную модель оружия,
    // в отличие от родителя "..._container(Clone)", чьё имя зависит от id предмета), поэтому прячем
    // именно его одним SetActive, а не десятки отдельных рендереров по отдельности.
    private static Transform _weaponRootForHiding;
    private static bool _weaponRootSearchDone;
    private static int _weaponRootCandidateCount;

    private static bool FindWeaponRootForHiding(Transform root)
    {
        try
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t != null && t.name == "Weapon_root")
                {
                    // ДИАГНОСТИКА: Стасян сказал, что скрытие не сработало визуально, хотя SetActive
                    // вызывается без ошибок — подозреваю, что "Weapon_root" не единственный в иерархии
                    // (например, у вторички/холодного оружия тоже может быть узел с таким же именем),
                    // и мы хватаем не тот. Считаем ВСЕ совпадения и логируем полный путь + сколько
                    // Renderer-ов внутри каждого — чтобы понять, который из них реально видимый.
                    var path = new System.Text.StringBuilder(t.name);
                    var p = t.parent;
                    while (p != null && p != root)
                    {
                        path.Insert(0, p.name + "/");
                        p = p.parent;
                    }
                    int rendererCount = t.GetComponentsInChildren<Renderer>(true).Length;
                    Plugin.Logger.LogInfo(
                        $"TailorTrader PROBE: [оружие] кандидат \"Weapon_root\" #{_weaponRootCandidateCount}: путь=\"{path}\" рендереров внутри={rendererCount} activeSelf={t.gameObject.activeSelf}");
                    _weaponRootCandidateCount++;

                    // Берём ПЕРВЫЙ попавшийся с хотя бы одним рендерером внутри (холостой/пустой узел
                    // пропускаем) — пока не найдём лучший критерий, это разумное приближение к "тому
                    // оружию, которое реально видно в руках".
                    if (rendererCount > 0 && _weaponRootForHiding == null)
                    {
                        _weaponRootForHiding = t;
                    }
                }
            }

            if (_weaponRootForHiding != null)
            {
                Plugin.Logger.LogInfo("TailorTrader PROBE: [оружие] буду прятать/показывать выбранный кандидат целиком.");
                return true;
            }
            return false;
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: FindWeaponRootForHiding упал: {e}");
            return false;
        }
    }

    // Применяет текущее состояние _weaponHiddenForMasha к закэшированному "Weapon_root" — вызывается
    // и сразу по нажатию ПКМ (пока кэш ещё свежий), и как только поиск выше только что нашёл его
    // заново после пересборки модели (ShowPreview()) — чтобы состояние "спрятано" не терялось.
    private static void ApplyWeaponHiddenState()
    {
        if (_weaponRootForHiding == null) return;
        try
        {
            _weaponRootForHiding.gameObject.SetActive(!_weaponHiddenForMasha);
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: ApplyWeaponHiddenState упал: {e}");
        }
    }

    // Нашли через /tmp/metadump (поиск по "PlayerModelView"/"MenuPlayerPoser"): скрытие рендерера
    // оружия НЕ трогает позу — руки/плечи остаются в позе "держу оружие", просто сам ствол невидим
    // (Стасян прислал скриншот — именно так и выглядело). За позу отдельно отвечает
    // PlayerModelView.ModelPlayerPoser (MenuPlayerPoser), у него есть ГОТОВЫЕ методы: DropWeapon()
    // ("уронить" оружие — поза без оружия в руках, именно то, что нужно для скрытия) и IdleReady()
    // (поза "наготове" с оружием — пробуем её для возврата позы при показе оружия обратно).
    private static void TryApplyWeaponPose(TacticalClothingView instance, bool hidden)
    {
        try
        {
            var pmv = instance._playerModelView;
            if (pmv == null) return;
            var poser = pmv.ModelPlayerPoser;
            if (poser == null)
            {
                // Свойство ModelPlayerPoser пустое даже при animateWeapon=true — похоже, поле
                // просто не записывается в этом экране. Ищем сам компонент MenuPlayerPoser
                // напрямую по иерархии модели — может, он там есть, просто не присвоен в поле.
                poser = pmv.GetComponentInChildren<MenuPlayerPoser>(true);
                if (poser == null)
                {
                    Plugin.Logger.LogWarning("TailorTrader PROBE: [оружие] MenuPlayerPoser не найден ни через свойство, ни через GetComponentInChildren — этот экран его, похоже, вообще не создаёт.");
                    return;
                }
                Plugin.Logger.LogInfo("TailorTrader PROBE: [оружие] MenuPlayerPoser найден напрямую через GetComponentInChildren (свойство было пустым).");
            }

            if (hidden)
            {
                poser.DropWeapon();
                Plugin.Logger.LogInfo("TailorTrader PROBE: [оружие] poser.DropWeapon() вызван — руки должны расслабиться, без хвата оружия.");
            }
            else
            {
                poser.IdleReady();
                Plugin.Logger.LogInfo("TailorTrader PROBE: [оружие] poser.IdleReady() вызван — пробуем вернуть позу удержания оружия.");
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: TryApplyWeaponPose(hidden={hidden}) упал: {e}");
        }
    }

    // ПРАВИЛЬНОЕ решение (вместо прятать рендерер руками): Стасян сам снял оружие в инвентаре и
    // показал скриншотом — поза САМА становится расслабленной, когда в данных инвентаря реально
    // нет оружия в руках. Через /tmp/metadump нашли родной, уже существующий в игре механизм именно
    // для "скрыть слот экипировки, не трогая сам предмет": EFT.InventoryLogic.InventoryController
    // имеет СТАТИЧЕСКИЕ поля _hiddenFromSelf/_hiddenFromOthers (массив EquipmentSlot) и методы
    // IsAllowedToSeeSlot/IsAllowedToSeeEquipmentSlot, которые их читают — судя по названию, это и
    // есть штатный способ сказать "не показывай этот слот", используемый самой игрой (например,
    // для скрытия чего-то от первого лица). Добавляем/убираем EquipmentSlot.FirstPrimaryWeapon
    // (и SecondPrimaryWeapon — если вторичное оружие тоже есть) в этот список ПЕРЕД пересборкой
    // модели — реальный предмет в инвентаре не трогаем вообще, только видимость для построителя.
    // ВАЖНО: поле статическое (общее на все инстансы) — обязательно восстанавливаем при закрытии
    // экрана (см. Close_Postfix), чтобы не оставить оружие скрытым где-то ещё в игре.
    // ПРОВЕРЕНО И ОПРОВЕРГНУТО (2026-12-24, скриншот Стасяна после чистого теста без старого
    // SetActive-дублирования): _hiddenFromSelf НИКАК не влияет на построение превью-модели в этом
    // экране — оружие остаётся видимым, как ни в чём не бывало. Судя по всему, это поле читается
    // где-то в другом месте (например, в рендере от первого лица в рейде), а не в PlayerModelView.Show().
    // Оставляем метод как есть (вдруг пригодится), но БОЛЬШЕ НЕ ВЫЗЫВАЕМ его в рабочей логике —
    // см. SetWeaponRemovedFromInventory ниже, настоящее решение.
    private static void SetWeaponHiddenFromSelf(bool hidden)
    {
        try
        {
            var current = InventoryController._hiddenFromSelf;
            var list = new System.Collections.Generic.List<EquipmentSlot>();
            if (current != null)
            {
                for (int i = 0; i < current.Length; i++)
                {
                    list.Add(current[i]);
                }
            }

            bool changed = false;
            foreach (var slot in new[] { EquipmentSlot.FirstPrimaryWeapon, EquipmentSlot.SecondPrimaryWeapon })
            {
                bool contains = list.Contains(slot);
                if (hidden && !contains)
                {
                    list.Add(slot);
                    changed = true;
                }
                else if (!hidden && contains)
                {
                    list.Remove(slot);
                    changed = true;
                }
            }

            if (!changed)
            {
                return;
            }

            InventoryController._hiddenFromSelf = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<EquipmentSlot>(list.ToArray());
            Plugin.Logger.LogInfo(
                $"TailorTrader PROBE: [оружие] InventoryController._hiddenFromSelf обновлён: hidden={hidden}, теперь внутри {list.Count} слотов.");
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: SetWeaponHiddenFromSelf({hidden}) упал: {e}");
        }
    }

    // НАСТОЯЩЕЕ решение (после того как _hiddenFromSelf оказался пустышкой для этого экрана):
    // найдено через metadump (CompoundItem.get_Slots() / EFT.InventoryLogic.Inventory.get_Equipment()
    // / EFT.InventoryLogic.Slot.ChangeContainedItemDirectly(Item)) — у Inventory.Equipment (сам он
    // тоже CompoundItem) есть реальные Slot-ы оружейных слотов ("FirstPrimaryWeapon"/
    // "SecondPrimaryWeapon" — те же строки, что и в EquipmentSlot enum). Slot.ChangeContainedItemDirectly
    // МЕНЯЕТ СОДЕРЖИМОЕ САМОГО СЛОТА напрямую (не через обычный Add/RemoveItem с валидацией), но сам
    // Item никуда не девается — только ссылка в слоте временно убирается. Запоминаем реальный Item,
    // ставим слот в null (ПЕРЕД ShowPreview()), а при возврате кладём ТОТ ЖЕ Item обратно в ТОТ ЖЕ
    // слот тем же методом. ВАЖНО (риск, который Стасян принял сознательно): это настоящие данные
    // инвентаря профиля, не просто визуальный флаг — поэтому обязательно восстанавливаем ПРИ ЛЮБОМ
    // закрытии экрана (см. Close_Postfix), и стараемся не оставлять слоты пустыми дольше, чем нужно
    // для одного ShowPreview().
    private static InventoryController _inventoryControllerForWeapon;
    private static Profile _profileForWeapon;
    private static Item _savedPrimaryWeaponItem;
    private static Item _savedSecondaryWeaponItem;
    private static bool _weaponSlotsEmptied;

    private static Slot FindEquipmentSlotByName(InventoryController inventoryController, string slotName)
    {
        try
        {
            var equipment = inventoryController?.Inventory?.Equipment;
            if (equipment == null)
            {
                return null;
            }

            foreach (var slot in equipment.Slots)
            {
                if (slot != null && slot.ID == slotName)
                {
                    return slot;
                }
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: [оружие] FindEquipmentSlotByName(\"{slotName}\") упал: {e}");
        }

        return null;
    }

    private static void SetWeaponRemovedFromInventory(bool hidden)
    {
        try
        {
            if (_inventoryControllerForWeapon == null)
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: [оружие] SetWeaponRemovedFromInventory — _inventoryControllerForWeapon == null, нечего менять.");
                return;
            }

            if (hidden)
            {
                if (_weaponSlotsEmptied)
                {
                    return; // уже убрано — не трогаем повторно (например, двойной вызов за один кадр)
                }

                var primarySlot = FindEquipmentSlotByName(_inventoryControllerForWeapon, "FirstPrimaryWeapon");
                var secondarySlot = FindEquipmentSlotByName(_inventoryControllerForWeapon, "SecondPrimaryWeapon");

                _savedPrimaryWeaponItem = primarySlot?.ContainedItem;
                _savedSecondaryWeaponItem = secondarySlot?.ContainedItem;

                if (_savedPrimaryWeaponItem != null)
                {
                    primarySlot.ChangeContainedItemDirectly(null);
                }

                if (_savedSecondaryWeaponItem != null)
                {
                    secondarySlot.ChangeContainedItemDirectly(null);
                }

                _weaponSlotsEmptied = true;
                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE: [оружие] убрал предмет из слотов напрямую (без удаления из инвентаря): primary={(_savedPrimaryWeaponItem != null ? "найден" : "пусто")}, secondary={(_savedSecondaryWeaponItem != null ? "найден" : "пусто")}.");
            }
            else
            {
                if (!_weaponSlotsEmptied)
                {
                    return; // нечего восстанавливать
                }

                var primarySlot = FindEquipmentSlotByName(_inventoryControllerForWeapon, "FirstPrimaryWeapon");
                var secondarySlot = FindEquipmentSlotByName(_inventoryControllerForWeapon, "SecondPrimaryWeapon");

                if (_savedPrimaryWeaponItem != null && primarySlot != null)
                {
                    primarySlot.ChangeContainedItemDirectly(_savedPrimaryWeaponItem);
                }

                if (_savedSecondaryWeaponItem != null && secondarySlot != null)
                {
                    secondarySlot.ChangeContainedItemDirectly(_savedSecondaryWeaponItem);
                }

                Plugin.Logger.LogInfo("TailorTrader PROBE: [оружие] вернул предмет(ы) обратно в слот(ы).");
                _savedPrimaryWeaponItem = null;
                _savedSecondaryWeaponItem = null;
                _weaponSlotsEmptied = false;
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: SetWeaponRemovedFromInventory({hidden}) упал: {e}");
        }
    }

    // ШАГ 2 решения: меняем слот (SetWeaponRemovedFromInventory), ПОТОМ заново вызываем НАСТОЯЩИЙ
    // playerModelView.Show(profile, inventoryController, ...) — не ShowPreview() (который, судя по
    // логу, не подхватывает изменение слота — похоже, просто переключает видимость уже готовых
    // объектов по _fullyEquipped, а не строит модель заново из живых данных). async void — тот же
    // паттерн, что и Show_Postfix: вызывается "выстрелил и забыл" из синхронного Update_Postfix.
    private static async void RebuildModelAfterWeaponToggle(TacticalClothingView instance, bool hidden)
    {
        try
        {
            var playerModelView = instance._playerModelView;
            if (playerModelView == null || _profileForWeapon == null || _inventoryControllerForWeapon == null)
            {
                Plugin.Logger.LogWarning(
                    "TailorTrader PROBE: [оружие] RebuildModelAfterWeaponToggle — не хватает данных (playerModelView/profile/inventoryController) для повторного Show().");
                return;
            }

            // Запоминаем текущий угол поворота модели ДО пересборки — Стасян сам вращал модель
            // мышкой, и это надо сохранить (иначе после пересборки она станет лицом в исходное
            // положение, что тоже было бы странно, хоть и не так заметно, как остановка вращения).
            var rotator = instance._rotator;
            float savedYaw = rotator != null ? rotator.CurrentYaw : 0f;

            SetWeaponRemovedFromInventory(hidden);

            await playerModelView.Show(_profileForWeapon, _inventoryControllerForWeapon, null, 0f, null, true);
            Plugin.Logger.LogInfo(
                $"TailorTrader PROBE: [оружие] повторный playerModelView.Show() завершился (hidden={hidden}) — модель должна быть по-настоящему пересобрана с учётом изменённого слота.");

            // НАЙДЕННЫЙ БАГ (Стасян заметил: "модель перестала крутиться" после ПКМ): вращение
            // мышкой обеспечивает EFT.Utilities.XCoordRotation (__instance._rotator) — он кэширует
            // Transform модели ОДИН РАЗ через Init(Transform), и эта привязка вызывается только
            // ВНУТРИ ванильного TacticalClothingView.Show(), которое мы тут в обход вызываем не
            // через него, а напрямую через playerModelView.Show(). Из-за этого _rotator остаётся
            // привязан к УЖЕ уничтоженному transform-у предыдущей сборки модели. Чиним вручную —
            // переинициализируем _rotator на свежий playerModelView.transform и возвращаем
            // сохранённый угол поворота.
            try
            {
                if (rotator != null)
                {
                    rotator.Init(playerModelView.transform);
                    rotator.SetRotation(savedYaw);
                    Plugin.Logger.LogInfo(
                        $"TailorTrader PROBE: [оружие] _rotator переинициализирован на свежий transform модели, угол восстановлен (yaw={savedYaw}).");
                }
                else
                {
                    Plugin.Logger.LogWarning("TailorTrader PROBE: [оружие] __instance._rotator == null — нечего переинициализировать.");
                }
            }
            catch (System.Exception e)
            {
                Plugin.Logger.LogError($"TailorTrader PROBE: [оружие] переинициализация _rotator упала: {e}");
            }

            // Диагностика подтвердила: после ЭТОЙ пересборки родное вращение мышкой ломается
            // (см. комментарий у объявления полей выше) и починить его без декомпиляции
            // IL2CPP-тел методов не вышло. Стасян решил оставить как есть — поза без оружия
            // важнее, чем вращение, пока оно спрятано.

            // Полная пересборка через Show() создаёт НОВЫЕ рендереры — все закэшированные ссылки с
            // прошлой сборки (шлем для прицела, текстура шлема, Weapon_root) теперь смотрят на
            // уничтоженные объекты. Ищем всё заново, как и после обычного открытия экрана.
            _helmetSearchDone = false;
            _helmetTextureApplied = false;
            _weaponRootSearchDone = false;
            _weaponRootCandidateCount = 0;
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: RebuildModelAfterWeaponToggle(hidden={hidden}) упал: {e}");
        }
    }

    // Стасян попросил: на вкладках ЛЮБОГО другого торговца (не Маши) модель игрока стоит
    // по центру и перекрывает список "Верх"/"Низ" (раньше, судя по его словам, стояла сбоку).
    // Это НЕ связано с зумом/расширением Маши (подтверждено логом — к моменту переключения они
    // уже были откачены). Сдвигаем камеру ВПРАВО (чтобы персонаж на экране сместился ВЛЕВО) —
    // отдельно от зум-логики Маши, своим кэшем, чтобы не мешать её системе восстановления.
    private static bool _otherTraderShiftApplied;
    private static Vector3 _otherTraderShiftOriginalPos;
    private const float OtherTraderRightShift = 1.2f; // метры; подобрано Стасяном на глаз (1.0 мало, 1.3 многовато)

    // Стасян уточнил: приближать нужно к ВЕРХНЕЙ части фигуры (голова/броник/шлем) — штаны не трогаем.
    // ПЕРВАЯ ПОПЫТКА (линейный сдвиг камеры по Y пропорционально зуму) оказалась НЕНАДЁЖНОЙ:
    // на таком коротком расстоянии до модели (~0.5) сужение fov само по себе резко увеличивает
    // чувствительность картинки к позиции камеры — один и тот же сдвиг по Y даёт разный результат
    // на разных уровнях зума (линейно росший по Y сдвиг под конец "проскакивал" мимо груди к коленям).
    // Правильный способ — не двигать позицию, а ПОВОРАЧИВАТЬ камеру точно на мировую точку (центр
    // шлема, см. ApplyTestHelmetTexture/_helmetRendererForAim), плавно смешивая с исходным поворотом.
    // Так прицел всегда геометрически верный на любом уровне зума, а не подобран на глаз.
    private static MeshRenderer _helmetRendererForAim;

    // У Маши своя тема — "Бутик" дизайнерской одежды (не ванильная "Тактическая одежда"). Подменяем
    // заголовок экрана (Header/Title) напрямую в TextMeshProUGUI.text — LocalizedText переписывает
    // его только в OnEnable()/при смене языка игры (подтверждено дампом метаданных), НЕ каждый кадр,
    // так что ручная подмена спокойно держится, пока открыт экран. Та же защита от "залипания
    // исходного значения уже изменённым" (см. _previewRectOriginalCapturedFor-паттерн ниже и в
    // WidenPlayerModelPreview) — иначе рискуем один раз закэшировать "Бутик" как "исходное" и потом
    // никогда не вернуть ванильное название другим торговцам.
    private static TextMeshProUGUI _headerTitleText;
    private static string _headerTitleOriginalText;
    private const string MashaHeaderTitle = "Бутик";
    private const string MashaServiceRowTitle = "Дизайнерская Экипировка";

    // Стасян попросил скрыть у Маши (скриншот с зелёными рамками, 2026-12-24): подписи "Верх"/"Низ"
    // над колонками, переключатели стороны BEAR/USEC + разделитель + дропдаун "Все" + замок
    // (ExternalObtainButton — открывает покупку предмета "снаружи", когда он заблокирован), и
    // подсказки LMB/RMB снизу слева (весь "Control" — там по дампу только "Row"/"Row (1)", больше
    // ничего). Пути найдены дампом DumpPanelBackgrounds (см. лог: "Header" содержит Image/Title/
    // Spacer/Side/BearSideToggle/UsecSideToggle/Separator/Dropdown/ExternalObtainButton). Экран
    // общий для всех торговцев — та же история, что и с Header/Title: прячем только у Маши,
    // возвращаем видимость при уходе на другого трейдера.
    private static readonly string[] HideForMashaPaths =
    {
        "Header/Side",
        "Header/BearSideToggle",
        "Header/UsecSideToggle",
        "Header/Separator",
        "Header/Dropdown",
        "Header/ExternalObtainButton",
        "Control",
    };

    // "Lists/UpperBody/Title" и "Lists/LowerBody/Title" (угаданные по аналогии с Header/Title)
    // не существуют — лог подтвердил "не найден" для обоих. Вместо дальнейшего угадывания путей
    // ищем сами подписи "Верх"/"Низ" по ТЕКСТУ среди всех TextMeshProUGUI внутри viewRoot (так же,
    // как раньше нашли строку-кнопку списка услуг по тексту "Тактическая одежда") — надёжнее, чем
    // гадать иерархию вслепую.
    private static readonly string[] HideForMashaTexts = { "Верх", "Низ" };

    private static System.Collections.Generic.List<GameObject> _hiddenForMasha;

    private static void HideFilterAndHintsForMasha(Transform viewRoot)
    {
        if (_hiddenForMasha != null)
        {
            // Уже скрыто в эту сессию Маши — не ищем повторно каждый кадр.
            return;
        }

        var hidden = new System.Collections.Generic.List<GameObject>();
        try
        {
            foreach (var path in HideForMashaPaths)
            {
                var t = viewRoot.Find(path);
                if (t == null)
                {
                    Plugin.Logger.LogWarning($"TailorTrader PROBE: HideFilterAndHintsForMasha — \"{path}\" не найден.");
                    continue;
                }

                t.gameObject.SetActive(false);
                hidden.Add(t.gameObject);
                Plugin.Logger.LogInfo($"TailorTrader PROBE: скрыт для Маши \"{path}\".");
            }

            var allTexts = viewRoot.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true);
            foreach (var tmp in allTexts)
            {
                if (tmp == null || tmp.text == null)
                {
                    continue;
                }

                foreach (var wanted in HideForMashaTexts)
                {
                    if (tmp.text == wanted)
                    {
                        tmp.gameObject.SetActive(false);
                        hidden.Add(tmp.gameObject);
                        Plugin.Logger.LogInfo(
                            $"TailorTrader PROBE: скрыт для Маши подпись \"{wanted}\" (GameObject=\"{tmp.gameObject.name}\").");
                        break;
                    }
                }
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: HideFilterAndHintsForMasha упал: {e}");
        }

        _hiddenForMasha = hidden;
    }

    // Возвращает видимость всему, что спрятали для Маши — вызывается там же, где откатывается
    // заголовок (_headerTitleText), т.е. и при настоящем Close(), и при обнаружении смены трейдера.
    private static void RestoreHiddenForMashaIfNeeded()
    {
        if (_hiddenForMasha == null)
        {
            return;
        }

        foreach (var go in _hiddenForMasha)
        {
            if (go != null)
            {
                go.SetActive(true);
            }
        }

        Plugin.Logger.LogInfo("TailorTrader PROBE: видимость скрытых у Маши элементов (Верх/Низ, фильтр, Control) возвращена.");
        _hiddenForMasha = null;
    }

    private static RectTransform _previewRect;
    private static Vector2 _previewRectOriginalAnchorMax;
    private static int _previewRectOriginalSiblingIndex;
    // "Preview" (сосед[1] из дампа, sizeDelta=100x100) — отдельная панель/рамка-фон позади RawImage,
    // её тоже надо расширить, иначе будет видна старая узкая граница вокруг модели (подтвердил Стасян).
    private static RectTransform _previewFrameRect;
    private static Vector2 _previewFrameRectOriginalAnchorMax;
    // Стасян отметил скриншотом: и "Низ" справа, и наше предыдущее 0.65 всё ещё зажимали модель —
    // раз обе колонки товаров (Верх/Низ) сейчас пустые, занимаем почти всё доступное место справа
    // (левую панель со списком услуг трейдера НЕ трогаем — она общая для всех торговцев).
    private const float WidenedAnchorMaxX = 0.97f; // было 0.35

    // Ищем на "Lists" (и на "Preview" — рамке позади RawImage) собственные Image/RawImage-компоненты
    // (не размер, а именно ВИЗУАЛЬНЫЙ фон), которые теоретически можно выключить без изменения
    // RectTransform — это не тронет камеру, только уберёт видимую "коробку" по бокам.
    private static void DumpPanelBackgrounds(Transform viewRoot)
    {
        try
        {
            string[] names = { "Lists", "Preview", "UpperBody", "LowerBody", "Header", "Control" };
            foreach (var name in names)
            {
                var t = viewRoot.Find(name);
                if (t == null)
                {
                    Plugin.Logger.LogWarning($"TailorTrader PROBE: DumpPanelBackgrounds — \"{name}\" не найден прямым ребёнком.");
                    continue;
                }

                var comps = t.GetComponents<Component>().Select(c => c == null ? "null" : c.GetType().Name);
                Plugin.Logger.LogInfo($"TailorTrader PROBE:   \"{name}\" компоненты=[{string.Join(", ", comps)}]");

                // И у его прямых детей — вдруг фон висит на дочернем объекте (обычное дело для
                // "Panel/Background" паттерна).
                for (int i = 0; i < t.childCount; i++)
                {
                    var child = t.GetChild(i);
                    var childComps = child.GetComponents<Component>().Select(c => c == null ? "null" : c.GetType().Name);
                    Plugin.Logger.LogInfo($"TailorTrader PROBE:     ребёнок \"{name}/{child.name}\" компоненты=[{string.Join(", ", childComps)}]");
                }
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: DumpPanelBackgrounds упал: {e}");
        }
    }

    // Откатывает зум камеры и расширение PlayerModelPreview, если они остались включёнными с
    // ПРЕДЫДУЩЕГО открытия экрана — вызывается БЕЗУСЛОВНО в начале Show_Postfix, для любого
    // торговца. Это нужно потому, что TacticalClothingView — общий переиспользуемый экран для
    // ВСЕХ торговцев, а Close() не всегда успевает сработать при прямом переключении между ними
    // (подтверждено: расширение "утекло" на экран Барахольщика). В отличие от Close_Postfix, этот
    // метод не трогает _panelFixApplied — тот сам сбрасывается ниже в Show_Postfix только для Маши.
    private static void RestoreCameraAndPanelWidenIfNeeded()
    {
        try
        {
            if (_previewCamera != null)
            {
                _previewCamera.fieldOfView = _previewCameraOriginalFov;
                _previewCamera.transform.localPosition = _previewCameraOriginalLocalPos;
                _previewCamera.transform.localRotation = _previewCameraOriginalLocalRot;
                _previewCamera = null;
                // Настоящий откат произошёл — сбрасываем маркер "для какой камеры уже
                // закэшировано исходное", чтобы следующий заход на Машу (если это и правда новая
                // камера, например после смены сцены) мог заново честно закэшировать исходное.
                _previewCameraOriginalCapturedFor = null;
            }

            if (_previewRect != null)
            {
                var anchorMax = _previewRect.anchorMax;
                anchorMax.x = _previewRectOriginalAnchorMax.x;
                _previewRect.anchorMax = anchorMax;
                _previewRect.SetSiblingIndex(_previewRectOriginalSiblingIndex);
                _previewRect = null;
            }

            if (_previewFrameRect != null)
            {
                var frameAnchorMax = _previewFrameRect.anchorMax;
                frameAnchorMax.x = _previewFrameRectOriginalAnchorMax.x;
                _previewFrameRect.anchorMax = frameAnchorMax;
                _previewFrameRect = null;
            }

            if (_headerTitleText != null)
            {
                _headerTitleText.text = _headerTitleOriginalText;
                _headerTitleText = null;
            }

            RestoreHiddenForMashaIfNeeded();
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: RestoreCameraAndPanelWidenIfNeeded упал: {e}");
        }
    }

    // Переименовывает заголовок экрана ("Тактическая одежда" -> "Бутик") для Маши. Вызывается из
    // того же места и так же однократно за сессию, что и WidenPlayerModelPreview (см. _panelFixApplied
    // в Update_Postfix) — и с той же защитой от повторного захвата уже подменённого текста как
    // "исходного" (идентичный баг чуть не повторили бы здесь, не будь этой проверки).
    private static void RenameHeaderTitle(Transform viewRoot)
    {
        try
        {
            var header = viewRoot.Find("Header");
            var titleNode = header != null ? header.Find("Title") : null;
            var tmp = titleNode != null ? titleNode.GetComponent<TextMeshProUGUI>() : null;
            if (tmp == null)
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: RenameHeaderTitle — \"Header/Title\" (TextMeshProUGUI) не найден.");
                return;
            }

            bool alreadyCached = _headerTitleText == tmp;
            _headerTitleText = tmp;
            if (!alreadyCached)
            {
                _headerTitleOriginalText = tmp.text;
            }

            tmp.text = MashaHeaderTitle;
            Plugin.Logger.LogInfo(
                $"TailorTrader PROBE: заголовок экрана переименован: \"{_headerTitleOriginalText}\" -> \"{MashaHeaderTitle}\".");
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: RenameHeaderTitle упал: {e}");
        }
    }

    private static void WidenPlayerModelPreview(Transform viewRoot)
    {
        try
        {
            var found = viewRoot.Find("PlayerModelPreview") as RectTransform;
            if (found == null)
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: WidenPlayerModelPreview — \"PlayerModelPreview\" не найден прямым ребёнком.");
                return;
            }

            // НАЙДЕННЫЙ БАГ (лог подтвердил): если эта функция вызывается ПОВТОРНО для ТОГО ЖЕ
            // самого RectTransform, пока предыдущее расширение ещё не было откачено (например,
            // _previewCamera обнулился не из-за реального закрытия экрана, а из-за какого-то
            // другого сброса кэша прямо во время сессии Маши — подтверждено логом: второй вызов
            // захватил anchorMax.x=0,97 КАК "исходное" значение, хотя истинное исходное было 0,35!
            // После этого откат просто возвращал 0,97 обратно в 0,97 — визуально ничего не менялось,
            // и расширение "намертво" утекало на экран Барахольщика). Чтобы так больше не было —
            // захватываем "исходные" anchorMax/siblingIndex ТОЛЬКО если это ещё не тот же самый
            // (уже закэшированный) RectTransform.
            bool alreadyCached = _previewRect == found;
            _previewRect = found;
            if (!alreadyCached)
            {
                _previewRectOriginalAnchorMax = found.anchorMax;
                _previewRectOriginalSiblingIndex = found.GetSiblingIndex();
            }
            else
            {
                Plugin.Logger.LogWarning(
                    $"TailorTrader PROBE: WidenPlayerModelPreview вызван повторно для уже закэшированного PlayerModelPreview — ИСХОДНОЕ anchorMax.x НЕ перезаписываю (осталось {_previewRectOriginalAnchorMax.x}), текущее anchorMax.x сейчас={found.anchorMax.x}.");
            }

            var newAnchorMax = found.anchorMax;
            newAnchorMax.x = WidenedAnchorMaxX;
            found.anchorMax = newAnchorMax;

            // "Lists" (пустые пока колонки Верх/Низ) рисуется позже по порядку детей — поднимаем
            // PlayerModelPreview выше него, иначе расширенная модель всё равно спрячется под список.
            found.SetAsLastSibling();

            Plugin.Logger.LogInfo(
                $"TailorTrader PROBE: PlayerModelPreview расширен: anchorMax.x {_previewRectOriginalAnchorMax.x} -> {newAnchorMax.x}, поднят в конец порядка отрисовки.");

            var frame = viewRoot.Find("Preview") as RectTransform;
            if (frame != null)
            {
                bool frameAlreadyCached = _previewFrameRect == frame;
                _previewFrameRect = frame;
                if (!frameAlreadyCached)
                {
                    _previewFrameRectOriginalAnchorMax = frame.anchorMax;
                }

                var frameAnchorMax = frame.anchorMax;
                frameAnchorMax.x = WidenedAnchorMaxX;
                frame.anchorMax = frameAnchorMax;

                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE: панель-рамка \"Preview\" тоже расширена: anchorMax.x {_previewFrameRectOriginalAnchorMax.x} -> {frameAnchorMax.x}");
            }
            else
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: WidenPlayerModelPreview — панель \"Preview\" не найдена прямым ребёнком.");
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: WidenPlayerModelPreview упал: {e}");
        }
    }

    // ВАЖНО (найдено после долгих тестов): это ЕДИНСТВЕННЫЙ надёжный способ найти настоящий корень
    // "TacticalClothingView" с прямыми детьми Header/Preview/PlayerModelPreview/Lists/Control.
    // Ни __instance.transform, ни __instance._filterOffersDropdown.transform.parent сюда НЕ ведут —
    // последний на деле указывает на узел "Header" (панель с фильтром ВНУТРИ Header), а не на сам
    // корень. Корень находится только через сам RawImage (по его targetTexture) и его .transform.parent.
    private static Transform DumpPreviewRawImage(RenderTexture targetTexture)
    {
        try
        {
            if (targetTexture == null)
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: DumpPreviewRawImage — у камеры нет targetTexture.");
                return null;
            }

            var rawImages = UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.RawImage>(true);
            Plugin.Logger.LogInfo($"TailorTrader PROBE: RawImage в сцене: {rawImages.Length}, ищу с texture==\"{targetTexture.name}\"...");
            for (int i = 0; i < rawImages.Length; i++)
            {
                var ri = rawImages[i];
                if (ri == null || ri.texture != targetTexture) continue;

                var rt = ri.rectTransform;
                var parent = rt.parent;
                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE:   НАЙДЕН RawImage GameObject=\"{ri.gameObject.name}\" sizeDelta={rt.sizeDelta} anchorMin={rt.anchorMin} anchorMax={rt.anchorMax} anchoredPos={rt.anchoredPosition} siblingIndex={rt.GetSiblingIndex()} родитель=\"{(parent != null ? parent.name : "null")}\"");

                if (parent != null)
                {
                    Plugin.Logger.LogInfo($"TailorTrader PROBE:   прямые дети родителя \"{parent.name}\" ({parent.childCount}):");
                    for (int c = 0; c < parent.childCount; c++)
                    {
                        var sib = parent.GetChild(c);
                        var sibRt = sib as RectTransform;
                        Plugin.Logger.LogInfo(
                            $"TailorTrader PROBE:     сосед[{c}] GameObject=\"{sib.name}\" sizeDelta={(sibRt != null ? sibRt.sizeDelta.ToString() : "n/a")} siblingIndex={sib.GetSiblingIndex()}");
                    }

                    return parent;
                }
            }

            return null;
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: DumpPreviewRawImage упал: {e}");
            return null;
        }
    }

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

    private static string _lastSeenTraderId = "<none>";

    [HarmonyPatch(typeof(TacticalClothingView), "Update")]
    [HarmonyPostfix]
    public static void Update_Postfix(TacticalClothingView __instance)
    {
        var trader = __instance._trader;

        // ДИАГНОСТИКА: ShowOffers вообще не вызывается при клике по иконке торговца наверху
        // (подтверждено логом — только CheckAvailable). Значит либо __instance._trader меняется
        // через какой-то другой метод, которого мы ещё не нашли, либо не меняется сразу. Логируем
        // КАЖДУЮ смену (не каждый кадр, чтобы не спамить), чтобы увидеть, когда именно (и меняется
        // ли вообще) это поле при переключении торговца внутри уже открытого экрана.
        string currentTraderId = trader?.Id ?? "<null>";
        bool traderJustChanged = currentTraderId != _lastSeenTraderId;
        if (traderJustChanged)
        {
            Plugin.Logger.LogInfo(
                $"TailorTrader PROBE: __instance._trader сменился: \"{_lastSeenTraderId}\" -> \"{currentTraderId}\"");
            _lastSeenTraderId = currentTraderId;

            // ДИАГНОСТИКА (новая): независимо от того, видели ли мы _previewCamera != null
            // (т.е. независимо от wasOnMasha ниже) — смотрим, в каком состоянии камера/RawImage
            // находятся ПРЯМО СЕЙЧАС, сразу после смены трейдера, ДО нашего отката. Если
            // Close_Postfix или Show_Postfix уже всё откатили сами (тихо, без логов) — это
            // покажет, остался ли зум/расширение, даже если _previewCamera у нас уже null.
            try
            {
                var camNow = FindPreviewCamera();
                if (camNow != null)
                {
                    Plugin.Logger.LogInfo(
                        $"TailorTrader PROBE: [смена трейдера] состояние камеры ДО нашего отката: fov={camNow.fieldOfView}, localPos={camNow.transform.localPosition}, localRot={camNow.transform.localRotation.eulerAngles}; _previewCamera(кэш)={(_previewCamera == null ? "null" : "не null")}");
                    DumpPreviewRawImage(camNow.targetTexture);
                }
                else
                {
                    Plugin.Logger.LogWarning("TailorTrader PROBE: [смена трейдера] FindPreviewCamera() вернул null.");
                }
            }
            catch (System.Exception e)
            {
                Plugin.Logger.LogError($"TailorTrader PROBE: [смена трейдера] диагностика камеры упала: {e}");
            }
        }

        if (trader == null || trader.Id != Plugin.TailorTraderId)
        {
            // ВАЖНО: это НЕ Маша. Show()/Close() тут не годятся как единственный момент отката —
            // подтверждено, что переключение между торговцами внутри уже открытого экрана
            // "Тактическая одежда" не всегда вызывает их заново (экран один и переиспользуется,
            // меняется только _trader). Update() же вызывается КАЖДЫЙ кадр для текущего активного
            // торговца — поэтому откат зума камеры и расширения PlayerModelPreview делаем прямо
            // здесь, сразу как только видим, что активный торговец — уже не Маша. Без этого
            // расширенный RawImage остаётся раскрытым и поднятым над списком товаров и перехватывает
            // клики по кнопкам покупки — именно это и сломало кнопки у другого торговца.
            bool wasOnMasha = _previewCamera != null;
            if (wasOnMasha)
            {
                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE: уходим с Маши на торговца (id={trader?.Id}) — ДО отката: fov={_previewCamera.fieldOfView}, localPos={_previewCamera.transform.localPosition}, localRot={_previewCamera.transform.localRotation.eulerAngles}; кэш \"исходных\": fov={_previewCameraOriginalFov}, localPos={_previewCameraOriginalLocalPos}, localRot={_previewCameraOriginalLocalRot.eulerAngles}");
            }
            RestoreCameraAndPanelWidenIfNeeded();
            if (wasOnMasha)
            {
                var cam = FindPreviewCamera();
                if (cam != null)
                {
                    Plugin.Logger.LogInfo(
                        $"TailorTrader PROBE: ...ПОСЛЕ отката: fov={cam.fieldOfView}, localPos={cam.transform.localPosition}, localRot={cam.transform.localRotation.eulerAngles}");
                    // Заодно смотрим, в каком состоянии СЕЙЧАС сам RawImage/рамка — вдруг откат
                    // anchorMax/siblingIndex тоже не до конца сработал.
                    DumpPreviewRawImage(cam.targetTexture);
                }
            }
            _panelFixApplied = false;

            // Теперь свой, отдельный сдвиг — для ЛЮБОГО другого (не Маши) торговца модель
            // игрока стоит по центру и перекрывает список. trader == null — экран сейчас не
            // показывает конкретного торговца (например, только что закрылся/переключается) —
            // тогда просто откатываем сдвиг, если он был, и ничего не применяем.
            if (trader != null)
            {
                if (!_otherTraderShiftApplied)
                {
                    var cam = FindPreviewCamera();
                    if (cam != null)
                    {
                        _otherTraderShiftOriginalPos = cam.transform.position;
                        // ВРЕМЕННО ОТКЛЮЧЕНО: проверяем, не сам ли этот сдвиг камеры ломает
                        // клики/скролл у других торговцев (подозрение Стасяна подтвердилось —
                        // без всего мода клики работают, значит ломаем именно МЫ чем-то глобальным).
                        // cam.transform.position += cam.transform.right * OtherTraderRightShift;
                        _otherTraderShiftApplied = true;
                        Plugin.Logger.LogInfo(
                            $"TailorTrader PROBE: сдвинули камеру для торговца (id={trader.Id}) вправо на {OtherTraderRightShift}, чтобы модель на экране ушла влево. Было pos={_otherTraderShiftOriginalPos}, стало pos={cam.transform.position}");
                    }

                    // Стасян: на вкладке другого торговца не нажимаются кнопки экипировки/покупки
                    // И не крутится скролл списка — подозрение, что дело не в самом RawImage/зуме
                    // (который, судя по сдвигу камеры, уже не мешает визуально), а в ЗОНЕ НАВЕДЕНИЯ
                    // "_previewHoverArea" (HoverTrigger) — родная игра, похоже, использует её, чтобы
                    // понять "курсор сейчас над 3D-моделью" и СОЗНАТЕЛЬНО не пускать клики/скролл
                    // дальше в список, пока курсор над этой зоной. Если её RectTransform остался
                    // растянутым с прошлого (Машиного) состояния — это бы объяснило ОБЕ жалобы разом.
                    try
                    {
                        var hoverArea = __instance._previewHoverArea;
                        if (hoverArea == null)
                        {
                            Plugin.Logger.LogWarning("TailorTrader PROBE: _previewHoverArea == null.");
                        }
                        else
                        {
                            var hoverRt = hoverArea.transform as RectTransform;
                            if (hoverRt != null)
                            {
                                Plugin.Logger.LogInfo(
                                    $"TailorTrader PROBE: _previewHoverArea GameObject=\"{hoverArea.gameObject.name}\" activeSelf={hoverArea.gameObject.activeSelf} anchorMin={hoverRt.anchorMin} anchorMax={hoverRt.anchorMax} sizeDelta={hoverRt.sizeDelta} anchoredPos={hoverRt.anchoredPosition} siblingIndex={hoverRt.GetSiblingIndex()} родитель=\"{(hoverRt.parent != null ? hoverRt.parent.name : "null")}\"");
                            }
                            else
                            {
                                Plugin.Logger.LogWarning("TailorTrader PROBE: _previewHoverArea.transform не RectTransform?!");
                            }
                        }
                        Plugin.Logger.LogInfo($"TailorTrader PROBE: __instance._isOverPlayerModel={__instance._isOverPlayerModel}");
                    }
                    catch (System.Exception e)
                    {
                        Plugin.Logger.LogError($"TailorTrader PROBE: дамп _previewHoverArea упал: {e}");
                    }
                }
            }
            else if (_otherTraderShiftApplied)
            {
                var cam = FindPreviewCamera();
                if (cam != null)
                {
                    cam.transform.position = _otherTraderShiftOriginalPos;
                }
                _otherTraderShiftApplied = false;
            }

            return;
        }

        // Возвращаемся на Машу — если сдвиг для "другого торговца" всё ещё был применён
        // (например, быстро переключились туда-обратно), откатываем его ПЕРЕД тем, как Маша
        // своей системой закэширует "исходное" положение камеры — иначе закэшируется уже
        // сдвинутое положение как "исходное".
        if (_otherTraderShiftApplied)
        {
            var cam = FindPreviewCamera();
            if (cam != null)
            {
                cam.transform.position = _otherTraderShiftOriginalPos;
            }
            _otherTraderShiftApplied = false;
        }

        try
        {
            if (_previewCamera == null)
            {
                _previewCamera = FindPreviewCamera();
                if (_previewCamera != null)
                {
                    if (_previewCameraOriginalCapturedFor != _previewCamera)
                    {
                        _previewCameraOriginalFov = _previewCamera.fieldOfView;
                        _previewCameraOriginalLocalPos = _previewCamera.transform.localPosition;
                        _previewCameraOriginalLocalRot = _previewCamera.transform.localRotation;
                        _previewCameraOriginalCapturedFor = _previewCamera;
                        Plugin.Logger.LogInfo(
                            $"TailorTrader PROBE: камера превью найдена, исходный fov={_previewCameraOriginalFov}, localPos={_previewCameraOriginalLocalPos}");
                    }
                    else
                    {
                        Plugin.Logger.LogWarning(
                            $"TailorTrader PROBE: камера превью найдена повторно (та же камера) — ИСХОДНЫЙ fov НЕ перезаписываю (остался {_previewCameraOriginalFov}), текущий fov сейчас={_previewCamera.fieldOfView}.");
                    }

                    // Стасян показал скриншотом: при сильном зуме плечи/рюкзак обрезаются по жёсткой
                    // вертикальной рамке — это не порядок отрисовки UI, а просто размер самого
                    // RawImage/RenderTexture, в который рисует эта камера. Ищем этот RawImage по
                    // его texture (= targetTexture камеры) — его .transform.parent это и есть
                    // настоящий корень с Header/Preview/PlayerModelPreview/Lists/Control.
                    var viewRoot = DumpPreviewRawImage(_previewCamera.targetTexture);
                    if (viewRoot != null && !_panelFixApplied)
                    {
                        WidenPlayerModelPreview(viewRoot);
                        DumpPanelBackgrounds(viewRoot);
                        RenameHeaderTitle(viewRoot);
                        HideFilterAndHintsForMasha(viewRoot);
                        _panelFixApplied = true;
                    }
                }
            }

            // Прицел зума на шлем — повторяем поиск каждый кадр, пока не найдём (модель грузится не
            // мгновенно, см. комментарий у _helmetSearchDone). Как только нашли — больше не ищем,
            // пока не произойдёт новый Show() (сброс в Show_Postfix).
            if (!_helmetSearchDone)
            {
                var playerModelViewForHelmet = __instance._playerModelView;
                if (playerModelViewForHelmet != null && FindHelmetRendererForAim(playerModelViewForHelmet.transform))
                {
                    _helmetSearchDone = true;

                    // Та же гонка состояний ломала и тестовую текстуру шлема — Стасян заметил, что
                    // она "слетела". На самом деле в этот раз она вообще НИ РАЗУ не применилась за
                    // сессию (лог подтвердил: только "ни один рендерер airframe-шлема не найден" от
                    // одноразового вызова в Show_Postfix, ни одного "текстура применена"). Раз шлем
                    // только что нашёлся — значит модель точно загружена, пробуем применить текстуру
                    // именно сейчас (если уже применяли в эту сборку модели — не повторяем).
                    if (!_helmetTextureApplied && ApplyTestHelmetTexture(playerModelViewForHelmet.transform))
                    {
                        _helmetTextureApplied = true;
                    }
                }
            }

            // Шаг 2: прячем оружие по ПКМ — тот же приём (повтор по кадрам, пока не найдём "Weapon_root"
            // в только что загруженной/пересобранной модели). Нашли — сразу применяем текущее
            // состояние _weaponHiddenForMasha (на случай если игрок уже нажимал ПКМ раньше, пока
            // поиск ещё шёл).
            // ВРЕМЕННО ОТКЛЮЧЕНО: этот блок раньше САМ прятал рендерер через ApplyWeaponHiddenState()
            // (старый, уже не нужный приём) — и именно это дублирование маскировало чистый результат
            // новой попытки через _hiddenFromSelf (лог подтвердил: оба механизма срабатывали разом
            // на одном и том же нажатии ПКМ). Оставляем только поиск/лог кандидатов "Weapon_root" —
            // для диагностики, БЕЗ вызова SetActive — чтобы честно проверить, меняет ли сам по себе
            // _hiddenFromSelf+ShowPreview() хоть что-то в видимости/позе.
            if (!_weaponRootSearchDone)
            {
                var playerModelViewForWeapon = __instance._playerModelView;
                if (playerModelViewForWeapon != null && FindWeaponRootForHiding(playerModelViewForWeapon.transform))
                {
                    _weaponRootSearchDone = true;
                }
            }

            if (!_rowSearchDone)
            {
                // Строка-кнопка списка услуг, ведущая в этот экран, найдена (дампом пути):
                // ".../ServicesScreen/Services/TacticalClothingView/ServicesList/List/Scroll View/
                // Content/ServiceItem(Clone)/ServiceName". Это ДИНАМИЧЕСКИ создаваемый клон (суффикс
                // "(Clone)") — он создаётся заново при каждом открытии вкладки "Услуги" и исчезает при
                // закрытии, причём у КАЖДОГО трейдера — свой отдельный клон. Поэтому, в отличие от
                // заголовка экрана (Header/Title, общий переиспользуемый объект), тут НЕ НУЖЕН откат
                // при переключении на другого торговца — его клон этой подменой не затронут, он
                // создаётся отдельно в его собственной сессии. Просто один раз переименовываем то, что
                // нашли по тексту "Тактическая одежда", и всё — фильтр сам не сработает повторно, т.к.
                // после переименования строка уже не содержит исходный текст.
                try
                {
                    var allTexts = UnityEngine.Object.FindObjectsOfType<TMPro.TextMeshProUGUI>(true);
                    foreach (var t in allTexts)
                    {
                        if (t.text != null && t.text.Contains("Тактическая одежда"))
                        {
                            t.text = MashaServiceRowTitle;
                            Plugin.Logger.LogInfo(
                                $"TailorTrader PROBE: строка-кнопка списка услуг переименована в \"{MashaServiceRowTitle}\".");
                            _rowSearchDone = true;
                            break;
                        }
                    }
                }
                catch (System.Exception e)
                {
                    Plugin.Logger.LogError($"TailorTrader PROBE: переименование строки-кнопки списка услуг упало: {e}");
                    _rowSearchDone = true;
                }
            }

            // Стасян попросил: по ПКМ родная игра сейчас прячет ВСЮ экипировку (броник/каску/очки),
            // оставляя только оружие в руках — хочет наоборот: экипировка остаётся, прячется оружие.
            // Логика ПКМ ("раздевание") целиком ванильная, внутри самого TacticalClothingView.Update()
            // (не в нашем постфиксе), и перехватить её не вышло: ни патч сеттера set__fullyEquipped
            // (Harmony упал с "IL Compile Error" — IL2CPP не даёт так патчить), ни лямбды
            // _Show_b__42_0/1 (Il2CppInterop предупредил: эти маленькие функции заинлайнены, вызов
            // идёт в обход патча — и правда, сработали не на ту кнопку). Поэтому боремся со
            // СЛЕДСТВИЕМ, не с причиной: раз наш Update_Postfix видит _fullyEquipped КАЖДЫЙ кадр
            // (уже после того как ваниль его поменяла и перерисовала модель), в тот же кадр тут же
            // откатываем значение обратно на true и просим экран перерисоваться заново с экипировкой
            // — Unity ещё не успел отрендерить кадр на экран, так что визуально "раздевание" не
            // должно быть заметно вообще. Заодно чинит доп.баг: при "раздетой" модели шлем (и
            // _helmetRendererForAim для прицела зума) пропадает, из-за чего зум целится в пустоту
            // и экран чернеет (Стасян прислал скриншот) — раз экипировка больше не прячется, шлем
            // всегда на месте, и это тоже должно пройти само собой.
            if (__instance._fullyEquipped != _lastFullyEquippedProbe)
            {
                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE: [раздевание] _fullyEquipped изменился: {_lastFullyEquippedProbe} -> {__instance._fullyEquipped} (isOverPlayerModel={__instance._isOverPlayerModel}, RMB сейчас зажата={Input.GetMouseButton(1)})");
                _lastFullyEquippedProbe = __instance._fullyEquipped;

                if (!__instance._fullyEquipped)
                {
                    try
                    {
                        __instance._fullyEquipped = true;
                        __instance.ShowPreview();
                        Plugin.Logger.LogInfo(
                            "TailorTrader PROBE: [раздевание] откатил _fullyEquipped обратно на true и вызвал ShowPreview() — экипировка не должна была успеть пропасть визуально.");

                        // ShowPreview() пересобирает модель заново (новые рендереры) — закэшированный
                        // _helmetRendererForAim (с ПРОШЛОЙ сборки) теперь смотрит не туда. Сбрасываем
                        // флаг, чтобы FindHelmetRendererForAim повторно нашёл шлем на СВЕЖЕЙ модели
                        // (сам поиск, с повторными попытками по кадрам, уже идёт чуть ниже в этом же
                        // методе — модель после ShowPreview() может прогрузиться не мгновенно).
                        _helmetSearchDone = false;

                        // По той же причине тестовая текстура шлема тоже слетит на СВЕЖЕЙ модели —
                        // сбрасываем флаг, чтобы блок ниже (вместе с поиском шлема для прицела)
                        // переналожил её заново, как только рендереры снова появятся.
                        _helmetTextureApplied = false;

                        // И закэшированный "Weapon_root" (для скрытия оружия) — тоже с ПРОШЛОЙ сборки,
                        // ищем заново на свежей модели ниже по методу.
                        _weaponRootSearchDone = false;
                        _weaponRootCandidateCount = 0;
                    }
                    catch (System.Exception e)
                    {
                        Plugin.Logger.LogError($"TailorTrader PROBE: [раздевание] откат через ShowPreview() упал: {e}");
                    }
                }
            }

            // ПКМ больше не "раздевает" (откатываем выше) — вместо этого на каждое нажатие (не
            // удержание) переключаем видимость ТОЛЬКО оружия в руках. СНАЧАЛА пробовали просто
            // прятать рендерер (ApplyWeaponHiddenState/Weapon_root) — ствол пропадал, но руки
            // оставались в позе хвата. Потом пробовали _hiddenFromSelf (не сработало вообще —
            // оружие осталось видимым). Теперь меняем слот напрямую (SetWeaponRemovedFromInventory) —
            // НО лог подтвердил, что простой __instance.ShowPreview() тоже НЕ подхватывает это
            // изменение (оружие остаётся на месте): судя по всему, ShowPreview() — это лёгкое
            // переключение видимости уже готовых объектов по _fullyEquipped (вот почему помогает
            // откату "раздевания" выше), а НЕ полная пересборка модели из живых данных инвентаря.
            // Единственное место, которое ТОЧНО строит модель заново из profile/inventoryController —
            // это сам playerModelView.Show(...) (тот же вызов, что в Show_Postfix при открытии
            // экрана). Поэтому вызываем ЕГО повторно — см. RebuildModelAfterWeaponToggle ниже.
            if (Input.GetMouseButtonDown(1) && __instance._isOverPlayerModel)
            {
                _weaponHiddenForMasha = !_weaponHiddenForMasha;
                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE: [оружие] ПКМ по модели Маши — переключаю видимость оружия: hidden={_weaponHiddenForMasha}.");

                RebuildModelAfterWeaponToggle(__instance, _weaponHiddenForMasha);
            }

            // ВОЗВРАЩАЕМСЯ к вращению — Стасян попросил всё-таки починить, раз модель
            // крутится ТОЛЬКО пока вообще не трогали ПКМ, а после любого переключения
            // (даже обратно в позу "с оружием") ломается навсегда до переоткрытия экрана.
            //
            // ПОПЫТКА №2 (SetRotation() + принудительная запись в transform.localEulerAngles
            // каждый кадр) была признана НЕРАБОЧЕЙ: CurrentYaw менялся правильно, но силуэт
            // модели визуально не поворачивался — только "бегали" блики/освещение (подтверждено
            // двумя видео от Стасяна и покадровым pixel-diff анализом). Вывод: что-то вообще не
            // связанное с transform.localEulerAngles рендерит ориентацию модели в этом экране
            // (возможно, отдельный скелетный/рутовый трансформ, которого мы не видим), и чинить
            // ИМЕННО вращение модели через _rotator/XCoordRotation дальше бессмысленно без
            // нативного дизассемблера (вне досягаемости в этом окружении).
            //
            // ПОПЫТКА №3 (ТЕКУЩАЯ) — другая архитектура, подсмотренная в стороннем моде
            // "ImprovedCustomizationUI" (расковырян через dnfile/dncil + monodis, см. историю
            // чата): он вообще не трогает вращение персонажа. Вместо этого он крутит САМУ
            // КАМЕРУ по орбите вокруг персонажа (PreviewCamera.OnFreeLookDrag копит _yaw из
            // delta.x мыши, UpdateFreeLook каждый кадр кладёт камеру в
            // pivot + Quaternion.Euler(pitch, yaw, 0) * (0,0,-distance) и разворачивает её на
            // pivot). Для зрителя "камера крутится вокруг персонажа" и "персонаж крутится перед
            // камерой" выглядят ОДИНАКОВО — а камера (_previewCamera) у нас уже полностью своя,
            // мы ею и так управляем для зума "прицел на шлем", и она НИКАК не зависит от
            // сломанного _rotator/XCoordRotation. Поэтому вместо попытки оживить вращение модели
            // просто вращаем _previewCamera вокруг модели — это чинит проблему архитектурно
            // (вращение никогда больше не "ломается" после ПКМ, потому что оно вообще не завязано
            // на playerModelView.Show()/_rotator).
            //
            // ПЕРВЫЙ ВАРИАНТ (Transform.RotateAround с мировым пивотом "позиция модели + 0.9м
            // вверх") ПРОВАЛИЛСЯ: Стасян прислал скриншоты — камера просто ЕДЕТ вбок по X, модель
            // не поворачивается вокруг себя вообще. Причина: наш мировой пивот не совпадает с
            // реальной "сценой" превью (похоже, модель рендерится отдельной камерой в какой-то
            // свой локальный "бокс" превью, а не в тех же мировых координатах, что и
            // playerModelView.transform.position) — поэтому мировая RotateAround с нашим
            // пивотом/осью давала орбиту с огромным (и непредсказуемым) радиусом, что на глаз
            // неотличимо от бокового "страйфа".
            //
            // ВТОРОЙ ВАРИАНТ (ТЕКУЩИЙ): работаем ТОЛЬКО в ЛОКАЛЬНЫХ координатах относительно
            // РОДИТЕЛЯ камеры (_previewCamera.transform.parent) — в точности то пространство, в
            // котором уже и так корректно работает существующий зум "прицел на шлем"
            // (_previewCameraOriginalLocalPos/_previewCameraOriginalLocalRot — localPosition/
            // localRotation ОТНОСИТЕЛЬНО этого же родителя). Раз зум в этом пространстве уже
            // работает правильно — родитель камеры и есть надёжная "сцена превью", и вращать
            // камеру нужно вокруг ЕГО локального начала координат/оси Y, а не вокруг
            // угаданной мировой точки. Копим угол _cameraOrbitYawDegrees от мышки и КАЖДЫЙ кадр
            // (не только во время драга) пересчитываем localPosition/localRotation camera
            // ЗАНОВО от исходных (захваченных при открытии экрана) локальных pos/rot — абсолютно,
            // а не инкрементально, чтобы не накапливалась ошибка.
            try
            {
                // ДИАГНОСТИКА (временно): угол "застрял" на 1.5° и не рос 10+ секунд теста, хотя
                // Стасян явно тянул мышь — проверяем, не перестаёт ли условие (кнопка мыши И
                // isOverPlayerModel) выполняться почти сразу (например, isOverPlayerModel
                // становится false, как только начинается драг — классическая проблема Unity UI,
                // когда во время активного драга курсор "перехватывается" другим элементом и
                // hover-статус других объектов не обновляется).
                if (Time.realtimeSinceStartup - _lastCameraOrbitDiagLogTime > 0.5f)
                {
                    _lastCameraOrbitDiagLogTime = Time.realtimeSinceStartup;
                    Plugin.Logger.LogInfo($"TailorTrader PROBE: [орбита] состояние ввода: ЛКМ={Input.GetMouseButton(0)}, ПКМ={Input.GetMouseButton(1)}, isOverPlayerModel={__instance._isOverPlayerModel}, mousePos={Input.mousePosition}, yaw={_cameraOrbitYawDegrees:F1}");
                }

                if ((Input.GetMouseButton(0) || Input.GetMouseButton(1)) && __instance._isOverPlayerModel)
                {
                    Vector3 mousePos = Input.mousePosition;
                    if (_lastMousePosForManualRotation.HasValue)
                    {
                        float deltaX = mousePos.x - _lastMousePosForManualRotation.Value.x;
                        if (!Mathf.Approximately(deltaX, 0f))
                        {
                            // Знак минус — чтобы направление совпадало с тем, что было у
                            // ванильного вращения модели (тащим вправо -> видим правый бок).
                            _cameraOrbitYawDegrees -= deltaX * CameraOrbitDegreesPerPixel;
                        }
                    }
                    _lastMousePosForManualRotation = mousePos;
                }
                else
                {
                    _lastMousePosForManualRotation = null;
                }

                if (_previewCamera != null && !Mathf.Approximately(_cameraOrbitYawDegrees, 0f))
                {
                    // Лог (BepInEx/LogOutput.log) подтвердил: localPos=(0.00, -0.20, 0.49) —
                    // камера сидит СТРОГО на оси Z родителя (X=0), т.е. горизонтальный радиус
                    // орбиты = |Z| = 0.49. Сам поворот оказался МАТЕМАТИЧЕСКИ ПРАВИЛЬНЫМ (это
                    // настоящая орбита, не страйф) — но этот радиус подобран под ФРОНТАЛЬНЫЙ
                    // кадр (чтобы влезла вся фигура по ширине плеч), а у человека ширина плеч
                    // (~0.5) намного больше глубины грудь-спина (~0.2-0.3). Поэтому тот же самый
                    // радиус на повороте ближе к ~90° (профиль) подводит камеру почти ВПЛОТНУЮ к
                    // боку модели — ровно то, что видно на видео Стасяна (крупный план бедра/
                    // кобуры при развороте). Чиним, не трогая саму формулу поворота (она верна),
                    // а просто увеличивая горизонтальный радиус ПЕРЕД поворотом — так камера на
                    // боковых углах не залетает внутрь модели.
                    // НОВОЕ: пока активен зум "прицел на шлем" (fov меньше исходного — Стасян
                    // крутит колесо), НЕ трогаем позицию/поворот камеры здесь вообще. Причина
                    // "дёрганого зума в пах": код зума чуть ниже считает направление взгляда на
                    // шлем ЗАНОВО каждый кадр от ТЕКУЩЕЙ world-позиции камеры
                    // (_previewCamera.transform.position) — а мы эту позицию тоже меняли каждый
                    // кадр (орбита), так что два куска кода дёргали камеру туда-сюда одновременно.
                    // Решение: во время активного зума отдаём камеру целиком зум-коду (позиция
                    // просто "замораживается" на том месте/угле орбиты, где была до начала
                    // скролла — зум целится в шлем ИМЕННО с этого ракурса, что даже удобнее).
                    bool zoomEngaged = _previewCamera.fieldOfView < _previewCameraOriginalFov - 0.5f;
                    if (!zoomEngaged)
                    {
                        Vector3 basePos = _previewCameraOriginalLocalPos;
                        Vector3 scaledLocalPos = new Vector3(
                            basePos.x * CameraOrbitRadiusMultiplier,
                            basePos.y,
                            basePos.z * CameraOrbitRadiusMultiplier);

                        Quaternion orbit = Quaternion.AngleAxis(_cameraOrbitYawDegrees, Vector3.up);
                        _previewCamera.transform.localPosition = orbit * scaledLocalPos;
                        _previewCamera.transform.localRotation = orbit * _previewCameraOriginalLocalRot;
                    }
                }
            }
            catch (System.Exception e)
            {
                Plugin.Logger.LogError($"TailorTrader PROBE: [оружие] орбита камеры вокруг модели (3-я попытка) упал: {e}");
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

            // 0 — полностью отдалено (родной кадр, вся фигура, исходный поворот камеры),
            // 1 — максимально приближено (камера смотрит точно на центр шлема). Позицию камеры
            // НЕ трогаем вообще — только поворот, плавно смешанный между "как было" и "на шлем".
            float zoomT = Mathf.InverseLerp(_previewCameraOriginalFov, MinFov, newFov);

            if (_helmetRendererForAim != null)
            {
                Vector3 camPos = _previewCamera.transform.position;
                // Чуть ниже самого верха шлема — чтобы в кадре был и верх брони/плечи, не только макушка.
                Vector3 targetPoint = _helmetRendererForAim.bounds.center + Vector3.down * 0.12f;
                Quaternion lookAtHelmet = Quaternion.LookRotation(
                    (targetPoint - camPos).normalized,
                    _previewCamera.transform.parent != null ? _previewCamera.transform.parent.up : Vector3.up);

                // ВАЖНО: "откуда" слёрпим — это ПОВЁРНУТЫЙ по орбите поворот (orbit *
                // _previewCameraOriginalLocalRot), а не голый исходный _previewCameraOriginalLocalRot.
                // Иначе при начале зума (zoomT только-только > 0) поворот камеры рывком прыгал бы
                // от текущего угла орбиты к исходному — ровно то резкое "дёрганье", которое видел
                // Стасян.
                Quaternion orbitedLocalRot = Quaternion.AngleAxis(_cameraOrbitYawDegrees, Vector3.up) * _previewCameraOriginalLocalRot;
                _previewCamera.transform.rotation = Quaternion.Slerp(
                    _previewCamera.transform.parent != null
                        ? _previewCamera.transform.parent.rotation * orbitedLocalRot
                        : orbitedLocalRot,
                    lookAtHelmet,
                    zoomT);
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: Update_Postfix (zoom) упал: {e}");
        }
    }

    // КЛЮЧЕВОЙ ФИКС: переключение между торговцами ВНУТРИ уже открытого экрана "Тактическая
    // одежда" не вызывает повторно ни Show(), ни Close() — подтверждено логами (откат в Update()
    // либо не успевал сработать, либо вообще не фиксировался в логе при живом тесте). Судя по
    // дампу методов TacticalClothingView, именно ShowOffers(Trader trader) — то, что реально
    // вызывается при смене торговца (подгружает его предложения). Ловим это ПРЕФИКСОМ: новый
    // trader известен ДО начала перерисовки, и если это не Маша — сразу откатываем зум камеры и
    // расширение PlayerModelPreview, не дожидаясь следующего кадра Update().
    [HarmonyPatch(typeof(TacticalClothingView), nameof(TacticalClothingView.ShowOffers))]
    [HarmonyPrefix]
    public static void ShowOffers_Prefix(Trader trader)
    {
        try
        {
            if (trader == null || trader.Id != Plugin.TailorTraderId)
            {
                RestoreCameraAndPanelWidenIfNeeded();
                _panelFixApplied = false;
            }
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: ShowOffers_Prefix (откат зума/рамки) упал: {e}");
        }
    }

    // Возвращаем камере её исходный fov при закрытии экрана Маши — "Camera_inventory" переиспользуется
    // и другими экранами инвентаря, нельзя оставлять её суженной навсегда.
    [HarmonyPatch(typeof(TacticalClothingView), nameof(TacticalClothingView.Close))]
    [HarmonyPostfix]
    public static void Close_Postfix(TacticalClothingView __instance)
    {
        // ДИАГНОСТИКА: раньше считали, что Close() не вызывается при переключении между вкладками
        // торговцев внутри уже открытого экрана, но ни разу не логировали сам факт вызова этого
        // метода — проверяем это напрямую.
        Plugin.Logger.LogInfo(
            $"TailorTrader PROBE: Close_Postfix СРАБОТАЛ. _previewCamera(кэш)={(_previewCamera == null ? "null" : "не null")}");
        try
        {
            if (_previewCamera != null)
            {
                _previewCamera.fieldOfView = _previewCameraOriginalFov;
                _previewCamera.transform.localPosition = _previewCameraOriginalLocalPos;
                _previewCamera.transform.localRotation = _previewCameraOriginalLocalRot;
            }

            // Возвращаем PlayerModelPreview к исходным размеру/порядку отрисовки — этот RawImage
            // используется и другими экранами (обычный Ragman и т.п.), нельзя оставлять его
            // расширенным/поднятым навсегда.
            if (_previewRect != null)
            {
                var anchorMax = _previewRect.anchorMax;
                anchorMax.x = _previewRectOriginalAnchorMax.x;
                _previewRect.anchorMax = anchorMax;
                _previewRect.SetSiblingIndex(_previewRectOriginalSiblingIndex);
            }

            if (_previewFrameRect != null)
            {
                var frameAnchorMax = _previewFrameRect.anchorMax;
                frameAnchorMax.x = _previewFrameRectOriginalAnchorMax.x;
                _previewFrameRect.anchorMax = frameAnchorMax;
            }

            if (_headerTitleText != null)
            {
                _headerTitleText.text = _headerTitleOriginalText;
            }

            RestoreHiddenForMashaIfNeeded();

            // КРИТИЧНО: _hiddenFromSelf — СТАТИЧЕСКОЕ поле (общее на всю игру, не только на этот
            // экран Маши) — если закрыть экран с ещё "спрятанным" оружием и не откатить, оружие
            // рискует остаться невидимым/в неверной позе ГДЕ УГОДНО ЕЩЁ в игре. Восстанавливаем
            // обязательно при каждом закрытии экрана, независимо ни от чего.
            // КРИТИЧНО (ещё важнее, чем было с _hiddenFromSelf): теперь это НАСТОЯЩИЙ предмет в
            // слоте настоящего инвентаря игрока — если закрыть экран, не вернув его, игрок рискует
            // увидеть себя безоружным (или получить рассинхрон с сервером) где угодно ещё в игре.
            // Проверяем ИМЕННО _weaponSlotsEmptied (не _weaponHiddenForMasha) — это prямой маркер
            // того, что слот реально сейчас пуст и есть что возвращать.
            if (_weaponSlotsEmptied)
            {
                SetWeaponRemovedFromInventory(false);
            }
            _weaponHiddenForMasha = false;
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: Close_Postfix (zoom restore) упал: {e}");
        }
        finally
        {
            _previewCamera = null;
            _previewCameraOriginalCapturedFor = null;
            _previewRect = null;
            _previewFrameRect = null;
            _headerTitleText = null;
            _hiddenForMasha = null;
            _weaponRootForHiding = null;
            _weaponRootSearchDone = false;
            _weaponRootCandidateCount = 0;
            // Чистим кэш inventoryController/profile ТОЛЬКО тут, в finally, ПОСЛЕ попытки
            // восстановления выше — иначе SetWeaponRemovedFromInventory(false) не найдёт слоты,
            // если что-то пошло не так до этого момента.
            _inventoryControllerForWeapon = null;
            _profileForWeapon = null;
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

    // Универсальный поиск ЛЮБОГО надетого сейчас шлема (не привязан к конкретной модели, в отличие
    // от ApplyTestHelmetTexture выше) — только для прицела зума. Ищем по подстроке "helmet" в имени
    // (регистронезависимо), предпочитаем LOD0 (самый детальный, значит ближе к камере). Возвращает
    // true, если что-то нашли и закэшировали в _helmetRendererForAim.
    private static bool FindHelmetRendererForAim(Transform root)
    {
        try
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            MeshRenderer fallback = null;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r.gameObject.name.IndexOf("helmet", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                if (r.gameObject.name.EndsWith("LOD0"))
                {
                    _helmetRendererForAim = r;
                    Plugin.Logger.LogInfo(
                        $"TailorTrader PROBE: [прицел зума] нашёл шлем для прицеливания: GameObject=\"{r.gameObject.name}\"");
                    return true;
                }

                fallback ??= r; // шлем без явного "LOD0" в имени — на крайний случай
            }

            if (fallback != null)
            {
                _helmetRendererForAim = fallback;
                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE: [прицел зума] нашёл шлем для прицеливания (без LOD0 в имени): GameObject=\"{fallback.gameObject.name}\"");
                return true;
            }

            return false;
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: FindHelmetRendererForAim упал: {e}");
            return false;
        }
    }

    // Возвращает true только если текстура реально легла хотя бы на один рендерер — по этому
    // возврату Update_Postfix решает, можно ли выставить _helmetTextureApplied и прекратить
    // попытки (как и у FindHelmetRendererForAim, одного вызова сразу после Show()/ShowPreview()
    // недостаточно — лог подтвердил, что рендереров там иногда ещё 0).
    private static bool ApplyTestHelmetTexture(Transform root)
    {
        try
        {
            var tex = TextureUtil.LoadPng("stickers", "airframe", "cyber.png");
            if (tex == null)
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: ApplyTestHelmetTexture — тестовая текстура не загрузилась.");
                return false;
            }

            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            int applied = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                // Только сама "скорлупа" шлема — не рельсы/липучку (rail_shroud/velcro), у них свои
                // материалы и это отдельная проба, не весь комплект сразу. ВАЖНО: это нарочно узкий
                // фильтр ТОЛЬКО для тестовой текстуры (airframe) — на прицел зума (_helmetRendererForAim)
                // он больше НЕ влияет, см. FindHelmetRendererForAim ниже. Сейчас у Стасяна как раз
                // airframe, так что фильтр совпадает; если он сменит шлем на другой — applied==0 и
                // предупреждение ниже всплывёт, это ожидаемо (значит просто сейчас не этот шлем).
                if (!r.gameObject.name.StartsWith("item_equipment_helmet_crye_airframe_LOD")) continue;

                var mat = r.material; // своя копия материала, не трогаем других
                mat.mainTexture = tex;
                applied++;

                Plugin.Logger.LogInfo($"TailorTrader PROBE: текстура применена на шлем, GameObject=\"{r.gameObject.name}\"");
            }

            if (applied == 0)
            {
                Plugin.Logger.LogWarning("TailorTrader PROBE: ApplyTestHelmetTexture — ни один рендерер airframe-шлема не найден (ожидаемо, если сейчас надет другой шлем — это НЕ влияет на прицел зума).");
                return false;
            }

            return true;
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: ApplyTestHelmetTexture упал: {e}");
            return false;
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

                // Шаг 2 ("спрятать оружие по ПКМ"): ищем, под каким общим родителем лежит само
                // оружие (receiver-меш, имя начинается на "weapon_"), чтобы прятать его ОДНИМ
                // SetActive, а не десятки отдельных деталей (прицел/глушитель/магазин/приклад и т.д.)
                if (r.gameObject.name.StartsWith("weapon_"))
                {
                    var path = new System.Text.StringBuilder(r.gameObject.name);
                    var p = r.transform.parent;
                    while (p != null && p != root)
                    {
                        path.Insert(0, p.name + "/");
                        p = p.parent;
                    }
                    Plugin.Logger.LogInfo($"TailorTrader PROBE:   [оружие] путь до receiver-меша: {path} (относительно корня модели)");
                }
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
            // Диагностика поиска строки-кнопки списка услуг перенесена в Update_Postfix (см.
            // _rowSearchDone) — на момент самого Show() нужный TextMeshProUGUI ещё не успевает
            // получить текст (видимо, локализация/раскладка списка услуг происходит на кадр позже),
            // поиск здесь ничего не находил.
            _rowSearchDone = false;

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
