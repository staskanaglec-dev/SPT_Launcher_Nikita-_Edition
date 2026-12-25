using System.Reflection;
using Avalonia.Media.Imaging;

namespace SptLauncher;

/// <summary>Сервисный режим → «Заменить файл»: разрешает подмену только файлом СТРОГО того же формата
/// (расширение) и размера (пиксели — для картинок; частота дискретизации/каналы/разрядность — для
/// звука PCM16 WAV), что и у текущего файла, — чтобы случайным неподходящим файлом не сломать разметку
/// или не оставить лаунчер без звука. Сами подменённые файлы хранятся через AssetOverrides.</summary>
/// <remarks>EN: Service Mode → "Replace file": only allows a replacement with a file that STRICTLY
/// matches the format (extension) and size (pixels — for images; sample rate/channels/bit depth — for
/// PCM16 WAV sound) of the current file, to avoid breaking the layout or leaving the launcher without
/// sound because of an unsuitable file. The replaced files themselves are stored via AssetOverrides.</remarks>
public static class AssetReplaceService
{
    public static bool IsImage(string resourceName) =>
        resourceName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
        resourceName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
        resourceName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);

    public static bool IsSound(string resourceName) => resourceName.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);

    /// <summary>Возвращает null при успехе, иначе — готовый к показу пользователю текст предупреждения.</summary>
    /// <remarks>EN: Returns null on success, otherwise — a warning text ready to show the user.</remarks>
    public static string? Validate(string resourceName, string candidatePath)
    {
        var ext = Path.GetExtension(resourceName);
        if (!candidatePath.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            return Loc.T("svcFmtMismatch", ext);

        if (IsImage(resourceName))
        {
            Avalonia.PixelSize cur, cand;
            try
            {
                using var curStream = AssetOverrides.Open(resourceName) ?? Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
                if (curStream == null) return Loc.T("svcNoOriginal");
                using var curBmp = new Bitmap(curStream);
                cur = curBmp.PixelSize;
            }
            catch (Exception ex) { return Loc.T("svcReadErr", ex.Message); }
            try
            {
                using var fs = File.OpenRead(candidatePath);
                using var candBmp = new Bitmap(fs);
                cand = candBmp.PixelSize;
            }
            catch (Exception ex) { return Loc.T("svcReadErr", ex.Message); }
            if (cur.Width != cand.Width || cur.Height != cand.Height)
                return Loc.T("svcSizeMismatch", cur.Width, cur.Height, cand.Width, cand.Height);
            return null;
        }

        if (IsSound(resourceName))
        {
            var curFmt = Sfx.GetFmtBytes(resourceName);
            if (curFmt == null) return Loc.T("svcNoOriginal");
            byte[]? candFmt;
            try { candFmt = ReadWavFmt(candidatePath); }
            catch (Exception ex) { return Loc.T("svcReadErr", ex.Message); }
            if (candFmt == null) return Loc.T("svcWavUnsupported");
            if (!curFmt.AsSpan().SequenceEqual(candFmt)) return Loc.T("svcWavFmtMismatch");
            return null;
        }

        return Loc.T("svcUnknownType");
    }

    /// <summary>Читает 16 байт блока fmt WAV-файла с диска (только несжатый PCM16 — как и Sfx.Load).</summary>
    /// <remarks>EN: Reads the 16 bytes of a WAV file's fmt chunk from disk (uncompressed PCM16 only — same as Sfx.Load).</remarks>
    static byte[]? ReadWavFmt(string path)
    {
        var d = File.ReadAllBytes(path);
        if (d.Length < 44 || d[0] != 'R' || d[8] != 'W') return null;
        var pos = 12;
        while (pos + 8 <= d.Length)
        {
            var id = System.Text.Encoding.ASCII.GetString(d, pos, 4);
            var size = BitConverter.ToInt32(d, pos + 4);
            var body = pos + 8;
            if (size < 0 || body + size > d.Length) size = Math.Max(0, d.Length - body);
            if (id == "fmt " && size >= 16)
            {
                var format = BitConverter.ToUInt16(d, body);
                var bits = BitConverter.ToUInt16(d, body + 14);
                return format == 1 && bits == 16 ? d.AsSpan(body, 16).ToArray() : null;
            }
            pos = body + size + (size & 1);
        }
        return null;
    }

    public static void Apply(string resourceName, string sourcePath)
    {
        AssetOverrides.Install(resourceName, sourcePath);
        if (IsImage(resourceName)) Assets.InvalidateCache(resourceName);
        if (IsSound(resourceName)) Sfx.InvalidateCache();
        var d = LayoutService.I.Data;
        if (!d.ReplacedAssets.Contains(resourceName)) d.ReplacedAssets.Add(resourceName);
        d.Save();
    }

    public static void Reset(string resourceName)
    {
        AssetOverrides.Remove(resourceName);
        if (IsImage(resourceName)) Assets.InvalidateCache(resourceName);
        if (IsSound(resourceName)) Sfx.InvalidateCache();
        LayoutService.I.Data.ReplacedAssets.Remove(resourceName);
        LayoutService.I.Data.Save();
    }
}
