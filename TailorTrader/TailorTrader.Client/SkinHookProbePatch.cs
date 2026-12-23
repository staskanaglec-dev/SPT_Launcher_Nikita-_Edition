using System;
using EFT.Visual;
using HarmonyLib;

namespace TailorTrader.Client;

// Этап "подтверждение хука": просто логируем каждый вызов ApplySkin() на тех 4 классах,
// что отвечают за визуал надетой брони/шлема/разгрузки/рюкзака (CustomSkin<T> в
// Assembly-CSharp.dll — найдено через System.Reflection.Metadata, см. переписку).
// Никакой подмены материала здесь ещё нет — сначала нужно увидеть в логе, что хук
// реально срабатывает при надевании брони, и в каком порядке/как часто, прежде чем
// писать боевую логику поверх SkinnedMeshRenderer.
public static class SkinHookProbePatch
{
    // VestSkin/HeadSkin/BackpackSkin сами ApplySkin() не объявляют — патчится закрытый generic-метод
    // на CustomSkin<T> (см. Plugin.cs), поэтому __instance здесь должен быть типа CustomSkin<T>,
    // а не подкласса — иначе Harmony не может сопоставить параметр с патченным методом.
    public static void VestSkin_ApplySkin_Postfix(CustomSkin<VestSkinData> __instance)
    {
        Log("VestSkin", __instance.SkinnedMeshRenderer);
    }

    public static void HeadSkin_ApplySkin_Postfix(CustomSkin<HeadSkinData> __instance)
    {
        Log("HeadSkin", __instance.SkinnedMeshRenderer);
    }

    [HarmonyPatch(typeof(TorsoSkin), nameof(TorsoSkin.ApplySkin))]
    [HarmonyPostfix]
    public static void TorsoSkin_ApplySkin_Postfix(TorsoSkin __instance)
    {
        Log("TorsoSkin", __instance.SkinnedMeshRenderer);
    }

    public static void BackpackSkin_ApplySkin_Postfix(CustomSkin<BackpackSkinData> __instance)
    {
        Log("BackpackSkin", __instance.SkinnedMeshRenderer);
    }

    private static void Log(string label, object renderer)
    {
        try
        {
            Plugin.Logger.LogInfo(
                $"TailorTrader PROBE: {label}.ApplySkin() сработал. SkinnedMeshRenderer="
                + (renderer != null ? renderer.ToString() : "null"));
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"TailorTrader PROBE: {label}.ApplySkin() сработал, но не смог прочитать SkinnedMeshRenderer: {e.Message}");
        }
    }
}
