using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using System.Globalization;

namespace SptLauncher;

/// <summary>Страница настроек клиентского мода BD-Scourge sound detected (бывш. BossSense,
/// BepInEx/plugins/BossSense/BossSense.dll, GUID не менялся — com.stas.bosssense, чтобы не терять
/// уже сохранённый конфиг). Читает/пишет BepInEx/config/com.stas.bosssense.cfg (см. BepInExConfig).
///
/// Мод предупреждает звуком о близости Scourge/Black Division (без точных координат на экране),
/// работает циклами: один раз звук "Обнаружение" на дальней дистанции → нарастающий звук "Контакт"
/// при сближении → полная тишина вплотную → кулдаун перед новым циклом (подробности см. Plugin.cs).
/// Здесь — ровно то, что попросил Стасян: общий вкл/выкл мода и отдельно вкл/выкл + громкость для
/// каждого из двух звуков. Дистанции/кулдаун трогать тут не нужно — остаются как есть в конфиге.</summary>
public static class BossSenseSettingsPage
{
    const string Guid = "com.stas.bosssense";

    public static Control Build(MainWindow w, string gameDir, Action back)
    {
        var path = Path.Combine(gameDir, "BepInEx", "config", Guid + ".cfg");
        if (!File.Exists(path))
        {
            return new StackPanel
            {
                Spacing = 16,
                Children =
                {
                    Ui.Title(Loc.T("bsTitle"), Ui.Btn(Loc.T("back"), back)),
                    Ui.Txt(Loc.T("bsCfgMissing", path), 14, Ui.Danger, wrap: true),
                },
            };
        }

        var cfg = BepInExConfig.Parse(path);

        var modEnabledOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "General", "Enabled", true), OnContent = "", OffContent = "" };

        var detectionOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "General", "DetectionEnabled", true), OnContent = "", OffContent = "" };
        var detectionVolume = new Slider { Minimum = 0, Maximum = 100, Value = BepInExConfig.GetFloat(cfg, "General", "DetectionVolume", 0.35f) * 100, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };

        var contactOn = new ToggleSwitch { IsChecked = BepInExConfig.GetBool(cfg, "General", "ContactEnabled", true), OnContent = "", OffContent = "" };
        var contactVolume = new Slider { Minimum = 0, Maximum = 100, Value = BepInExConfig.GetFloat(cfg, "General", "ContactVolume", 1f) * 100, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };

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

        Control Section(string title, params Control[] items)
        {
            var p = new StackPanel { Spacing = 10 };
            p.Children.Add(Ui.Txt(title.ToUpperInvariant(), 13, Ui.Accent, bold: true));
            foreach (var i in items) p.Children.Add(i);
            return Ui.Card(p);
        }

        void Save()
        {
            BepInExConfig.SetBool(path, "General", "Enabled", modEnabledOn.IsChecked == true);
            BepInExConfig.SetBool(path, "General", "DetectionEnabled", detectionOn.IsChecked == true);
            BepInExConfig.SetFloat(path, "General", "DetectionVolume", (float)(detectionVolume.Value / 100.0));
            BepInExConfig.SetBool(path, "General", "ContactEnabled", contactOn.IsChecked == true);
            BepInExConfig.SetFloat(path, "General", "ContactVolume", (float)(contactVolume.Value / 100.0));
            w.Toast(Loc.T("setSaved"));
        }

        var scrollBody = new StackPanel
        {
            Spacing = 16,
            Children =
            {
                Section(Loc.T("bsModEnabled"),
                    ToggleRow(Loc.T("bsModEnabled"), modEnabledOn),
                    Ui.Txt(Loc.T("bsModEnabledHint"), 12, Ui.Muted, wrap: true)),
                Section(Loc.T("bsDetection"),
                    ToggleRow(Loc.T("bsDetectionEnabled"), detectionOn),
                    SliderRow(Loc.T("bsDetectionVolume"), detectionVolume, "{0:0}%"),
                    Ui.Txt(Loc.T("bsDetectionHint"), 12, Ui.Muted, wrap: true)),
                Section(Loc.T("bsContact"),
                    ToggleRow(Loc.T("bsContactEnabled"), contactOn),
                    SliderRow(Loc.T("bsContactVolume"), contactVolume, "{0:0}%"),
                    Ui.Txt(Loc.T("bsContactHint"), 12, Ui.Muted, wrap: true)),
                Ui.Txt(Loc.T("bsRestartHint"), 12, Ui.Muted, wrap: true),
            },
        };

        var saveBtn = Ui.Btn(Loc.T("save"), Save, accent: true);
        var titleRow = Ui.Title(Loc.T("bsTitle"), Ui.Btn(Loc.T("back"), back), saveBtn);
        var scroll = new ScrollViewer { Content = scrollBody, Margin = new Thickness(0, 16, 0, 0) };

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        Grid.SetRow(titleRow, 0);
        Grid.SetRow(scroll, 1);
        grid.Children.Add(titleRow);
        grid.Children.Add(scroll);

        return new Border { Padding = new Thickness(24), Child = grid };
    }
}
