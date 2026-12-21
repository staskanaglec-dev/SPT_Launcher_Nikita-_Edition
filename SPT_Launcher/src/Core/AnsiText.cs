using System.Text.RegularExpressions;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace SptLauncher;

/// <summary>
/// Разбирает ANSI SGR-коды цвета (\x1b[...m), которые пишет в свой stdout сам SPT.Server.exe
/// (как в оригинальном окне консоли), и превращает строки лога в Avalonia Inline-ы с теми же
/// цветами — вместо того, чтобы либо показывать мусорные escape-символы как текст, либо
/// обесцвечивать весь лог до одного цвета темы лаунчера.
///
/// ВАЖНО: сервер красит консоль не простыми 16-цветными кодами (30-37/90-97), а через
/// библиотеку логирования (Serilog), которая шлёт 24-битный truecolor — "\x1b[38;2;R;G;Bm" —
/// и изредка 256-цветную палитру — "\x1b[38;5;Nm". Это составные коды: номера 38/2/R/G/B (или
/// 38/5/N) идут одной пачкой через ';' и должны разбираться вместе, не по отдельности — иначе
/// (как было в первой версии этого файла) R/G/B просто теряются и всё красится в цвет темы.
/// Обычные 16-цветные коды тоже поддержаны — как запасной вариант для систем, где сервер
/// запущен в режиме, не умеющем в truecolor (там Serilog сам падает на них).
/// </summary>
/// <remarks>
/// EN: Parses ANSI SGR color codes (\x1b[...m) that SPT.Server.exe itself writes to its stdout
/// (as in the original console window), and turns log lines into Avalonia Inlines with the same
/// colors — instead of either showing garbage escape characters as text, or
/// discoloring the whole log to a single launcher theme color.
///
/// IMPORTANT: the server doesn't color the console with plain 16-color codes (30-37/90-97), but through
/// a logging library (Serilog), which sends 24-bit truecolor — "\x1b[38;2;R;G;Bm" —
/// and occasionally a 256-color palette — "\x1b[38;5;Nm". These are composite codes: the numbers 38/2/R/G/B (or
/// 38/5/N) come in one batch separated by ';' and must be parsed together, not individually — otherwise
/// (as was the case in the first version of this file) R/G/B simply get lost and everything is colored with the theme color.
/// Plain 16-color codes are also supported — as a fallback for systems where the server
/// runs in a mode that doesn't support truecolor (there Serilog itself falls back to them).
/// </remarks>
public static class AnsiText
{
    static readonly Regex Sgr = new("\u001b\\[([0-9;]*)m", RegexOptions.Compiled);

    static readonly Color[] Standard16 =
    {
        Color.Parse("#0C0C0C"), Color.Parse("#C50F1F"), Color.Parse("#13A10E"), Color.Parse("#C19C00"),
        Color.Parse("#0037DA"), Color.Parse("#881798"), Color.Parse("#3A96DD"), Color.Parse("#CCCCCC"),
        Color.Parse("#767676"), Color.Parse("#E74856"), Color.Parse("#16C60C"), Color.Parse("#F9F1A5"),
        Color.Parse("#3B78FF"), Color.Parse("#B4009E"), Color.Parse("#61D6D6"), Color.Parse("#F2F2F2"),
    };

    // 256-цветная ANSI-палитра: 0-15 стандартные, 16-231 куб 6x6x6, 232-255 градации серого.
    // EN: 256-color ANSI palette: 0-15 standard, 16-231 a 6x6x6 cube, 232-255 grayscale.
    static Color Palette256(int n)
    {
        if (n < 16) return Standard16[n];
        if (n <= 231)
        {
            n -= 16;
            var levels = new byte[] { 0, 95, 135, 175, 215, 255 };
            var r = levels[n / 36 % 6]; var g = levels[n / 6 % 6]; var b = levels[n % 6];
            return Color.FromRgb(r, g, b);
        }
        var v = (byte)(8 + (n - 232) * 10);
        return Color.FromRgb(v, v, v);
    }

    static IBrush Solid(Color c) => new SolidColorBrush(c);

    /// <summary>Строит список Inline-ов (Run + LineBreak) для набора строк лога, сохраняя их цвет.</summary>
    /// <remarks>EN: Builds a list of Inlines (Run + LineBreak) for a set of log lines, preserving their color.</remarks>
    public static List<Inline> Build(IReadOnlyList<string> lines, IBrush defaultFg)
    {
        var result = new List<Inline>();
        IBrush? fg = null;

        for (var li = 0; li < lines.Count; li++)
        {
            var line = lines[li];
            var pos = 0;
            foreach (Match m in Sgr.Matches(line))
            {
                if (m.Index > pos) result.Add(new Run(line.Substring(pos, m.Index - pos)) { Foreground = fg ?? defaultFg });
                pos = m.Index + m.Length;

                var parts = m.Groups[1].Value;
                var codes = parts.Length == 0 ? new[] { 0 } : Array.ConvertAll(parts.Split(';'), s => int.TryParse(s, out var n) ? n : 0);

                for (var i = 0; i < codes.Length; i++)
                {
                    var c = codes[i];
                    if (c == 0) { fg = null; }
                    else if (c == 38 && i + 1 < codes.Length)
                    {
                        if (codes[i + 1] == 2 && i + 4 < codes.Length)
                        {
                            fg = Solid(Color.FromRgb((byte)codes[i + 2], (byte)codes[i + 3], (byte)codes[i + 4]));
                            i += 4;
                        }
                        else if (codes[i + 1] == 5 && i + 2 < codes.Length)
                        {
                            fg = Solid(Palette256(codes[i + 2]));
                            i += 2;
                        }
                    }
                    else if (c == 39) fg = null;
                    else if (c is >= 30 and <= 37) fg = Solid(Standard16[c - 30]);
                    else if (c is >= 90 and <= 97) fg = Solid(Standard16[c - 90 + 8]);
                    // 1/22 (жирный), 40-49/100-107 (фон) и прочие SGR-коды сервер почти не использует
                    // для цвета текста — пропускаем, чтобы не портить уже определённый fg.
                    // EN: 1/22 (bold), 40-49/100-107 (background) and other SGR codes are almost never used
                    // by the server for text color — skip them so as not to break an already-determined fg.
                }
            }
            if (pos < line.Length) result.Add(new Run(line.Substring(pos)) { Foreground = fg ?? defaultFg });
            if (li < lines.Count - 1) result.Add(new LineBreak());
        }
        return result;
    }
}
