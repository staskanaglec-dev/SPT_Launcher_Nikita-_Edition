using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;

namespace SptLauncher;

public static class SettingsPage
{
    public static Control Build(MainWindow w)
    {
        var s = AppState.I.S;

        // ---- игра ----
        // EN: ---- game ----
        var gamePath = new TextBox { Text = s.GamePath, Watermark = Loc.T("setGamePathAuto"), IsReadOnly = true, MinWidth = 320 };
        var browse = Ui.Btn("…", async () =>
        {
            var r = await w.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false, Title = Loc.T("setGamePath") });
            var path = r.FirstOrDefault()?.TryGetLocalPath();
            if (path == null) return;
            s.GamePath = path; gamePath.Text = path; s.Save(); w.Toast(Loc.T("setSaved"));
        });
        gamePath.IsEnabled = browse.IsEnabled = s.EnableGamePath;

        var useGamePath = Toggle(Loc.T("setGamePathOn"), s.EnableGamePath, v =>
        {
            s.EnableGamePath = v; gamePath.IsEnabled = browse.IsEnabled = v; s.Save();
        });

        var serverExe = new TextBox { Text = s.ServerExe, Watermark = "SPT.Server.exe", IsReadOnly = true, MinWidth = 320 };
        var browseExe = Ui.Btn("…", async () =>
        {
            var r = await w.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                Title = "SPT.Server.exe",
                FileTypeFilter = new[] { new FilePickerFileType("SPT.Server") { Patterns = new[] { "*.exe" } } },
            });
            var path = r.FirstOrDefault()?.TryGetLocalPath();
            if (path == null) return;
            s.ServerExe = path; serverExe.Text = path; s.Save(); w.Toast(Loc.T("setSaved"));
        });

        var flavorInfo = Ui.Txt("", 12, Ui.Muted, wrap: true, mono: true);
        void ShowFlavor() { var f = s.Flavor; flavorInfo.Text = Loc.T("flavorInfo", f.CoreRelativePath, f.Version, f.CommitTag); }
        ShowFlavor();
        var flavor = new ComboBox { MinWidth = 320 };
        foreach (var f in SptFlavor.All) flavor.Items.Add(new ComboBoxItem { Content = f.Name, Tag = f.Key });
        flavor.SelectedIndex = Math.Max(0, Array.FindIndex(SptFlavor.All, f => f.Key == s.SptFlavorKey));
        flavor.SelectionChanged += (_, _) =>
        {
            if (flavor.SelectedItem is not ComboBoxItem { Tag: string k } || k == s.SptFlavorKey) return;
            s.SptFlavorKey = k; s.Save(); ShowFlavor();
        };

        var game = Section(Loc.T("setGame"),
            Dialogs.Labeled(Loc.T("setFlavor"), flavor), flavorInfo,
            Toggle(Loc.T("setAutoConnect"), s.AutoConnectLastProfile, v => { s.AutoConnectLastProfile = v; s.Save(); }),
            Toggle(Loc.T("setClearCache"), s.ClearCacheOnLaunch, v => { s.ClearCacheOnLaunch = v; s.Save(); }),
            Toggle(Loc.T("setStopServer"), s.StopServerOnExit, v => { s.StopServerOnExit = v; s.Save(); }),
            useGamePath,
            Dialogs.Labeled(Loc.T("setGamePath"), Ui.Row(6, gamePath, browse)),
            Dialogs.Labeled(Loc.T("setServerExe"), Ui.Row(6, serverExe, browseExe)));

        // ---- интерфейс ----
        // EN: ---- interface ----
        var lang = new ComboBox { MinWidth = 200 };
        foreach (var (code, name) in Loc.Languages) lang.Items.Add(new ComboBoxItem { Content = name, Tag = code });
        lang.SelectedIndex = Math.Max(0, Array.FindIndex(Loc.Languages, l => l.Code == s.Language));
        lang.SelectionChanged += (_, _) =>
        {
            if (lang.SelectedItem is not ComboBoxItem { Tag: string code } || code == s.Language) return;
            s.Language = code; Loc.Lang = code; s.Save();
            w.ApplyLanguage();
        };
        // ---- фон ----
        // EN: ---- background ----
        var dimLabel = Ui.Txt(Loc.T("bgDim", (int)Math.Round(s.BackgroundDim * 100)), 12, Ui.Muted);
        var dim = new Slider { Minimum = 0, Maximum = 80, Value = s.BackgroundDim * 100, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        dim.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty) return;
            s.BackgroundDim = dim.Value / 100;
            dimLabel.Text = Loc.T("bgDim", (int)Math.Round(dim.Value));
            w.ApplyDim();
        };
        dim.DetachedFromVisualTree += (_, _) => s.Save();

        var chooseBg = Ui.Btn(Loc.T("bgChoose"), async () =>
        {
            var r = await w.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                Title = Loc.T("bgChoose"),
                FileTypeFilter = new[] { new FilePickerFileType(Loc.T("bgImages")) { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.webp" } } },
            });
            var path = r.FirstOrDefault()?.TryGetLocalPath();
            if (path == null) return;
            try
            {
                using (var test = new Bitmap(path))
                {
                    if (test.PixelSize.Width != Assets.BgWidth || test.PixelSize.Height != Assets.BgHeight)
                    {
                        w.Toast(Loc.T("bgSizeErr", test.PixelSize.Width, test.PixelSize.Height, Assets.BgWidth, Assets.BgHeight), true);
                        return;
                    }
                }
                var dst = path;
                try
                {
                    // копия рядом с лаунчером, чтобы фон не пропал, если исходник переместят
                    // EN: a copy next to the launcher, so the background isn't lost if the source file is moved
                    dst = Path.Combine(Settings.Dir, "background" + Path.GetExtension(path).ToLowerInvariant());
                    if (!string.Equals(Path.GetFullPath(dst), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
                    {
                        if (File.Exists(s.BackgroundPath) && s.BackgroundPath != dst && Path.GetDirectoryName(s.BackgroundPath) == Settings.Dir.TrimEnd(Path.DirectorySeparatorChar)) File.Delete(s.BackgroundPath);
                        File.Copy(path, dst, true);
                    }
                }
                catch { dst = path; }
                s.BackgroundPath = dst; s.Save();
                w.ApplyBackground();
                w.Toast(Loc.T("bgOk"));
            }
            catch (Exception ex) { Log.Error("Background pick", ex); w.Toast(Loc.T("bgErr", ex.Message), true); }
        });
        var resetBg = Ui.Btn(Loc.T("bgReset"), () =>
        {
            s.BackgroundPath = ""; s.BackgroundDim = 0; dim.Value = 0; s.Save();
            w.ApplyBackground();
            w.Toast(Loc.T("bgOk"));
        });
        var bg = Section(Loc.T("setBackground"), Ui.Txt(Loc.T("bgRequirement", Assets.BgWidth, Assets.BgHeight), 13, Ui.Muted, wrap: true), Ui.Row(8, chooseBg, resetBg), new StackPanel { Spacing = 2, Children = { dimLabel, dim } });

        var swatches = ThemePicker.Build(w);
        var iface = Section(Loc.T("setInterface"), Dialogs.Labeled(Loc.T("setLanguage"), lang), Dialogs.Labeled(Loc.T("setTheme"), swatches));

        // ---- окно ----
        // EN: ---- window ----
        var window = Section(Loc.T("setWindow"),
            Toggle(Loc.T("setCloseTray"), s.CloseToTray, v => { s.CloseToTray = v; s.Save(); }),
            Toggle(Loc.T("setMinimize"), s.MinimizeOnLaunch, v => { s.MinimizeOnLaunch = v; s.Save(); }),
            Toggle(Loc.T("setCloseOnStart"), s.CloseOnGameStart, v => { s.CloseOnGameStart = v; s.Save(); }),
            Toggle(Loc.T("setAlwaysTop"), s.AlwaysOnTop, v => { s.AlwaysOnTop = v; w.Topmost = v; s.Save(); }));

        // ---- звуки ----
        // EN: ---- sounds ----
        Control VolumeRow(string key, Func<int> get, Action<int> set, bool startSound)
        {
            var label = Ui.Txt(Loc.T(key, get()), 13, Ui.Muted);
            var slider = new Slider { Minimum = 0, Maximum = 100, Value = get(), MinWidth = 320, HorizontalAlignment = HorizontalAlignment.Left };
            slider.PropertyChanged += (_, e) =>
            {
                if (e.Property != RangeBase.ValueProperty) return;
                set((int)Math.Round(slider.Value));
                label.Text = Loc.T(key, get());
            };
            // на отпускании ползунка сохраняем и проигрываем пример
            // EN: on slider release, save and play a sample
            slider.PointerCaptureLost += (_, _) => { s.Save(); Sfx.Preview(startSound); };
            slider.DetachedFromVisualTree += (_, _) => s.Save();
            return new StackPanel { Spacing = 2, Children = { label, slider } };
        }
        var sounds = Section(Loc.T("setSounds"),
            VolumeRow("soundPlayVol", () => s.SoundPlayVolume, v => s.SoundPlayVolume = v, true),
            VolumeRow("soundHoverVol", () => s.SoundHoverVolume, v => s.SoundHoverVolume = v, false));

        // ---- эффекты кнопок (волна/глитч/молния, см. ButtonFxOverlay) ----
        // EN: ---- button effects (wave/glitch/lightning, see ButtonFxOverlay) ----
        string[] fxPresets = { "#3fa9f5", "#ffb55c", "#7dff3a", "#ff4040", "#c060ff", "#ffffff" };
        var fxSwatches = new WrapPanel { MaxWidth = 300 };
        void RebuildFxSwatches()
        {
            fxSwatches.Children.Clear();
            Border MakeSwatch(string? hex)
            {
                var selected = (s.FxColor ?? "") == (hex ?? "");
                var b = new Border
                {
                    Width = 28, Height = 28, Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(14),
                    Background = string.IsNullOrEmpty(hex) ? Brushes.Transparent : Ui.B(hex),
                    BorderBrush = selected ? Ui.Accent : Ui.Line, BorderThickness = new Thickness(selected ? 2 : 1),
                    Cursor = new Cursor(StandardCursorType.Hand),
                };
                if (string.IsNullOrEmpty(hex))
                    b.Child = new TextBlock { Text = "T", FontSize = 11, Foreground = Ui.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                b.PointerEntered += (_, _) => Sfx.Hover();
                b.PointerPressed += (_, _) =>
                {
                    if ((s.FxColor ?? "") == (hex ?? "")) return;
                    s.FxColor = hex ?? ""; s.Save(); w.ApplyButtonFx();
                    RebuildFxSwatches();
                };
                return b;
            }
            fxSwatches.Children.Add(MakeSwatch(null));
            foreach (var p in fxPresets) fxSwatches.Children.Add(MakeSwatch(p));
        }
        RebuildFxSwatches();

        var hoverStyle = new ComboBox { MinWidth = 320 };
        (string Key, string Label)[] hoverStyles =
        {
            ("pulse", Loc.T("hoverStylePulse")),
            ("wave", Loc.T("hoverStyleWave")),
            ("glitch", Loc.T("hoverStyleGlitch")),
            ("lightning", Loc.T("hoverStyleLightning")),
        };
        foreach (var (key, label) in hoverStyles) hoverStyle.Items.Add(new ComboBoxItem { Content = label, Tag = key });
        hoverStyle.SelectedIndex = Math.Max(0, Array.FindIndex(hoverStyles, h => h.Key == s.HoverStyle));
        hoverStyle.SelectionChanged += (_, _) =>
        {
            if (hoverStyle.SelectedItem is ComboBoxItem { Tag: string k } && k != s.HoverStyle) { s.HoverStyle = k; s.Save(); }
        };

        var fxWaveToggle = Toggle(Loc.T("fxWave"), s.FxWave, v => { s.FxWave = v; s.Save(); w.ApplyButtonFx(); }, out var fxWaveSw);
        var fxGlitchToggle = Toggle(Loc.T("fxGlitch"), s.FxGlitch, v => { s.FxGlitch = v; s.Save(); w.ApplyButtonFx(); }, out var fxGlitchSw);
        var fxLightningToggle = Toggle(Loc.T("fxLightning"), s.FxLightning, v => { s.FxLightning = v; s.Save(); w.ApplyButtonFx(); }, out var fxLightningSw);

        // «Отключить все эффекты» — не просто выключает волну/глитч/молнию, а глушит ВООБЩЕ все
        // визуальные эффекты лаунчера разом, в любой теме: подсветку при наведении на кнопки и баннеры
        // (HoverGlow + подсветка рамки баннера), дым Black Division, испарения Biohazard, подсветку
        // «сети» (NetworkOverlay) — см. Settings.EffectsAllOff и его проверки в этих местах. Остальные
        // переключатели ниже при этом не сбрасываются (просто блокируются), чтобы при обратном
        // включении всё вернулось как было настроено.
        // EN: "Disable all effects" doesn't just turn off wave/glitch/lightning — it mutes ALL
        // launcher visual effects at once, in any theme: hover highlighting on buttons and banners
        // (HoverGlow + banner frame highlight), Black Division smoke, Biohazard vapor, the "network"
        // highlight (NetworkOverlay) — see Settings.EffectsAllOff and its checks in those places. The other
        // toggles below aren't reset in the process (they're just disabled), so that turning this back
        // off restores everything exactly as it was configured.
        var fxDisableAllToggle = Toggle(Loc.T("fxDisableAll"), s.EffectsAllOff, v =>
        {
            s.EffectsAllOff = v; s.Save();
            w.ApplyThemeColors(); // пересобирает Network/Bio/Smoke/ButtonFx.*Enabled; HoverGlow и подсветка баннера проверяют флажок сами, на лету
            // EN: rebuilds Network/Bio/Smoke/ButtonFx.*Enabled; HoverGlow and the banner highlight check the flag themselves, on the fly
            fxWaveSw.IsEnabled = fxGlitchSw.IsEnabled = fxLightningSw.IsEnabled = hoverStyle.IsEnabled = fxSwatches.IsEnabled = !v;
            w.Toast(Loc.T("setSaved"));
        }, out _);
        fxWaveSw.IsEnabled = fxGlitchSw.IsEnabled = fxLightningSw.IsEnabled = hoverStyle.IsEnabled = fxSwatches.IsEnabled = !s.EffectsAllOff;

        // Погода на фигуре бойца (темы с FrameFx: Black Division/UNTAR) — не зависит от темы, доступна
        // любой из них; "Как в теме" — прежнее поведение (дым у BD, дождь у UNTAR); AlwaysOn (постоянно/
        // только по наведению) переключается кликом по самой фигуре, см. MainWindow.ToggleWeatherAlwaysOn.
        // EN: weather on the fighter figure (FrameFx themes: Black Division/UNTAR) — independent of theme,
        // available to either; "Theme default" is the old behavior (smoke for BD, rain for UNTAR); AlwaysOn
        // (continuous/hover-only) is toggled by clicking the figure itself, see MainWindow.ToggleWeatherAlwaysOn.
        var weatherCombo = new ComboBox { MinWidth = 260 };
        (string Key, string Label)[] weatherOpts =
        {
            ("auto", Loc.T("weatherAuto")),
            ("rain", Loc.T("weatherRain")),
            ("snow", Loc.T("weatherSnow")),
            ("smoke", Loc.T("weatherSmoke")),
            ("none", Loc.T("weatherOff")),
        };
        foreach (var (key, label) in weatherOpts) weatherCombo.Items.Add(new ComboBoxItem { Content = label, Tag = key });
        weatherCombo.SelectedIndex = Math.Max(0, Array.FindIndex(weatherOpts, o => o.Key == s.Weather));
        weatherCombo.SelectionChanged += (_, _) =>
        {
            if (weatherCombo.SelectedItem is not ComboBoxItem { Tag: string key } || key == s.Weather) return;
            s.Weather = key; s.Save();
            w.ApplyThemeColors();
            w.Toast(Loc.T("setSaved"));
        };

        var fx = Section(Loc.T("setEffects"),
            fxDisableAllToggle,
            Dialogs.Labeled(Loc.T("setWeather"), weatherCombo),
            Dialogs.Labeled(Loc.T("setHoverStyle"), hoverStyle),
            fxWaveToggle, fxGlitchToggle, fxLightningToggle,
            Dialogs.Labeled(Loc.T("fxColor"), fxSwatches));

        // ---- счётчик FPS (раньше здесь была «Внешняя программа» — ей никто не пользовался) ----
        // EN: ---- FPS counter (this used to be "External program" — nobody used it) ----
        var fpsCorner = new ComboBox { MinWidth = 320 };
        (string Key, string Label)[] corners =
        {
            ("TopLeft", Loc.T("fpsCornerTL")),
            ("TopRight", Loc.T("fpsCornerTR")),
            ("BottomLeft", Loc.T("fpsCornerBL")),
            ("BottomRight", Loc.T("fpsCornerBR")),
        };
        foreach (var (key, label) in corners) fpsCorner.Items.Add(new ComboBoxItem { Content = label, Tag = key });
        fpsCorner.SelectedIndex = Math.Max(0, Array.FindIndex(corners, c => c.Key == s.FpsOverlayCorner));
        fpsCorner.SelectionChanged += (_, _) =>
        {
            // выбор угла из списка — это отказ от ручного положения (если раньше окошко перетаскивали)
            // EN: picking a corner from the list means abandoning the manual position (if the window was dragged before)
            if (fpsCorner.SelectedItem is ComboBoxItem { Tag: string k } && k != s.FpsOverlayCorner)
            {
                s.FpsOverlayCorner = k; s.FpsOverlayUseManualPos = false; s.Save(); w.ApplyFpsOverlayStyle();
            }
        };

        var fpsSizeLabel = Ui.Txt(Loc.T("fpsFontSize", s.FpsOverlayFontSize), 12, Ui.Muted);
        var fpsSize = new Slider { Minimum = 12, Maximum = 48, Value = s.FpsOverlayFontSize, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        fpsSize.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty) return;
            s.FpsOverlayFontSize = (int)Math.Round(fpsSize.Value);
            fpsSizeLabel.Text = Loc.T("fpsFontSize", s.FpsOverlayFontSize);
            w.ApplyFpsOverlayStyle();
        };
        fpsSize.DetachedFromVisualTree += (_, _) => s.Save();

        var fpsFont = new ComboBox { MinWidth = 320 };
        (string Key, string Label)[] fonts =
        {
            ("", Loc.Lang == "ru" ? "Segoe UI (по умолчанию)" : "Segoe UI (default)"),
            ("Consolas", "Consolas"),
            ("Arial", "Arial"),
            ("Tahoma", "Tahoma"),
            ("Courier New", "Courier New"),
            ("Impact", "Impact"),
        };
        foreach (var (key, label) in fonts) fpsFont.Items.Add(new ComboBoxItem { Content = label, Tag = key });
        fpsFont.SelectedIndex = Math.Max(0, Array.FindIndex(fonts, f => f.Key == (s.FpsOverlayFont ?? "")));
        fpsFont.SelectionChanged += (_, _) =>
        {
            if (fpsFont.SelectedItem is ComboBoxItem { Tag: string k } && k != s.FpsOverlayFont) { s.FpsOverlayFont = k; s.Save(); w.ApplyFpsOverlayStyle(); }
        };

        // Кружки готовых цветов + (возвращаемый вторым элементом) Rebuild, чтобы снять/проставить
        // подсветку выбранного кружка и когда цвет меняют не кликом по кружку, а вводом hex-кода рядом.
        // EN: Preset color swatches + (returned as the second element) Rebuild, to update
        // the selected swatch's highlight even when the color is changed by typing a hex code instead of clicking a swatch.
        (Control panel, Action refresh) ColorSwatches(string[] presets, Func<string> get, Action<string> set)
        {
            var panel = new WrapPanel { MaxWidth = 300 };
            void Rebuild()
            {
                panel.Children.Clear();
                foreach (var hex in presets)
                {
                    var selected = string.Equals(get(), hex, StringComparison.OrdinalIgnoreCase);
                    var b = new Border
                    {
                        Width = 28, Height = 28, Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(14),
                        Background = Ui.B(hex),
                        BorderBrush = selected ? Ui.Accent : Ui.Line, BorderThickness = new Thickness(selected ? 2 : 1),
                        Cursor = new Cursor(StandardCursorType.Hand),
                    };
                    b.PointerEntered += (_, _) => Sfx.Hover();
                    b.PointerPressed += (_, _) =>
                    {
                        if (string.Equals(get(), hex, StringComparison.OrdinalIgnoreCase)) return;
                        set(hex); s.Save(); w.ApplyFpsOverlayStyle();
                        Rebuild();
                    };
                    panel.Children.Add(b);
                }
            }
            Rebuild();
            return (panel, Rebuild);
        }

        // Ручной ввод hex-кода цвета (#RRGGBB) рядом с готовыми кружками — для точной подстройки под
        // свою тему, когда ни один из пресетов не подходит. Enter/потеря фокуса применяют цвет; если
        // введённое не похоже на корректный hex — поле просто откатывается к текущему сохранённому цвету.
        // EN: Manual hex color code input (#RRGGBB) next to the preset swatches — for fine-tuning
        // to your own theme when none of the presets fit. Enter/losing focus applies the color; if
        // the input doesn't look like a valid hex code, the field just reverts to the currently saved color.
        Control HexInput(Func<string> get, Action<string> set, Action afterCommit)
        {
            var tb = new TextBox { Text = get(), Width = 100, Watermark = "#RRGGBB" };
            void Commit()
            {
                var text = (tb.Text ?? "").Trim();
                if (text.Length > 0 && !text.StartsWith("#", StringComparison.Ordinal)) text = "#" + text;
                if (System.Text.RegularExpressions.Regex.IsMatch(text, "^#[0-9A-Fa-f]{6}$"))
                {
                    set(text.ToUpperInvariant()); s.Save(); w.ApplyFpsOverlayStyle(); afterCommit();
                }
                else tb.Text = get();
            }
            tb.LostFocus += (_, _) => Commit();
            tb.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) Commit(); };
            return tb;
        }

        string[] textPresets = { "#00FF00", "#FFFFFF", "#FFFF00", "#00FFFF", "#FF4040", "#FF8C00" };
        var (fpsTextColorPanel, fpsTextColorRefresh) = ColorSwatches(textPresets, () => s.FpsOverlayTextColor, v => s.FpsOverlayTextColor = v);
        var fpsTextColorHex = HexInput(() => s.FpsOverlayTextColor, v => s.FpsOverlayTextColor = v, fpsTextColorRefresh);
        var fpsTextColor = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { fpsTextColorPanel, fpsTextColorHex } };

        string[] bgPresets = { "#000000", "#202020", "#1a2a40", "#400000", "#FFFFFF" };
        var (fpsBgColorPanel, fpsBgColorRefresh) = ColorSwatches(bgPresets, () => s.FpsOverlayBgColor, v => s.FpsOverlayBgColor = v);
        var fpsBgColorHex = HexInput(() => s.FpsOverlayBgColor, v => s.FpsOverlayBgColor = v, fpsBgColorRefresh);
        var fpsBgColor = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { fpsBgColorPanel, fpsBgColorHex } };

        var fpsOpacityLabel = Ui.Txt(Loc.T("fpsBgOpacity", s.FpsOverlayBgOpacity), 12, Ui.Muted);
        var fpsOpacity = new Slider { Minimum = 0, Maximum = 100, Value = s.FpsOverlayBgOpacity, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        fpsOpacity.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty) return;
            s.FpsOverlayBgOpacity = (int)Math.Round(fpsOpacity.Value);
            fpsOpacityLabel.Text = Loc.T("fpsBgOpacity", s.FpsOverlayBgOpacity);
            w.ApplyFpsOverlayStyle();
        };
        fpsOpacity.DetachedFromVisualTree += (_, _) => s.Save();

        // ---- ручное положение (перетаскивание мышью в любое место экрана) ----
        // EN: ---- manual position (dragging with the mouse anywhere on screen) ----
        var fpsPreviewToggle = Toggle(Loc.T("fpsPreviewShow"), false, v => w.ToggleFpsPreview(v));
        var fpsResetPos = Ui.Btn(Loc.T("fpsResetPos"), () =>
        {
            s.FpsOverlayUseManualPos = false; s.Save(); w.ApplyFpsOverlayStyle(); w.Toast(Loc.T("setSaved"));
        });

        // ---- эффект кромки подложки: пульсация / бегущая полоса / выключено ----
        // EN: ---- backing edge effect: pulse / running stripe / off ----
        var fpsEdgeFx = new ComboBox { MinWidth = 320 };
        (string Key, string Label)[] edgeModes =
        {
            ("none", Loc.T("fpsEdgeNone")),
            ("pulse", Loc.T("fpsEdgePulse")),
            ("snake", Loc.T("fpsEdgeSnake")),
        };
        foreach (var (key, label) in edgeModes) fpsEdgeFx.Items.Add(new ComboBoxItem { Content = label, Tag = key });
        fpsEdgeFx.SelectedIndex = Math.Max(0, Array.FindIndex(edgeModes, m => m.Key == s.FpsOverlayEdgeFx));
        fpsEdgeFx.SelectionChanged += (_, _) =>
        {
            if (fpsEdgeFx.SelectedItem is ComboBoxItem { Tag: string k } && k != s.FpsOverlayEdgeFx) { s.FpsOverlayEdgeFx = k; s.Save(); w.ApplyFpsOverlayStyle(); }
        };

        var (fpsEdgeColorPanel, fpsEdgeColorRefresh) = ColorSwatches(textPresets, () => s.FpsOverlayEdgeColor, v => s.FpsOverlayEdgeColor = v);
        var fpsEdgeColorHex = HexInput(() => s.FpsOverlayEdgeColor, v => s.FpsOverlayEdgeColor = v, fpsEdgeColorRefresh);
        var fpsEdgeColorAuto = Ui.Btn(Loc.T("fpsEdgeColorAuto"), () =>
        {
            s.FpsOverlayEdgeColor = ""; s.Save(); w.ApplyFpsOverlayStyle(); fpsEdgeColorRefresh();
        });
        var fpsEdgeColor = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { fpsEdgeColorPanel, fpsEdgeColorHex, fpsEdgeColorAuto } };

        // ---- готовые рамки-картинки поверх подложки (присланы пользователем) ----
        // EN: ---- preset frame images over the backing (provided by the user) ----
        (string Key, string? Res, string Label)[] frameOptions =
        {
            ("none", null, Loc.T("fpsFrameNone")),
            ("tech", "frame_fps_tech.png", Loc.T("fpsFrameTech")),
            ("bolts", "frame_fps_bolts.png", Loc.T("fpsFrameBolts")),
            ("boltsGlow", "frame_fps_bolts_glow.png", Loc.T("fpsFrameBoltsGlow")),
        };
        var fpsFramePanel = new WrapPanel { MaxWidth = 440 };
        void RebuildFpsFrame()
        {
            fpsFramePanel.Children.Clear();
            foreach (var (key, res, label) in frameOptions)
            {
                var selected = s.FpsOverlayFrame == key;
                Control thumb = res != null
                    ? new Image { Source = Assets.Get(res), Stretch = Stretch.Uniform, Width = 80, Height = 38 }
                    : new TextBlock
                    {
                        Text = "—", FontSize = 18, Foreground = Ui.Muted,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    };
                var swatch = new Border
                {
                    Width = 92, Height = 46, CornerRadius = new CornerRadius(6), Background = Ui.Panel2,
                    BorderBrush = selected ? Ui.Accent : Ui.Line, BorderThickness = new Thickness(selected ? 2 : 1),
                    Cursor = new Cursor(StandardCursorType.Hand), Child = thumb,
                };
                swatch.PointerEntered += (_, _) => Sfx.Hover();
                swatch.PointerPressed += (_, _) =>
                {
                    if (s.FpsOverlayFrame == key) return;
                    s.FpsOverlayFrame = key; s.Save(); w.ApplyFpsOverlayStyle();
                    RebuildFpsFrame();
                };
                fpsFramePanel.Children.Add(new StackPanel
                {
                    Spacing = 4, Margin = new Thickness(0, 0, 10, 10), Width = 92,
                    Children = { swatch, Ui.Txt(label, 11, Ui.Muted, wrap: true) },
                });
            }
        }
        RebuildFpsFrame();

        Control[] fpsOptional =
        {
            fpsCorner, fpsSize, fpsFont, fpsTextColor, fpsBgColor, fpsOpacity,
            fpsPreviewToggle, fpsResetPos, fpsEdgeFx, fpsEdgeColor, fpsFramePanel,
        };
        void SetFpsOptionalEnabled(bool v) { foreach (var c in fpsOptional) c.IsEnabled = v; }
        SetFpsOptionalEnabled(s.FpsOverlayEnabled);
        var fpsToggle = Toggle(Loc.T("fpsEnable"), s.FpsOverlayEnabled, v =>
        {
            s.FpsOverlayEnabled = v; s.Save(); SetFpsOptionalEnabled(v);
            if (!v) w.ToggleFpsPreview(false);
        });

        var fpsFixBtn = Ui.Btn(Loc.T("fpsFixBtn"), async () =>
        {
            var (ok, msg) = await FpsPermissionFix.ApplyAsync();
            w.Toast(msg, !ok);
        });

        var fps = Section(Loc.T("setFps"),
            Ui.Txt(Loc.T("fpsHint"), 13, Ui.Muted, wrap: true),
            fpsToggle,
            Ui.Txt(Loc.T("fpsFixHint"), 12, Ui.Muted, wrap: true),
            fpsFixBtn,
            Dialogs.Labeled(Loc.T("fpsCorner"), fpsCorner),
            Ui.Txt(Loc.T("fpsDragHint"), 12, Ui.Muted, wrap: true),
            fpsPreviewToggle,
            fpsResetPos,
            new StackPanel { Spacing = 2, Children = { fpsSizeLabel, fpsSize } },
            Dialogs.Labeled(Loc.T("fpsFont"), fpsFont),
            Dialogs.Labeled(Loc.T("fpsTextColor"), fpsTextColor),
            Dialogs.Labeled(Loc.T("fpsBgColor"), fpsBgColor),
            new StackPanel { Spacing = 2, Children = { fpsOpacityLabel, fpsOpacity } },
            Dialogs.Labeled(Loc.T("fpsEdgeFx"), fpsEdgeFx),
            Dialogs.Labeled(Loc.T("fpsEdgeColor"), fpsEdgeColor),
            Ui.Txt(Loc.T("fpsFrame"), 13, Ui.Fg, bold: true),
            fpsFramePanel);

        // ---- вкладка «Сервер» ----
        // EN: ---- "Server" tab ----
        var viewMode = new ComboBox { MinWidth = 320 };
        (string Key, string Label)[] viewModes =
        {
            ("themedLog", Loc.T("serverViewThemed")),
            ("consoleWindow", Loc.T("serverViewConsole")),
        };
        foreach (var (key, label) in viewModes) viewMode.Items.Add(new ComboBoxItem { Content = label, Tag = key });
        viewMode.SelectedIndex = Math.Max(0, Array.FindIndex(viewModes, m => m.Key == s.ServerViewMode));
        viewMode.SelectionChanged += (_, _) =>
        {
            if (viewMode.SelectedItem is ComboBoxItem { Tag: string k } && k != s.ServerViewMode)
            {
                s.ServerViewMode = k; s.Save();
                w.Toast(ServerManager.IsRunning ? Loc.T("serverViewChangeHint") : Loc.T("setSaved"));
            }
        };
        var serverView = Section(Loc.T("setServerView"), Dialogs.Labeled(Loc.T("setServerView"), viewMode));

        // ---- время года ----
        // EN: ---- season ----
        var seasonCurrentLabel = Ui.Txt("", 12, Ui.Muted, wrap: true);
        void RefreshSeasonLabel()
        {
            var text = SeasonService.TryGetCurrent(s, out var cur, out var err)
                ? Loc.T("seasonCurrent", cur.HasValue
                    ? Loc.T(SeasonService.Seasons.First(x => x.Value == cur.Value).Key)
                    : Loc.T("seasonAuto"))
                : err;
            seasonCurrentLabel.Text = text;
        }
        RefreshSeasonLabel();

        void SetSeason(int? value, string label)
        {
            if (SeasonService.SetOverride(s, value, out var err)) { w.Toast(Loc.T("seasonSetOk", label)); RefreshSeasonLabel(); }
            else w.Toast(Loc.T("seasonSetErr", err), true);
        }

        var seasonButtons = new WrapPanel();
        foreach (var (value, key) in SeasonService.Seasons)
            seasonButtons.Children.Add(Wrap(Ui.Btn(Loc.T(key), () => SetSeason(value, Loc.T(key)))));
        seasonButtons.Children.Add(Wrap(Ui.Btn(Loc.T("seasonAuto"), () => SetSeason(null, Loc.T("seasonAuto")))));

        var season = Section(Loc.T("setSeason"),
            Ui.Txt(Loc.T("seasonHint"), 13, Ui.Muted, wrap: true),
            seasonCurrentLabel,
            seasonButtons,
            Ui.Btn(Loc.T("seasonRestart"), async () => await w.RestartLocalServerAsync()));

        // ---- диагностика ----
        // EN: ---- diagnostics ----
        var trouble = Section(Loc.T("setTrouble"),
            Toggle(Loc.T("setDebug"), s.DebugLogging, v => { s.DebugLogging = v; Log.Debug = v; s.Save(); }),
            Toggle(Loc.T("setGpu"), s.Renderer == "gpu", v => { s.Renderer = v ? "gpu" : "software"; s.Save(); w.Toast(Loc.T("setGpuHint")); }),
            Ui.Txt(Loc.T("aboutBuild", BuildInfo.Text, s.Renderer), 12, Ui.Muted, wrap: true, mono: true),
            new WrapPanel
            {
                Children =
                {
                    Wrap(Ui.Btn(Loc.T("trLoadLive"), () =>
                        w.Toast(GameService.LoadLiveSettings(s, out var e) ? Loc.T("trLoadLiveOk") : Loc.T("trLoadLiveErr", e), e != ""))),
                    Wrap(Ui.Btn(Loc.T("trClearGame"), () =>
                        w.Toast(GameService.ClearGameSettings(s, out var e) ? Loc.T("trClearOk") : Loc.T("trClearErr", e), e != ""))),
                    Wrap(Ui.Btn(Loc.T("trCleanTemp"), () =>
                        w.Toast(GameService.CleanTemp(out var e) ? Loc.T("trTempOk") : Loc.T("trTempErr", e), e != ""))),
                    Wrap(Ui.Btn(Loc.T("trCopyLogs"), async () =>
                    {
                        var (text, n) = GameService.CollectLogs(s);
                        if (n == 0) { w.Toast(Loc.T("trLogsNone"), true); return; }
                        if (w.Clipboard != null) await w.Clipboard.SetTextAsync(text);
                        w.Toast(Loc.T("trLogsOk", n));
                    })),
                },
            });

        // ---- сервисный режим (расположение/размер/картинки/звуки элементов, скрыто за паролем) ----
        // EN: ---- service mode (position/size/images/sounds of elements, hidden behind a password) ----
        var svc = Section(Loc.T("setServiceMode"),
            Ui.Txt(Loc.T("svcHint"), 13, Ui.Muted, wrap: true),
            Ui.Btn(Loc.T("svcOpen"), () => _ = w.ServiceMode.RequestToggleAsync()));

        // ---- порядок разделов: в обычном режиме — как встроено по умолчанию; в Сервисном режиме у
        // каждого раздела появляется жёлтая ручка ⠿ сверху — её можно тащить мышью вверх/вниз, чтобы
        // переставить разделы местами (например поднять «Диагностику» или «Сервисный режим» выше в
        // списке) — новый порядок запоминается и используется и в обычном режиме тоже. ----
        // EN: ---- section order: in normal mode — the built-in default order; in Service Mode each
        // section gets a yellow ⠿ grip on top — drag it up/down with the mouse to reorder the sections
        // (e.g. move "Diagnostics" or "Service Mode" higher up the list) — the new order is remembered
        // and used in normal mode too. ----
        var sectionMap = new Dictionary<string, Control>
        {
            ["game"] = game, ["serverView"] = serverView, ["iface"] = iface, ["bg"] = bg,
            ["sounds"] = sounds, ["fx"] = fx, ["window"] = window, ["fps"] = fps,
            ["season"] = season, ["trouble"] = trouble, ["svc"] = svc,
        };
        var defaultOrder = new[] { "game", "serverView", "iface", "bg", "sounds", "fx", "window", "fps", "season", "trouble", "svc" };
        var order = LayoutService.I.GetSectionOrder("settings", defaultOrder);

        var root = new StackPanel { Spacing = 14 };
        root.Children.Add(Ui.Title(Loc.T("navSettings")));
        foreach (var key in order)
            if (sectionMap.TryGetValue(key, out var sec))
                root.Children.Add(Reorderable(w, key, sec));
        // окошко-предпросмотр счётчика FPS (см. fpsPreviewToggle выше) нужно только пока открыта эта
        // страница — уходя со страницы настроек, закрываем его само, не дожидаясь, пока пользователь
        // вспомнит выключить тумблер вручную.
        // EN: the FPS counter preview window (see fpsPreviewToggle above) is only needed while this
        // page is open — when leaving the settings page, we close it ourselves rather than waiting
        // for the user to remember to turn off the toggle manually.
        root.DetachedFromVisualTree += (_, _) => w.ToggleFpsPreview(false);
        return new ScrollViewer { Content = new Border { Padding = new Thickness(24), Child = root } };
    }

    static Control Wrap(Control c) { c.Margin = new Thickness(0, 0, 8, 8); return c; }

    // ---------- Сервисный режим: перетаскивание разделов настроек ----------
    // EN: ---------- Service Mode: dragging the settings sections ----------
    /// <summary>Вне Сервисного режима возвращает раздел как есть. В Сервисном режиме оборачивает его в
    /// жёлтую ручку ⠿ сверху — её можно тащить мышью вверх/вниз, чтобы поменять раздел местами с
    /// соседним; порядок сохраняется через LayoutService.SetSectionOrder.</summary>
    /// <remarks>EN: Outside Service Mode, returns the section as-is. In Service Mode, wraps it with a
    /// yellow ⠿ grip on top — drag it up/down with the mouse to swap the section with its neighbor; the
    /// order is persisted via LayoutService.SetSectionOrder.</remarks>
    static Control Reorderable(MainWindow w, string key, Control section)
    {
        if (!w.ServiceMode.Active) return section;

        var grip = new Border
        {
            Height = 22, Background = Ui.B("#ffb020"), CornerRadius = new CornerRadius(4, 4, 0, 0),
            Cursor = new Cursor(StandardCursorType.SizeNorthSouth),
            Child = new TextBlock { Text = "⠿ " + Loc.T("svcDragHint"), FontSize = 11, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var wrap = new StackPanel { Spacing = 0, Tag = key, Children = { grip, section } };
        // жёлтая ручка сдвигает сам раздел визуально (RenderTransform) сразу при перетаскивании —
        // без этого пользователь не видит никакой реакции, пока палец/курсор не пройдёт половину
        // соседнего раздела, и кажется, что перетаскивание вообще не работает.
        // EN: the yellow grip visually moves the section right away (RenderTransform) while dragging —
        // without this the user sees no feedback at all until the cursor crosses half of the
        // neighboring section, and dragging looks completely broken.
        var translate = new TranslateTransform();
        wrap.RenderTransform = translate;

        Point? dragStart = null;
        StackPanel? root = null;
        grip.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(grip).Properties.IsLeftButtonPressed) return;
            root = wrap.Parent as StackPanel;
            if (root == null) return;
            e.Handled = true;
            dragStart = e.GetPosition(root);
            wrap.ZIndex = 100;
            e.Pointer.Capture(grip);
        };
        grip.PointerMoved += (_, e) =>
        {
            if (dragStart == null || root == null) return;
            var p = e.GetPosition(root);
            var dy = p.Y - dragStart.Value.Y;
            translate.Y = dy;

            var myIndex = root.Children.IndexOf(wrap);
            if (myIndex < 0) return;
            if (dy < 0 && myIndex > 0 && root.Children[myIndex - 1].Tag is string)
            {
                var prev = root.Children[myIndex - 1];
                if (dy < -(prev.Bounds.Height + wrap.Bounds.Height) / 2)
                {
                    root.Children.Move(myIndex, myIndex - 1);
                    SaveSectionOrder(root);
                    // якорь переносим на текущую позицию курсора — иначе для каждой следующей
                    // перестановки порог считался бы от самой первой точки нажатия
                    // EN: move the anchor to the current cursor position — otherwise every next swap's
                    // threshold would still be measured from the very first press point
                    dragStart = p;
                    translate.Y = 0;
                }
            }
            else if (dy > 0 && myIndex < root.Children.Count - 1 && root.Children[myIndex + 1].Tag is string)
            {
                var next = root.Children[myIndex + 1];
                if (dy > (next.Bounds.Height + wrap.Bounds.Height) / 2)
                {
                    root.Children.Move(myIndex, myIndex + 1);
                    SaveSectionOrder(root);
                    dragStart = p;
                    translate.Y = 0;
                }
            }
        };
        grip.PointerReleased += (_, e) =>
        {
            dragStart = null;
            translate.Y = 0;
            wrap.ZIndex = 0;
            e.Pointer.Capture(null);
        };
        return wrap;
    }

    static void SaveSectionOrder(StackPanel root)
    {
        var order = root.Children.Select(c => c.Tag as string).Where(k => k != null).Select(k => k!).ToList();
        LayoutService.I.SetSectionOrder("settings", order);
    }

    static Control Section(string title, params Control[] items)
    {
        var p = new StackPanel { Spacing = 10 };
        p.Children.Add(Ui.Txt(title.ToUpperInvariant(), 13, Ui.Accent, bold: true));
        foreach (var i in items) p.Children.Add(i);
        return Ui.Card(p);
    }

    static Control Toggle(string label, bool value, Action<bool> onChange) => Toggle(label, value, onChange, out _);

    static Control Toggle(string label, bool value, Action<bool> onChange, out ToggleSwitch sw)
    {
        var t = new ToggleSwitch { IsChecked = value, OnContent = "", OffContent = "" };
        t.IsCheckedChanged += (_, _) => onChange(t.IsChecked == true);
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var l = Ui.Txt(label, 14, wrap: true);
        l.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(l);
        Grid.SetColumn(t, 1);
        g.Children.Add(t);
        sw = t;
        return g;
    }
}
