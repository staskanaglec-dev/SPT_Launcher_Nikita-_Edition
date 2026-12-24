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
}
