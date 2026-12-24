using EFT.UI;
using EFT.Utilities;
using UnityEngine.EventSystems;

namespace TailorTrader.Client;

// ВРЕМЕННАЯ ДИАГНОСТИКА (продолжение расследования "вращение модели ломается после
// скрытия оружия"). Предыдущий раунд диагностики (в ServicesTabPatch.Update_Postfix)
// показал: __instance._dragTrigger жив, его GameObject activeInHierarchy=True, и у его
// события onDrag ЕСТЬ подписчик (onDragField!=null) — то есть моя первая гипотеза
// ("подписка теряется при пересборке модели, потому что DragTrigger.OnDisable() её
// чистит") НЕ подтвердилась: подписка на месте, а CurrentYaw всё равно заморожен.
//
// Значит проблема дальше по цепочке: либо (а) сам EventSystem не вызывает
// DragTrigger.OnDrag() вообще (события мыши не долетают до этого UI-элемента —
// например, потому что его _dragPointerId не совпадает с текущим указателем, раз
// drag "технически" стартовал ДО пересборки модели), либо (б) OnDrag() долетает, но
// подписанный на onDrag делегат — это замыкание из ПЕРВОГО вызова TacticalClothingView
// .Show(), которое молча оперирует над другим (устаревшим) XCoordRotation-объектом,
// либо (в) TacticalClothingView.OnDrag(pointerData) вызывается, но сам
// XCoordRotation.Rotate(angle) либо не вызывается из него, либо вызывается, но что-то
// в Rotate()/ClampYaw() не даёт углу измениться.
//
// Патчим ВСЮ цепочку постфиксами, чтобы увидеть, где именно событие теряется:
//   1. DragTrigger.OnDrag(PointerEventData) — дошло ли событие от EventSystem вообще.
//   2. TacticalClothingView.OnDrag(PointerEventData) — вызвал ли дальше сам экран.
//   3. XCoordRotation.Rotate(Single angle) — вызвался ли сам метод вращения и с каким
//      результатом (CurrentYaw до/после).
public static class RotationChainProbePatch
{
    public static void DragTrigger_OnDrag_Postfix(DragTrigger __instance, PointerEventData eventData)
    {
        Plugin.Logger.LogInfo(
            $"TailorTrader PROBE: [цепочка-вращения] DragTrigger.OnDrag сработал. delta={eventData?.delta} dragPointerId={__instance._dragPointerId} eventData.pointerId={eventData?.pointerId}");
    }

    public static void TacticalClothingView_OnDrag_Postfix(TacticalClothingView __instance, PointerEventData pointerData)
    {
        var rot = __instance._rotator;
        Plugin.Logger.LogInfo(
            $"TailorTrader PROBE: [цепочка-вращения] TacticalClothingView.OnDrag сработал. delta={pointerData?.delta} isOverPlayerModel={__instance._isOverPlayerModel} rotator!=null={rot != null} CurrentYaw-ДО-неизвестно(это постфикс)={(rot != null ? rot.CurrentYaw.ToString() : "n/a")}");

        // РУЧНОЙ ПРИВОД — ПОПРОБОВАН И ОТКЛЮЧЁН. Идея была: раз DragTrigger.OnDrag и этот
        // OnDrag доходят нормально, а XCoordRotation.SetRotation() из них почему-то не
        // вызывается (см. комментарий у XCoordRotation_SetRotation_* ниже), вызвать
        // SetRotation() самим, вручную, из pointerData.delta. СТАСЯН ПРОВЕРИЛ В ИГРЕ —
        // результат оказался ложным: CurrentYaw в логах менялся ожидаемо (плавно, в
        // обе стороны по мышке), НО визуально тело персонажа не поворачивалось вообще —
        // вместо этого по модели побежали блики/отражения, будто движется само освещение
        // (особенно заметно на стёклах очков — вспыхивают красным то в одном кадре, то
        // гаснут в следующем). Значит SetRotation() на Transform, на который мы вручную
        // навели __instance._rotator (playerModelView.transform после пересборки), не
        // является тем же самым Transform'ом, что реально определяет видимую ориентацию
        // силуэта — либо он что-то другое (не корневой transform модели), либо что-то ЕЩЁ
        // (не найденное) каждый кадр сбрасывает видимый поворot обратно, успевая оставить
        // только мимолётный скачок в освещении/бликах от одного кадра на рендере. Дальше
        // копать без доступа к декомпиляции IL-тела самого OnDrag()/SetRotation() (метаданные
        // ECMA-335 дают только сигнатуры, не тела методов — а это уже вне доступных здесь
        // инструментов) смысла нет — поэтому ручной привод ОТКЛЮЧЁН, остаётся только
        // диагностика (логи выше), чтобы не портить картинку лишним багом поверх старого.
        /*
        if (ServicesTabPatch._rotationNeedsManualDrive && rot != null && pointerData != null)
        {
            try
            {
                float speed = rot._rotationSpeed;
                float newYaw = rot.ClampYaw(rot.CurrentYaw + pointerData.delta.x * speed);
                rot.SetRotation(newYaw);
            }
            catch (System.Exception e)
            {
                Plugin.Logger.LogError($"TailorTrader PROBE: [цепочка-вращения] ручной привод вращения упал: {e}");
            }
        }
        */
    }

    public static void XCoordRotation_Rotate_Prefix(XCoordRotation __instance, float angle)
    {
        Plugin.Logger.LogInfo(
            $"TailorTrader PROBE: [цепочка-вращения] XCoordRotation.Rotate() ВЫЗВАН. angle={angle} CurrentYaw-до={__instance.CurrentYaw} target!=null={__instance._rotator != null}");
    }

    public static void XCoordRotation_Rotate_Postfix(XCoordRotation __instance, float angle)
    {
        Plugin.Logger.LogInfo(
            $"TailorTrader PROBE: [цепочка-вращения] XCoordRotation.Rotate() завершился. angle={angle} CurrentYaw-после={__instance.CurrentYaw}");
    }

    // IL2CPP сам предупредил при патче (Il2CppInterop warning в логе): Rotate(float) —
    // "маленький метод, который игра никогда не вызывает напрямую, вызовы инлайнятся,
    // реально зовётся SetRotation(Single) — патчить его, если только не достаётся через
    // делегат/рефлексию". И ПОДТВЕРДИЛОСЬ: за весь тест ни одного "Rotate() ВЫЗВАН" в
    // логе не появилось, хотя и DragTrigger.OnDrag, и TacticalClothingView.OnDrag
    // срабатывали десятки раз подряд с реальными ненулевыми дельтами мыши. Значит
    // TacticalClothingView.OnDrag на самом деле напрямую (через инлайн) зовёт
    // SetRotation(yaw), минуя Rotate(angle) целиком. Патчим SetRotation вместо Rotate,
    // чтобы увидеть: вызывается ли он вообще в "безоружном" состоянии, и с каким yaw.
    public static void XCoordRotation_SetRotation_Prefix(XCoordRotation __instance, float yaw)
    {
        Plugin.Logger.LogInfo(
            $"TailorTrader PROBE: [цепочка-вращения] XCoordRotation.SetRotation() ВЫЗВАН. yaw-аргумент={yaw} CurrentYaw-до={__instance.CurrentYaw}");
    }

    public static void XCoordRotation_SetRotation_Postfix(XCoordRotation __instance, float yaw)
    {
        Plugin.Logger.LogInfo(
            $"TailorTrader PROBE: [цепочка-вращения] XCoordRotation.SetRotation() завершился. yaw-аргумент={yaw} CurrentYaw-после={__instance.CurrentYaw}");
    }
}
