using System.Text.Json;
using System.Text.Json.Serialization;

namespace SptLauncher;

public sealed class ServerEntry
{
    public string Name { get; set; } = "";
    /// <summary>host:port без схемы (сервер SPT работает по https).</summary>
    /// <remarks>EN: host:port without a scheme (the SPT server runs over https).</remarks>
    public string Address { get; set; } = "";
    public int Id { get; set; }
    /// <summary>Встроенный сервер: нельзя править и удалять.</summary>
    /// <remarks>EN: Built-in server: cannot be edited or deleted.</remarks>
    public bool Locked { get; set; }

    [JsonIgnore] public string BaseUrl => Address.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? Address.TrimEnd('/') : "https://" + Address.TrimEnd('/');
    [JsonIgnore] public string Host => Address.Replace("https://", "").Replace("http://", "").Split(':', '/')[0];
    [JsonIgnore] public bool IsLocal => Host is "127.0.0.1" or "localhost" or "::1";
}

public sealed class Settings
{
    public const int LocalServerId = 1721162719;

    public List<ServerEntry> Servers { get; set; } = new();
    public string Language { get; set; } = "ru";
    /// <summary>Сборка SPT, под которую настроены пути и версии: spt (4.1.6) или tushonka (5.0.0).</summary>
    /// <remarks>EN: The SPT build that paths and versions are configured for: spt (4.1.6) or tushonka (5.0.0).</remarks>
    public string SptFlavorKey { get; set; } = "spt";
    /// <summary>Ключ темы оформления: default / orange / blue / black / white.</summary>
    /// <remarks>EN: Theme key: default / orange / blue / black / white.</remarks>
    public string ThemeName { get; set; } = "default";
    /// <summary>Погодный эффект на фигуре бойца (темы с FrameFx): auto (по умолчанию темы — дым у BD, дождь у
    /// UNTAR), rain, snow или none. Выбирается отдельной кнопкой «Сменить погоду» рядом с «Изменить тему»,
    /// независимо от того, какая сейчас тема оформления.</summary>
    /// <remarks>EN: Weather effect on the fighter figure (FrameFx themes): auto (the theme's default — smoke for
    /// BD, rain for UNTAR), rain, snow or none. Picked via a separate "Change weather" button next to
    /// "Change theme", independent of which visual theme is currently active.</remarks>
    public string Weather { get; set; } = "auto";
    /// <summary>Погода на фигуре бойца идёт постоянно (true), а не только при наведении курсора (false,
    /// по умолчанию). Переключается кликом по самой фигуре (тот же хотспот, что и у наведения).</summary>
    /// <remarks>EN: Weather on the fighter figure runs continuously (true), instead of only while hovering
    /// (false, default). Toggled by clicking the figure itself (the same hotspot used for hover).</remarks>
    public bool WeatherAlwaysOn { get; set; }
    public bool EnableGamePath { get; set; }
    public string GamePath { get; set; } = "";
    public string ServerExe { get; set; } = "";
    public bool StopServerOnExit { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    public bool MinimizeOnLaunch { get; set; } = true;
    public bool CloseOnGameStart { get; set; }
    public bool AlwaysOnTop { get; set; }
    public bool ClearCacheOnLaunch { get; set; }
    public bool AutoConnectLastProfile { get; set; }
    public int PreferredServerId { get; set; }
    public string PreferredProfile { get; set; } = "";
    public bool DebugLogging { get; set; }
    /// <summary>Вкладка «Сервер»: consoleWindow (системное окно консоли) или themedLog (страница в лаунчере, в теме).</summary>
    /// <remarks>EN: The "Server" tab: consoleWindow (system console window) or themedLog (a page in the launcher, in-theme).</remarks>
    public string ServerViewMode { get; set; } = "themedLog";
    /// <summary>Отрисовка окна: software (программная, стабильная — по умолчанию) или gpu (быстрее, но на некоторых драйверах окно мерцает или пропадает).</summary>
    /// <remarks>EN: Window rendering: software (software-based, stable — default) or gpu (faster, but on some drivers the window flickers or disappears).</remarks>
    public string Renderer { get; set; } = "software";
    /// <summary>Надпись «Издание» на главном экране. С версии, где добавили автообновление,
    /// подтягивается сама из ответа сервера (/launcher/v2/version) при каждом подключении
    /// (см. AppState.ConnectAsync) — руками в json лезть не обязательно, разве что переопределить.</summary>
    /// <remarks>EN: The "Edition" label on the main screen. Since the version where auto-update was added,
    /// it's pulled automatically from the server's response (/launcher/v2/version) on every connection
    /// (see AppState.ConnectAsync) — there's no need to edit the json by hand, except to override it.</remarks>
    public string EditionText { get; set; } = "";
    /// <summary>Громкость звуков интерфейса, 0..100: кнопка «Играть» и наведение на кнопки.</summary>
    /// <remarks>EN: UI sound volume, 0..100: the "Play" button and hovering over buttons.</remarks>
    public int SoundPlayVolume { get; set; } = 80;
    public int SoundHoverVolume { get; set; } = 60;
    /// <summary>Внешняя программа (например, Phoenix-DRX): путь, аргументы, когда запускать.</summary>
    /// <remarks>EN: External program (e.g. Phoenix-DRX): path, arguments, when to launch it.</remarks>
    public string ToolPath { get; set; } = "";
    public string ToolArgs { get; set; } = "";
    public string ToolMode { get; set; } = ToolService.ModeButton;
    public bool ToolCloseWithGame { get; set; } = true;
    /// <summary>Свой фон (копия файла рядом с лаунчером); пусто = фон по умолчанию.</summary>
    /// <remarks>EN: Custom background (a copy of the file next to the launcher); empty = default background.</remarks>
    public string BackgroundPath { get; set; } = "";
    /// <summary>Затемнение фона, 0..0.8.</summary>
    /// <remarks>EN: Background dimming, 0..0.8.</remarks>
    public double BackgroundDim { get; set; }
    /// <summary>Настройки → Эффекты: волна подсветки кнопок слева направо, глитч, молния — и их общий цвет
    /// (пусто = берётся акцентный цвет текущей темы, см. MainWindow.ApplyButtonFx).</summary>
    /// <remarks>EN: Settings → Effects: a left-to-right button highlight wave, glitch, lightning — and their shared color
    /// (empty = the current theme's accent color is used, see MainWindow.ApplyButtonFx).</remarks>
    public bool FxWave { get; set; }
    public bool FxGlitch { get; set; }
    public bool FxLightning { get; set; }
    public string FxColor { get; set; } = "";
    /// <summary>Чем подсвечивается кнопка при наведении мыши: pulse (дыхание, по умолчанию) / wave
    /// (переливается слева-направо-обратно) / glitch (рывки смещения) / lightning (вспышки-разряды).</summary>
    /// <remarks>EN: What highlights a button on mouse hover: pulse (breathing, default) / wave
    /// (shimmers left-right-back) / glitch (offset jitters) / lightning (flash discharges).</remarks>
    public string HoverStyle { get; set; } = "pulse";
    /// <summary>Глобальный выключатель — Настройки → Эффекты → «Отключить все эффекты». Пока включён,
    /// гасит вообще все визуальные эффекты лаунчера, во всех темах разом: подсветку при наведении на
    /// любую кнопку/баннер (HoverGlow), подсветку баннера рамкой (GamePage.Banner), волну/глитч/молнию
    /// (ButtonFxOverlay), дым Black Division (SmokeOverlay), испарения Biohazard (BioOverlay) и подсветку
    /// связей «сети» (NetworkOverlay) — см. эти места. Персонально включённые FxWave/FxGlitch/FxLightning
    /// и выбранный HoverStyle при этом НЕ сбрасываются, только временно подавляются — выключив этот
    /// флажок обратно, пользователь получит все свои настройки эффектов как было.</summary>
    /// <remarks>EN: A global switch — Settings → Effects → "Disable all effects". While enabled,
    /// it suppresses absolutely all of the launcher's visual effects, across all themes at once: the highlight on hovering over
    /// any button/banner (HoverGlow), the banner's frame highlight (GamePage.Banner), the wave/glitch/lightning
    /// (ButtonFxOverlay), Black Division smoke (SmokeOverlay), Biohazard fumes (BioOverlay), and the highlighting of
    /// "network" links (NetworkOverlay) — see those places. The individually enabled FxWave/FxGlitch/FxLightning
    /// and the chosen HoverStyle are NOT reset by this, only temporarily suppressed — turning this
    /// checkbox back off gives the user back all their effect settings as they were.</remarks>
    public bool EffectsAllOff { get; set; }
    /// <summary>Показывать поверх игры окошко со счётчиком FPS (встроенный PresentMon.exe,
    /// извлекается на диск при первом использовании — см. Assets.ExtractTool/FpsMonitor). Нужны
    /// права администратора или членство в группе Windows "Performance Log Users".</summary>
    /// <remarks>EN: Show an FPS counter window over the game (bundled PresentMon.exe,
    /// extracted to disk on first use — see Assets.ExtractTool/FpsMonitor). Requires
    /// administrator rights or membership in the Windows "Performance Log Users" group.</remarks>
    public bool FpsOverlayEnabled { get; set; }
    /// <summary>Угол экрана для окошка FPS: TopLeft / TopRight / BottomLeft / BottomRight.</summary>
    /// <remarks>EN: Screen corner for the FPS window: TopLeft / TopRight / BottomLeft / BottomRight.</remarks>
    public string FpsOverlayCorner { get; set; } = "TopRight";
    /// <summary>Размер шрифта числа FPS, px.</summary>
    /// <remarks>EN: Font size of the FPS number, px.</remarks>
    public int FpsOverlayFontSize { get; set; } = 20;
    /// <summary>Шрифт текста; пусто = системный по умолчанию.</summary>
    /// <remarks>EN: Text font; empty = system default.</remarks>
    public string FpsOverlayFont { get; set; } = "";
    /// <summary>Цвет текста FPS, hex (#RRGGBB).</summary>
    /// <remarks>EN: FPS text color, hex (#RRGGBB).</remarks>
    public string FpsOverlayTextColor { get; set; } = "#00FF00";
    /// <summary>Цвет подложки под текстом, hex (#RRGGBB) — непрозрачность отдельно, см. FpsOverlayBgOpacity.</summary>
    /// <remarks>EN: Backing color behind the text, hex (#RRGGBB) — opacity is separate, see FpsOverlayBgOpacity.</remarks>
    public string FpsOverlayBgColor { get; set; } = "#000000";
    /// <summary>Непрозрачность подложки, 0..100%.</summary>
    /// <remarks>EN: Backing opacity, 0..100%.</remarks>
    public int FpsOverlayBgOpacity { get; set; } = 59;
    /// <summary>Если true — окошко ставится по сохранённым FpsOverlayX/Y (пользователь перетащил его
    /// мышью), а не по углу из FpsOverlayCorner. Выставляется автоматически при перетаскивании
    /// (см. FpsOverlayWindow) и сбрасывается кнопкой «Сбросить положение» или выбором угла в списке.</summary>
    /// <remarks>EN: If true — the window is positioned using the saved FpsOverlayX/Y (the user dragged it
    /// with the mouse), rather than by the corner from FpsOverlayCorner. Set automatically when dragging
    /// (see FpsOverlayWindow) and reset by the "Reset position" button or by picking a corner from the list.</remarks>
    public bool FpsOverlayUseManualPos { get; set; }
    /// <summary>Сохранённое положение окошка (левый верхний угол, экранные координаты), когда
    /// FpsOverlayUseManualPos == true. NaN, пока пользователь ни разу не перетаскивал окошко.</summary>
    /// <remarks>EN: The window's saved position (top-left corner, screen coordinates), when
    /// FpsOverlayUseManualPos == true. NaN until the user has ever dragged the window.</remarks>
    public double FpsOverlayX { get; set; } = double.NaN;
    public double FpsOverlayY { get; set; } = double.NaN;
    /// <summary>Эффект кромки подложки счётчика FPS: none (выключено) / pulse (дыхание-подсветка) /
    /// snake (бегущая по периметру полоса, см. FpsEdgeFxControl).</summary>
    /// <remarks>EN: The FPS counter backing's edge effect: none (off) / pulse (breathing highlight) /
    /// snake (a stripe running along the perimeter, see FpsEdgeFxControl).</remarks>
    public string FpsOverlayEdgeFx { get; set; } = "none";
    /// <summary>Цвет эффекта кромки, hex (#RRGGBB); пусто = берётся FpsOverlayTextColor.</summary>
    /// <remarks>EN: Edge effect color, hex (#RRGGBB); empty = FpsOverlayTextColor is used.</remarks>
    public string FpsOverlayEdgeColor { get; set; } = "";
    /// <summary>Готовая декоративная рамка-картинка поверх подложки счётчика FPS: none (без рамки) /
    /// tech / bolts / boltsGlow (см. FpsOverlayWindow.FrameBitmap, assets/frame_fps_*.png).</summary>
    /// <remarks>EN: A ready-made decorative frame image over the FPS counter backing: none (no frame) /
    /// tech / bolts / boltsGlow (see FpsOverlayWindow.FrameBitmap, assets/frame_fps_*.png).</remarks>
    public string FpsOverlayFrame { get; set; } = "none";
    public double WindowX { get; set; } = double.NaN;
    public double WindowY { get; set; } = double.NaN;
    public double WindowWidth { get; set; } = 1100;
    public double WindowHeight { get; set; } = 720;

    [JsonIgnore] public SptFlavor Flavor => SptFlavor.Find(SptFlavorKey);
    /// <summary>Что показывать в «Издание».</summary>
    /// <remarks>EN: What to show in "Edition".</remarks>
    [JsonIgnore] public string EditionLabel => string.IsNullOrWhiteSpace(EditionText) ? Flavor.EditionLabel : EditionText;

    // ---------- хранение ----------
    // EN: ---------- storage ----------
    public static string Dir => AppContext.BaseDirectory;
    public static string FilePath => Path.Combine(Dir, "SPT_Launcher.json");

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Settings Load()
    {
        Settings s;
        try { s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings(); }
        catch { s = new Settings(); }
        s.Normalize();
        return s;
    }

    public void Save()
    {
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json)); }
        catch (Exception ex) { Log.Error("Save settings", ex); }
    }

    void Normalize()
    {
        // встроенный сервер всегда есть и всегда первый
        // EN: the built-in server always exists and is always first
        Servers.RemoveAll(x => x.Id == LocalServerId);
        Servers.Insert(0, new ServerEntry { Name = "Local Server", Address = "127.0.0.1:6969", Id = LocalServerId, Locked = true });
        foreach (var x in Servers.Where(x => x.Id == 0)) x.Id = Random.Shared.Next(1, int.MaxValue);
        if (Language != "ru" && Language != "en") Language = "ru";
        // старое значение по умолчанию теперь задаётся сборкой SPT, а не хранится в файле
        // EN: the old default value is now set by the SPT build, not stored in the file
        if (EditionText == "SPT-BLEEDINGEDGEMODS-5.0.0") EditionText = "";
        if (SptFlavor.All.All(f => f.Key != SptFlavorKey)) SptFlavorKey = "spt";
    }

    /// <summary>Папка игры: заданная вручную или папка выше лаунчера.</summary>
    /// <remarks>EN: The game folder: manually set, or the folder above the launcher.</remarks>
    public string ResolveGameDir()
    {
        if (EnableGamePath && Directory.Exists(GamePath)) return GamePath;
        var d = new DirectoryInfo(Dir.TrimEnd(Path.DirectorySeparatorChar));
        // лаунчер лежит в SPT_Runtime или рядом с EscapeFromTarkov.exe
        // EN: the launcher sits in SPT_Runtime or next to EscapeFromTarkov.exe
        if (File.Exists(Path.Combine(d.FullName, "EscapeFromTarkov.exe"))) return d.FullName;
        return d.Parent?.FullName ?? d.FullName;
    }
}
