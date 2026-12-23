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
    [HarmonyPatch(typeof(VestSkin), nameof(VestSkin.ApplySkin))]
    [HarmonyPostfix]
    public static void VestSkin_ApplySkin_Postfix(VestSkin __instance)
    {
        Log("VestSkin", __instance.SkinnedMeshRenderer);
    }

    [HarmonyPatch(typeof(HeadSkin), nameof(HeadSkin.ApplySkin))]
    [HarmonyPostfix]
    public static void HeadSkin_ApplySkin_Postfix(HeadSkin __instance)
    {
        Log("HeadSkin", __instance.SkinnedMeshRenderer);
    }

    [HarmonyPatch(typeof(TorsoSkin), nameof(TorsoSkin.ApplySkin))]
    [HarmonyPostfix]
    public static void TorsoSkin_ApplySkin_Postfix(TorsoSkin __instance)
    {
        Log("TorsoSkin", __instance.SkinnedMeshRenderer);
    }

    [HarmonyPatch(typeof(BackpackSkin), nameof(BackpackSkin.ApplySkin))]
    [HarmonyPostfix]
    public static void BackpackSkin_ApplySkin_Postfix(BackpackSkin __instance)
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
