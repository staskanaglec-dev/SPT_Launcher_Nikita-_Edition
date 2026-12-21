using System.Text.Json;
using System.Text.Json.Serialization;

namespace SptLauncher;

public sealed class ServerEntry
{
    public string Name { get; set; } = "";
    /// <summary>host:port без схемы (сервер SPT работает по https).</summary>
    public string Address { get; set; } = "";
    public int Id { get; set; }
    /// <summary>Встроенный сервер: нельзя править и удалять.</summary>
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
    public string SptFlavorKey { get; set; } = "spt";
    /// <summary>Ключ темы оформления: default / orange / blue / black / white.</summary>
    public string ThemeName { get; set; } = "default";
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
    public string ServerViewMode { get; set; } = "themedLog";
    /// <summary>Отрисовка окна: software (программная, стабильная — по умолчанию) или gpu (быстрее, но на некоторых драйверах окно мерцает или пропадает).</summary>
    public string Renderer { get; set; } = "software";
    /// <summary>Надпись «Издание» на главном экране. С версии, где добавили автообновление,
    /// подтягивается сама из ответа сервера (/launcher/v2/version) при каждом подключении
    /// (см. AppState.ConnectAsync) — руками в json лезть не обязательно, разве что переопределить.</summary>
    public string EditionText { get; set; } = "";
    /// <summary>Громкость звуков интерфейса, 0..100: кнопка «Играть» и наведение на кнопки.</summary>
    public int SoundPlayVolume { get; set; } = 80;
    public int SoundHoverVolume { get; set; } = 60;
    /// <summary>Внешняя программа (например, Phoenix-DRX): путь, аргументы, когда запускать.</summary>
    public string ToolPath { get; set; } = "";
    public string ToolArgs { get; set; } = "";
    public string ToolMode { get; set; } = ToolService.ModeButton;
    public bool ToolCloseWithGame { get; set; } = true;
    /// <summary>Свой фон (копия файла рядом с лаунчером); пусто = фон по умолчанию.</summary>
    public string BackgroundPath { get; set; } = "";
    /// <summary>Затемнение фона, 0..0.8.</summary>
    public double BackgroundDim { get; set; }
    /// <summary>Настройки → Эффекты: волна подсветки кнопок слева направо, глитч, молния — и их общий цвет
    /// (пусто = берётся акцентный цвет текущей темы, см. MainWindow.ApplyButtonFx).</summary>
    public bool FxWave { get; set; }
    public bool FxGlitch { get; set; }
    public bool FxLightning { get; set; }
    public string FxColor { get; set; } = "";
    /// <summary>Чем подсвечивается кнопка при наведении мыши: pulse (дыхание, по умолчанию) / wave
    /// (переливается слева-направо-обратно) / glitch (рывки смещения) / lightning (вспышки-разряды).</summary>
    public string HoverStyle { get; set; } = "pulse";
    /// <summary>Глобальный выключатель — Настройки → Эффекты → «Отключить все эффекты». Пока включён,
    /// гасит вообще все визуальные эффекты лаунчера, во всех темах разом: подсветку при наведении на
    /// любую кнопку/баннер (HoverGlow), подсветку баннера рамкой (GamePage.Banner), волну/глитч/молнию
    /// (ButtonFxOverlay), дым Black Division (SmokeOverlay), испарения Biohazard (BioOverlay) и подсветку
    /// связей «сети» (NetworkOverlay) — см. эти места. Персонально включённые FxWave/FxGlitch/FxLightning
    /// и выбранный HoverStyle при этом НЕ сбрасываются, только временно подавляются — выключив этот
    /// флажок обратно, пользователь получит все свои настройки эффектов как было.</summary>
    public bool EffectsAllOff { get; set; }
    /// <summary>Показывать поверх игры окошко со счётчиком FPS (встроенный PresentMon.exe,
    /// извлекается на диск при первом использовании — см. Assets.ExtractTool/FpsMonitor). Нужны
    /// права администратора или членство в группе Windows "Performance Log Users".</summary>
    public bool FpsOverlayEnabled { get; set; }
    /// <summary>Угол экрана для окошка FPS: TopLeft / TopRight / BottomLeft / BottomRight.</summary>
    public string FpsOverlayCorner { get; set; } = "TopRight";
    /// <summary>Размер шрифта числа FPS, px.</summary>
    public int FpsOverlayFontSize { get; set; } = 20;
    /// <summary>Шрифт текста; пусто = системный по умолчанию.</summary>
    public string FpsOverlayFont { get; set; } = "";
    /// <summary>Цвет текста FPS, hex (#RRGGBB).</summary>
    public string FpsOverlayTextColor { get; set; } = "#00FF00";
    /// <summary>Цвет подложки под текстом, hex (#RRGGBB) — непрозрачность отдельно, см. FpsOverlayBgOpacity.</summary>
    public string FpsOverlayBgColor { get; set; } = "#000000";
    /// <summary>Непрозрачность подложки, 0..100%.</summary>
    public int FpsOverlayBgOpacity { get; set; } = 59;
    /// <summary>Если true — окошко ставится по сохранённым FpsOverlayX/Y (пользователь перетащил его
    /// мышью), а не по углу из FpsOverlayCorner. Выставляется автоматически при перетаскивании
    /// (см. FpsOverlayWindow) и сбрасывается кнопкой «Сбросить положение» или выбором угла в списке.</summary>
    public bool FpsOverlayUseManualPos { get; set; }
    /// <summary>Сохранённое положение окошка (левый верхний угол, экранные координаты), когда
    /// FpsOverlayUseManualPos == true. NaN, пока пользователь ни разу не перетаскивал окошко.</summary>
    public double FpsOverlayX { get; set; } = double.NaN;
    public double FpsOverlayY { get; set; } = double.NaN;
    /// <summary>Эффект кромки подложки счётчика FPS: none (выключено) / pulse (дыхание-подсветка) /
    /// snake (бегущая по периметру полоса, см. FpsEdgeFxControl).</summary>
    public string FpsOverlayEdgeFx { get; set; } = "none";
    /// <summary>Цвет эффекта кромки, hex (#RRGGBB); пусто = берётся FpsOverlayTextColor.</summary>
    public string FpsOverlayEdgeColor { get; set; } = "";
    /// <summary>Готовая декоративная рамка-картинка поверх подложки счётчика FPS: none (без рамки) /
    /// tech / bolts / boltsGlow (см. FpsOverlayWindow.FrameBitmap, assets/frame_fps_*.png).</summary>
    public string FpsOverlayFrame { get; set; } = "none";
    public double WindowX { get; set; } = double.NaN;
    public double WindowY { get; set; } = double.NaN;
    public double WindowWidth { get; set; } = 1100;
    public double WindowHeight { get; set; } = 720;

    [JsonIgnore] public SptFlavor Flavor => SptFlavor.Find(SptFlavorKey);
    /// <summary>Что показывать в «Издание».</summary>
    [JsonIgnore] public string EditionLabel => string.IsNullOrWhiteSpace(EditionText) ? Flavor.EditionLabel : EditionText;

    // ---------- хранение ----------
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
        Servers.RemoveAll(x => x.Id == LocalServerId);
        Servers.Insert(0, new ServerEntry { Name = "Local Server", Address = "127.0.0.1:6969", Id = LocalServerId, Locked = true });
        foreach (var x in Servers.Where(x => x.Id == 0)) x.Id = Random.Shared.Next(1, int.MaxValue);
        if (Language != "ru" && Language != "en") Language = "ru";
        // старое значение по умолчанию теперь задаётся сборкой SPT, а не хранится в файле
        if (EditionText == "SPT-BLEEDINGEDGEMODS-5.0.0") EditionText = "";
        if (SptFlavor.All.All(f => f.Key != SptFlavorKey)) SptFlavorKey = "spt";
    }

    /// <summary>Папка игры: заданная вручную или папка выше лаунчера.</summary>
    public string ResolveGameDir()
    {
        if (EnableGamePath && Directory.Exists(GamePath)) return GamePath;
        var d = new DirectoryInfo(Dir.TrimEnd(Path.DirectorySeparatorChar));
        // лаунчер лежит в SPT_Runtime или рядом с EscapeFromTarkov.exe
        if (File.Exists(Path.Combine(d.FullName, "EscapeFromTarkov.exe"))) return d.FullName;
        return d.Parent?.FullName ?? d.FullName;
    }
}
