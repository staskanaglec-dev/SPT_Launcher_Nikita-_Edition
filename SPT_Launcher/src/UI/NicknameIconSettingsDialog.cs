using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using System.Globalization;

namespace SptLauncher;

/// <summary>Окно настроек для клиентского мода NicknameIcon (BepInEx/plugins/NicknameIcon.dll).
/// Читает/пишет его собственный конфиг BepInEx (BepInEx/config/com.stas.nicknameicon.cfg,
/// см. BepInExConfig) и показывает живое превью — тот же ник с теми же радугой/пульсом/обводкой,
/// что реально рисует мод в игре (один в один формулы из Plugin.cs: AnimateTrackedNicknames).</summary>
/// <remarks>EN: Settings window for the NicknameIcon client mod (BepInEx/plugins/NicknameIcon.dll).
/// Reads/writes its own BepInEx config (BepInEx/config/com.stas.nicknameicon.cfg,
/// see BepInExConfig) and shows a live preview — the same nickname with the same rainbow/pulse/outline
/// that the mod actually draws in-game (formulas ported 1:1 from Plugin.cs: AnimateTrackedNicknames).</remarks>
public static class NicknameIconSettingsDialog
{
    const string Guid = "com.stas.nicknameicon";

    public static async Task Show(MainWindow owner, string gameDir)
    {
        var path = Path.Combine(gameDir, "BepInEx", "config", Guid + ".cfg");
        if (!File.Exists(path))
        {
            await Dialogs.Error(owner, Loc.T("niCfgMissing", path));
            return;
        }

        var cfg = BepInExConfig.Parse(path);

        var suffix = Dialogs.Input("", BepInExConfig.GetString(cfg, "General", "Suffix", " [TEST]"));

        var rainbowOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Rainbow", "Enabled", true), OnContent = "", OffContent = "" };
        var rainbowSpeed = new Slider { Minimum = 0.05, Maximum = 1.5, Value = BepInExConfig.GetFloat(cfg, "Rainbow", "Speed", 0.3f), MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };

        var pulseOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Pulse", "Enabled", true), OnContent = "", OffContent = "" };
        var pulseSpeed = new Slider { Minimum = 0.5, Maximum = 10, Value = BepInExConfig.GetFloat(cfg, "Pulse", "Speed", 4f), MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var pulseMinBrightness = new Slider { Minimum = 0, Maximum = 100, Value = BepInExConfig.GetFloat(cfg, "Pulse", "MinBrightness", 0.7f) * 100, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var pulseSizeMin = new Slider { Minimum = 50, Maximum = 100, Value = BepInExConfig.GetFloat(cfg, "Pulse", "SizeMinPercent", 95f), MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var pulseSizeMax = new Slider { Minimum = 100, Maximum = 200, Value = BepInExConfig.GetFloat(cfg, "Pulse", "SizeMaxPercent", 105f), MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };

        var outlineOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Outline", "Enabled", true), OnContent = "", OffContent = "" };
        var outlineWidth = new Slider { Minimum = 0, Maximum = 100, Value = BepInExConfig.GetFloat(cfg, "Outline", "Width", 0.2f) * 100, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var outlineAlpha = new Slider { Minimum = 0, Maximum = 100, Value = BepInExConfig.GetFloat(cfg, "Outline", "Alpha", 0.85f) * 100, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };

        var iconOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Icon", "Enabled", true), OnContent = "", OffContent = "" };
        var iconSyncColor = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "Icon", "SyncColorWithText", true), OnContent = "", OffContent = "" };
        var iconColorHex = Dialogs.Input("FFFFFF", BepInExConfig.GetString(cfg, "Icon", "Color", "FFFFFF"));
        var iconScale = new Slider { Minimum = 50, Maximum = 300, Value = BepInExConfig.GetFloat(cfg, "Icon", "ScaleMultiplier", 1.6f) * 100, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var iconSize = new Slider { Minimum = 10, Maximum = 60, Value = BepInExConfig.GetFloat(cfg, "Icon", "SizePixels", 24f), MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        var iconFileName = BepInExConfig.GetString(cfg, "Icon", "FileName", "6a69cb535f87600b9a0fe43f.png");

        // ---------- живое превью: те же формулы, что в Plugin.AnimateTrackedNicknames/SetupOutline ----------
        // EN: ---------- live preview: the same formulas as in Plugin.AnimateTrackedNicknames/SetupOutline ----------
        var previewName = AppState.I.Active?.Nickname;
        if (string.IsNullOrWhiteSpace(previewName)) previewName = "Tutor";

        var previewHost = new Canvas { Width = 260, Height = 44, ClipToBounds = false };
        var outlineBlocks = new TextBlock[8];
        for (var i = 0; i < 8; i++)
        {
            var tb = Ui.Txt("", 22, Brushes.Black, bold: true);
            outlineBlocks[i] = tb;
            previewHost.Children.Add(tb);
        }
        var mainBlock = Ui.Txt("", 22, Brushes.White, bold: true);
        previewHost.Children.Add(mainBlock);

        // Та же картинка, что реально грузит мод (seasonal-perks), тонированная через
        // OpacityMask — PNG монохромный на прозрачном фоне, так что заливка цветом поверх
        // его альфы даёт ровно тот же "тонированный значок", что и в игре.
        // EN: The same image the mod actually loads (seasonal-perks), tinted via
        // OpacityMask — the PNG is monochrome on a transparent background, so filling it with a color
        // over its alpha gives exactly the same "tinted icon" as in-game.
        Bitmap? iconBitmap = null;
        try
        {
            var iconPath = Path.Combine(gameDir, "SPT_Runtime", "SPT_Data", "images", "seasonal-perks", iconFileName);
            if (File.Exists(iconPath))
            {
                iconBitmap = new Bitmap(iconPath);
            }
        }
        catch { /* нет картинки — просто не показываем иконку в превью, не критично */ }
        /* EN: no image — just don't show the icon in the preview, not critical */

        var iconPreview = new Border
        {
            Width = 24,
            Height = 24,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = iconBitmap != null,
        };
        if (iconBitmap != null)
        {
            iconPreview.OpacityMask = new ImageBrush(iconBitmap) { Stretch = Stretch.Uniform };
        }

        var previewRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { iconPreview, previewHost },
        };

        var previewBg = new Border
        {
            Background = Ui.B("#141414"),
            BorderBrush = Ui.Line,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16),
            Child = previewRow,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        var startedAt = DateTime.UtcNow;
        void Tick()
        {
            var t = (float)(DateTime.UtcNow - startedAt).TotalSeconds;
            var text = previewName + (suffix.Text ?? "");

            var rainbow = rainbowOn.IsChecked == true;
            var hue = rainbow ? (t * (float)rainbowSpeed.Value) % 1f : 0f;
            var saturation = rainbow ? 0.85f : 0f;

            float brightness, sizePercent;
            if (pulseOn.IsChecked == true)
            {
                var phase = (MathF.Sin(t * (float)pulseSpeed.Value) + 1f) / 2f;
                var minB = (float)pulseMinBrightness.Value / 100f;
                brightness = minB + (1f - minB) * phase;
                sizePercent = (float)pulseSizeMin.Value + ((float)pulseSizeMax.Value - (float)pulseSizeMin.Value) * phase;
            }
            else { brightness = 1f; sizePercent = 100f; }

            var color = HsvToColor(hue, saturation, brightness);
            var fontSize = 22.0 * sizePercent / 100.0;

            mainBlock.Text = text;
            mainBlock.FontSize = fontSize;
            mainBlock.Foreground = new SolidColorBrush(color);

            var showOutline = outlineOn.IsChecked == true;
            var offsetPx = showOutline ? (float)outlineWidth.Value / 100f * 5f : 0f;
            var outlineOpacity = (float)outlineAlpha.Value / 100f;
            var dirs = new (double dx, double dy)[] { (-1, -1), (0, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1) };
            for (var i = 0; i < 8; i++)
            {
                var ob = outlineBlocks[i];
                ob.Text = text;
                ob.FontSize = fontSize;
                ob.Opacity = showOutline ? outlineOpacity : 0;
                Canvas.SetLeft(ob, dirs[i].dx * offsetPx);
                Canvas.SetTop(ob, dirs[i].dy * offsetPx);
            }
            Canvas.SetLeft(mainBlock, 0);
            Canvas.SetTop(mainBlock, 0);

            // IconEffectKinds: та же логика, что в Plugin.AnimateTrackedNicknames —
            // либо цвет синхронизирован с радугой/пульсом ника, либо фиксированный хекс.
            // EN: IconEffectKinds: same logic as in Plugin.AnimateTrackedNicknames —
            // either the color is synced to the nickname's rainbow/pulse, or it's a fixed hex.
            if (iconBitmap != null)
            {
                var showIcon = iconOn.IsChecked == true;
                iconPreview.IsVisible = showIcon;
                if (showIcon)
                {
                    var iColor = iconSyncColor.IsChecked == true
                        ? color
                        : (Color.TryParse("#" + (iconColorHex.Text ?? "FFFFFF").TrimStart('#'), out var parsed) ? parsed : Colors.White);
                    iconPreview.Background = new SolidColorBrush(iColor);
                    var baseSize = (float)iconSize.Value * (float)(iconScale.Value / 100.0);
                    iconPreview.Width = baseSize;
                    iconPreview.Height = baseSize;
                }
            }
        }
        Tick();

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        timer.Tick += (_, _) => Tick();
        timer.Start();

        // любое изменение ползунка/галочки/текста — сразу видно в превью (без ожидания тика);
        // Tick() и так перечитывает .Value/.IsChecked/.Text каждый кадр, этого достаточно.
        // EN: any slider/checkbox/text change is instantly visible in the preview (no need to wait for a tick);
        // Tick() already re-reads .Value/.IsChecked/.Text every frame anyway, so this is enough.

        Control SliderRow(string label, Slider s, string fmt)
        {
            var valueLabel = Ui.Txt("", 12, Ui.Muted);
            void Upd() => valueLabel.Text = string.Format(CultureInfo.InvariantCulture, fmt, s.Value);
            s.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) Upd(); };
            Upd();
            var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            header.Children.Add(Ui.Txt(label, 13, Ui.Muted));
            Grid.SetColumn(valueLabel, 1);
            header.Children.Add(valueLabel);
            return new StackPanel { Spacing = 2, Children = { header, s } };
        }

        Control ToggleRow(string label, ToggleSwitch sw)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var l = Ui.Txt(label, 14, wrap: true);
            l.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(l);
            Grid.SetColumn(sw, 1);
            g.Children.Add(sw);
            return g;
        }

        var body = new StackPanel
        {
            Spacing = 16,
            Width = 380,
            Children =
            {
                previewBg,
                Dialogs.Labeled(Loc.T("niSuffix"), suffix),
                new StackPanel { Spacing = 8, Children = { ToggleRow(Loc.T("niRainbow"), rainbowOn), SliderRow(Loc.T("niRainbowSpeed"), rainbowSpeed, "{0:0.00}") } },
                new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        ToggleRow(Loc.T("niPulse"), pulseOn),
                        SliderRow(Loc.T("niPulseSpeed"), pulseSpeed, "{0:0.0}"),
                        SliderRow(Loc.T("niPulseMinBrightness"), pulseMinBrightness, "{0:0}%"),
                        SliderRow(Loc.T("niPulseSizeMin"), pulseSizeMin, "{0:0}%"),
                        SliderRow(Loc.T("niPulseSizeMax"), pulseSizeMax, "{0:0}%"),
                    },
                },
                new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        ToggleRow(Loc.T("niOutline"), outlineOn),
                        SliderRow(Loc.T("niOutlineWidth"), outlineWidth, "{0:0}%"),
                        SliderRow(Loc.T("niOutlineAlpha"), outlineAlpha, "{0:0}%"),
                    },
                },
                new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        ToggleRow(Loc.T("niIcon"), iconOn),
                        ToggleRow(Loc.T("niIconSyncColor"), iconSyncColor),
                        Dialogs.Labeled(Loc.T("niIconColor"), iconColorHex),
                        SliderRow(Loc.T("niIconScale"), iconScale, "{0:0}%"),
                        SliderRow(Loc.T("niIconSize"), iconSize, "{0:0}px"),
                    },
                },
                Ui.Txt(Loc.T("niRestartHint"), 12, Ui.Muted, wrap: true),
            },
        };

        var scroll = new ScrollViewer { Content = body, MaxHeight = 480 };
        bool ok;
        try
        {
            ok = await Dialogs.Form(owner, Loc.T("niTitle"), scroll, Loc.T("save"), Loc.T("cancel"));
        }
        finally
        {
            timer.Stop();
        }
        if (!ok) return;

        BepInExConfig.SetValue(path, "General", "Suffix", suffix.Text ?? " [TEST]");

        BepInExConfig.SetBool(path, "Rainbow", "Enabled", rainbowOn.IsChecked == true);
        BepInExConfig.SetFloat(path, "Rainbow", "Speed", (float)rainbowSpeed.Value);

        BepInExConfig.SetBool(path, "Pulse", "Enabled", pulseOn.IsChecked == true);
        BepInExConfig.SetFloat(path, "Pulse", "Speed", (float)pulseSpeed.Value);
        BepInExConfig.SetFloat(path, "Pulse", "MinBrightness", (float)pulseMinBrightness.Value / 100f);
        BepInExConfig.SetFloat(path, "Pulse", "SizeMinPercent", (float)pulseSizeMin.Value);
        BepInExConfig.SetFloat(path, "Pulse", "SizeMaxPercent", (float)pulseSizeMax.Value);

        BepInExConfig.SetBool(path, "Outline", "Enabled", outlineOn.IsChecked == true);
        BepInExConfig.SetFloat(path, "Outline", "Width", (float)outlineWidth.Value / 100f);
        BepInExConfig.SetFloat(path, "Outline", "Alpha", (float)outlineAlpha.Value / 100f);

        BepInExConfig.SetBool(path, "Icon", "Enabled", iconOn.IsChecked == true);
        BepInExConfig.SetBool(path, "Icon", "SyncColorWithText", iconSyncColor.IsChecked == true);
        BepInExConfig.SetValue(path, "Icon", "Color", (iconColorHex.Text ?? "FFFFFF").TrimStart('#').ToUpperInvariant());
        BepInExConfig.SetFloat(path, "Icon", "ScaleMultiplier", (float)(iconScale.Value / 100.0));
        BepInExConfig.SetFloat(path, "Icon", "SizePixels", (float)iconSize.Value);

        owner.Toast(Loc.T("setSaved"));
    }

    /// <summary>Тот же алгоритм, что UnityEngine.Color.HSVToRGB (s=0 даёт белый, не зависящий от hue).</summary>
    /// <remarks>EN: The same algorithm as UnityEngine.Color.HSVToRGB (s=0 gives white, regardless of hue).</remarks>
    static Color HsvToColor(float h, float s, float v)
    {
        if (s <= 0f)
        {
            var g = (byte)Math.Clamp(v * 255f, 0, 255);
            return Color.FromRgb(g, g, g);
        }
        h = (h % 1f + 1f) % 1f * 6f;
        var i = (int)h;
        var f = h - i;
        var p = v * (1f - s);
        var q = v * (1f - s * f);
        var t = v * (1f - s * (1f - f));
        var (r, gg, b) = i switch
        {
            0 => (v, t, p),
            1 => (q, v, p),
            2 => (p, v, t),
            3 => (p, q, v),
            4 => (t, p, v),
            _ => (v, p, q),
        };
        byte C(float x) => (byte)Math.Clamp(x * 255f, 0, 255);
        return Color.FromRgb(C(r), C(gg), C(b));
    }
}
