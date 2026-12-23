using System;
using System.IO;
using EFT.Visual;
using HarmonyLib;
using UnityEngine;

namespace TailorTrader.Client;

// Этап "подтверждение хука": логируем каждый вызов ApplySkin() на тех 4 классах, что отвечают
// за визуал надетой брони/шлема/разгрузки/рюкзака (CustomSkin<T> в Assembly-CSharp.dll — найдено
// через System.Reflection.Metadata, см. переписку).
//
// ВАЖНО (известная засада IL2CPP): CustomSkin<VestSkinData>/<HeadSkinData>/<BackpackSkinData>.ApplySkin
// у IL2CPP оказались одним и тем же разделяемым (generic-shared) нативным методом — когда срабатывает
// РЕАЛЬНОЕ изменение (например, смена шлема), Harmony вызывает ВСЕ ТРИ зарегистрированных постфикса
// на одном и том же настоящем объекте, просто обёрнутом в разные C#-типы через разные сигнатуры
// постфиксов. Из-за этого в логе раньше казалось, что Vest/Head/Backpack срабатывают одновременно с
// ОДИНАКОВЫМ SkinnedMeshRenderer. Чинится просто: __instance.GetType() у IL2CPP-объекта возвращает
// РЕАЛЬНЫЙ runtime-класс объекта (а не тип, которым был объявлен параметр постфикса), так что фильтруем
// по нему — тогда из трёх вызовов реальную работу делает только тот, где GetType() и правда совпадает.
public static class SkinHookProbePatch
{
    public static void VestSkin_ApplySkin_Postfix(CustomSkin<VestSkinData> __instance)
    {
        if (!IsRealType(__instance, "VestSkin")) return;
        Log("VestSkin", __instance.SkinnedMeshRenderer);
    }

    public static void HeadSkin_ApplySkin_Postfix(CustomSkin<HeadSkinData> __instance)
    {
        if (!IsRealType(__instance, "HeadSkin")) return;
        Log("HeadSkin", __instance.SkinnedMeshRenderer);

        // ВАЖНОЕ ОТКРЫТИЕ: HeadSkinData.Base/FaceCover оказались типа Mesh, а не Texture2D/Material —
        // у игры это система подмены ГЕОМЕТРИИ (голова+шлем склеены в один skinned-mesh ради правильной
        // деформации по скелету шеи/головы), а не текстур. Поэтому renderer.material (один) взял
        // материал ЛИЦА/ГОЛОВЫ — первый сабмеш, не шлема. Сначала разбираемся, из скольких материалов
        // состоит этот рендерер и как они называются, прежде чем красить что-либо вслепую.
        DumpMaterials("HeadSkin", __instance.SkinnedMeshRenderer, __instance.Data);

        // HeadSkinData — это подгонка ГОЛОВЫ персонажа под шлем (меши "BEAR_head_4_*"), а не сам
        // шлем. Сам шлем как предмет рисуется где-то отдельно (свой рендерер на скелете персонажа,
        // как и у рюкзака). Поднимаемся от рендерера головы до корня персонажа и перебираем ВСЕ
        // рендереры в этом поддереве — так найдём реальный меш/материал шлема "airframe" по имени.
        DumpAllRenderersUnderRoot(__instance.SkinnedMeshRenderer);
    }

    [HarmonyPatch(typeof(TorsoSkin), nameof(TorsoSkin.ApplySkin))]
    [HarmonyPostfix]
    public static void TorsoSkin_ApplySkin_Postfix(TorsoSkin __instance)
    {
        Log("TorsoSkin", __instance.SkinnedMeshRenderer);
    }

    public static void BackpackSkin_ApplySkin_Postfix(CustomSkin<BackpackSkinData> __instance)
    {
        if (!IsRealType(__instance, "BackpackSkin")) return;
        Log("BackpackSkin", __instance.SkinnedMeshRenderer);
    }

    private static bool IsRealType(object instance, string expectedTypeName)
    {
        try
        {
            string actual = instance?.GetType().Name;
            bool match = actual == expectedTypeName;
            if (!match)
            {
                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE: пропускаем — постфикс объявлен для \"{expectedTypeName}\", а реальный тип объекта \"{actual}\" (IL2CPP generic-sharing, это ожидаемо).");
            }
            return match;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"TailorTrader PROBE: IsRealType упал: {e.Message}");
            return false;
        }
    }

    private static void DumpMaterials(string label, SkinnedMeshRenderer renderer, HeadSkinData data)
    {
        if (renderer == null)
        {
            Plugin.Logger.LogWarning($"TailorTrader PROBE: DumpMaterials({label}) — renderer == null");
            return;
        }

        try
        {
            Plugin.Logger.LogInfo(
                $"TailorTrader PROBE: [{label}] Data.Base={(data?.Base != null ? data.Base.name : "null")} Data.FaceCover={(data?.FaceCover != null ? data.FaceCover.name : "null")}");

            var mesh = renderer.sharedMesh;
            Plugin.Logger.LogInfo(
                $"TailorTrader PROBE: [{label}] sharedMesh=\"{(mesh != null ? mesh.name : "null")}\" subMeshCount={(mesh != null ? mesh.subMeshCount : -1)}");

            var mats = renderer.sharedMaterials;
            Plugin.Logger.LogInfo($"TailorTrader PROBE: [{label}] sharedMaterials.Length={mats.Length}");
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                string texName = "null";
                try { texName = m != null && m.mainTexture != null ? m.mainTexture.name : "null"; } catch { }
                Plugin.Logger.LogInfo(
                    $"TailorTrader PROBE: [{label}]   material[{i}] name=\"{(m != null ? m.name : "null")}\" shader=\"{(m != null ? m.shader.name : "null")}\" mainTexture=\"{texName}\"");
            }
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: DumpMaterials({label}) упал: {e}");
        }
    }

    private static void DumpAllRenderersUnderRoot(SkinnedMeshRenderer anyRenderer)
    {
        if (anyRenderer == null)
        {
            Plugin.Logger.LogWarning("TailorTrader PROBE: DumpAllRenderersUnderRoot — anyRenderer == null");
            return;
        }

        try
        {
            Transform root = anyRenderer.transform;
            while (root.parent != null)
            {
                root = root.parent;
            }

            Plugin.Logger.LogInfo($"TailorTrader PROBE: корень персонажа = \"{root.name}\" — перебираю все рендереры внутри...");

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Plugin.Logger.LogInfo($"TailorTrader PROBE: найдено рендереров в поддереве: {renderers.Length}");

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
                    $"TailorTrader PROBE:   renderer[{i}] GameObject=\"{r.gameObject.name}\" type={r.GetType().Name} materials=[{matNames}]");
            }
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: DumpAllRenderersUnderRoot упал: {e}");
        }
    }

    private static Texture2D _cachedTestTexture;

    private static void TryApplyTestTexture(SkinnedMeshRenderer renderer)
    {
        if (renderer == null)
        {
            Plugin.Logger.LogWarning("TailorTrader PROBE: TryApplyTestTexture — renderer == null");
            return;
        }

        try
        {
            if (_cachedTestTexture == null)
            {
                string pluginDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                string texturePath = Path.Combine(pluginDir, "stickers", "airframe", "cyber.png");

                if (!File.Exists(texturePath))
                {
                    Plugin.Logger.LogWarning($"TailorTrader PROBE: тестовая текстура не найдена: {texturePath}");
                    return;
                }

                byte[] bytes = File.ReadAllBytes(texturePath);
                var tex = new Texture2D(2, 2);
                if (!ImageConversion.LoadImage(tex, bytes))
                {
                    Plugin.Logger.LogError("TailorTrader PROBE: ImageConversion.LoadImage не смог декодировать cyber.png");
                    return;
                }

                _cachedTestTexture = tex;
                Plugin.Logger.LogInfo($"TailorTrader PROBE: тестовая текстура cyber.png загружена ({tex.width}x{tex.height}).");
            }

            var material = renderer.material; // .material (не sharedMaterial) — создаёт свою копию, не трогает чужие объекты с тем же материалом
            material.mainTexture = _cachedTestTexture;

            Plugin.Logger.LogInfo($"TailorTrader PROBE: тестовая текстура применена на SkinnedMeshRenderer=\"{renderer.name}\".");
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader PROBE: TryApplyTestTexture упал: {e}");
        }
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
