using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TailorTrader.Client;

// Общий хелпер загрузки PNG-рескинов с диска (из папки плагина: BepInEx/plugins/TailorTrader/stickers/...).
// Кэшируем по полному пути, чтобы не декодировать один и тот же PNG заново при каждой смене предмета.
public static class TextureUtil
{
    private static readonly Dictionary<string, Texture2D> Cache = new();

    public static string PluginDir =>
        Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);

    public static Texture2D LoadPng(params string[] relativeParts)
    {
        string path = Path.Combine(PluginDir, Path.Combine(relativeParts));

        if (Cache.TryGetValue(path, out var cached))
        {
            return cached;
        }

        if (!File.Exists(path))
        {
            Plugin.Logger.LogWarning($"TailorTrader: текстура не найдена: {path}");
            return null;
        }

        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            var tex = new Texture2D(2, 2);
            if (!ImageConversion.LoadImage(tex, bytes))
            {
                Plugin.Logger.LogError($"TailorTrader: не смог декодировать PNG: {path}");
                return null;
            }

            Cache[path] = tex;
            Plugin.Logger.LogInfo($"TailorTrader: текстура загружена ({tex.width}x{tex.height}): {path}");
            return tex;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"TailorTrader: ошибка загрузки текстуры {path}: {e}");
            return null;
        }
    }
}
