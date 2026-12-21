using System.Reflection;
using System.Runtime.InteropServices;

namespace SptLauncher;

/// <summary>
/// Звуки интерфейса. Windows: WAV (PCM16) масштабируется под громкость и играется через winmm PlaySound.
/// «Играть» (queue_ready.wav) прерывает всё; наведение (volume_check.wav) никого не прерывает.
/// </summary>
public static class Sfx
{
    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", ExactSpelling = true)]
    static extern bool PlaySound(IntPtr pszSound, IntPtr hmod, uint fdwSound);

    const uint SND_ASYNC = 0x0001, SND_NODEFAULT = 0x0002, SND_MEMORY = 0x0004, SND_NOSTOP = 0x0010;

    sealed class Clip
    {
        public required string Resource;
        public byte[]? Fmt;        // 16 байт блока fmt
        public byte[]? Pcm;        // исходные сэмплы PCM16
        public bool Loaded;
        public int LastVolume = -1;
        public IntPtr Current;
        public readonly List<IntPtr> Buffers = new();
    }

    static readonly Clip Start = new() { Resource = "queue_ready.wav" };
    static readonly Clip Hov = new() { Resource = "volume_check.wav" };
    static readonly object Gate = new();
    static long _lastHoverTicks;

    public static void PlayStart() => Play(Start, AppState.I.S.SoundPlayVolume, interrupt: true);

    public static void Hover()
    {
        var now = Environment.TickCount64;
        if (now - _lastHoverTicks < 60) return; // не дребезжим при быстром движении мыши
        _lastHoverTicks = now;
        Play(Hov, AppState.I.S.SoundHoverVolume, interrupt: false);
    }

    /// <summary>Короткий пример при настройке громкости.</summary>
    public static void Preview(bool startSound)
    {
        if (startSound) PlayStart(); else Play(Hov, AppState.I.S.SoundHoverVolume, interrupt: true);
    }

    static void Play(Clip c, int volume, bool interrupt)
    {
        if (!OperatingSystem.IsWindows() || volume <= 0) return;
        try
        {
            lock (Gate)
            {
                var ptr = Buffer(c, Math.Clamp(volume, 0, 100));
                if (ptr == IntPtr.Zero) return;
                var flags = SND_MEMORY | SND_ASYNC | SND_NODEFAULT | (interrupt ? 0u : SND_NOSTOP);
                PlaySound(ptr, IntPtr.Zero, flags);
            }
        }
        catch (Exception ex) { Log.Error("Sfx", ex); }
    }

    // ---------- подготовка буфера нужной громкости ----------
    static IntPtr Buffer(Clip c, int volume)
    {
        if (!c.Loaded) Load(c);
        if (c.Pcm == null || c.Fmt == null) return IntPtr.Zero;
        if (c.LastVolume == volume && c.Current != IntPtr.Zero) return c.Current;

        // ползунок → усиление: квадратичная кривая ближе к тому, как слышит ухо
        var v = volume / 100.0;
        var gain = v * v;

        var pcm = c.Pcm;
        var wav = new byte[44 + pcm.Length];
        Write(wav, 0, "RIFF"); BitConverter.GetBytes(36 + pcm.Length).CopyTo(wav, 4);
        Write(wav, 8, "WAVE"); Write(wav, 12, "fmt "); BitConverter.GetBytes(16).CopyTo(wav, 16);
        c.Fmt.CopyTo(wav, 20);
        Write(wav, 36, "data"); BitConverter.GetBytes(pcm.Length).CopyTo(wav, 40);
        for (var i = 0; i + 1 < pcm.Length; i += 2)
        {
            var s = (short)(pcm[i] | (pcm[i + 1] << 8));
            var o = (short)Math.Clamp((int)Math.Round(s * gain), short.MinValue, short.MaxValue);
            wav[44 + i] = (byte)(o & 0xFF);
            wav[45 + i] = (byte)((o >> 8) & 0xFF);
        }

        var mem = Marshal.AllocHGlobal(wav.Length);
        Marshal.Copy(wav, 0, mem, wav.Length);
        c.Current = mem; c.LastVolume = volume;
        c.Buffers.Add(mem);
        // старые буферы освобождаем с запасом: самый свежий и два предыдущих могут ещё играть
        while (c.Buffers.Count > 3)
        {
            // буфер мог ещё играть — сначала останавливаем звук, иначе winmm читал бы освобождённую память (вылет)
            PlaySound(IntPtr.Zero, IntPtr.Zero, 0);
            Marshal.FreeHGlobal(c.Buffers[0]); c.Buffers.RemoveAt(0);
        }
        return mem;
    }

    static void Write(byte[] b, int at, string s) { for (var i = 0; i < s.Length; i++) b[at + i] = (byte)s[i]; }

    // ---------- чтение встроенного WAV ----------
    static void Load(Clip c)
    {
        c.Loaded = true;
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(c.Resource);
            if (s == null) return;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            var d = ms.ToArray();
            if (d.Length < 44 || d[0] != 'R' || d[8] != 'W') return;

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
                    if (format == 1 && bits == 16) c.Fmt = d.AsSpan(body, 16).ToArray();
                }
                else if (id == "data") c.Pcm = d.AsSpan(body, size).ToArray();
                pos = body + size + (size & 1);
            }
            if (c.Fmt == null) c.Pcm = null; // не PCM16 — не играем, чтобы не было шума
        }
        catch (Exception ex) { Log.Error("Sfx load " + c.Resource, ex); }
    }
}
