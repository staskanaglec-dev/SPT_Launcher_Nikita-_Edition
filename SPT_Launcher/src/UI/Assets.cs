using System.Reflection;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace SptLauncher;

/// <summary>Встроенные картинки: логотип, иконка, фон по умолчанию.</summary>
/// <remarks>EN: Embedded images: logo, icon, default background.</remarks>
public static class Assets
{
    /// <summary>Окно 1426×757 минус левая планка 228 px = область фона 1198×757.</summary>
    /// <remarks>EN: Window 1426×757 minus the left bar 228 px = background area 1198×757.</remarks>
    public const int WindowWidth = 1426, WindowHeight = 757, SidebarWidth = 228;
    public const int BgWidth = WindowWidth - SidebarWidth, BgHeight = WindowHeight;

    /// <summary>Black Division, 3-я присланная версия рамки — картинка уже сделана пользователем размером
    /// почти точно под окно (1420×756 из 1426×757), поэтому используется БЕЗ масштабирования, 1:1, с
    /// небольшим центрирующим отступом (3,1). Внутри неё уже есть своя непрозрачная панель слева (под
    /// «Серверы/Профили») и прозрачная зона справа (под бойца/баннеры) — границы замерены по пикселям
    /// присланного файла (frame_bd_soldier.png): панель → прозрачная зона на x=274, правая кромка рамки
    /// (где начинается прозрачная зона внутри) на x=1360, верх интерьера на y=59, низ — на y=690.</summary>
    /// <remarks>EN: Black Division, 3rd supplied frame version — the image was already made by the user at a size
    /// almost exactly matching the window (1420×756 of 1426×757), so it's used WITHOUT scaling, 1:1, with
    /// a small centering offset (3,1). It already has its own opaque panel on the left (for
    /// "Servers/Profiles") and a transparent zone on the right (for the soldier/banners) — the boundaries were measured pixel by pixel
    /// in the supplied file (frame_bd_soldier.png): panel → transparent zone at x=274, the frame's right edge
    /// (where the transparent zone starts inside) at x=1360, interior top at y=59, bottom at y=690.</remarks>
    public const int BdFrameW = 1420, BdFrameH = 756;
    public const int BdFrameOffX = 3, BdFrameOffY = 1;
    public const int SidebarWidthBD = BdFrameOffX + 274;
    /// <summary>Правая кромка рамки (x=1360 внутри картинки + отступ BdFrameOffX) в абсолютных
    /// координатах окна — дальше вправо начинается непрозрачная декоративная полоса с заклёпками.
    /// Контент страниц (кроме «Игры», которая и так всё размечает вручную внутри этой зоны) рисуется
    /// во всю ширину _content и может на неё залезать — см. ContentSafeWidthBD ниже, которым страницы
    /// вроде ServerLogPage ограничивают свою ширину, чтобы не заезжать под эту полосу.</summary>
    /// <remarks>EN: The frame's right edge (x=1360 inside the image + the BdFrameOffX offset) in absolute
    /// window coordinates — further right starts the opaque decorative strip with rivets.
    /// Page content (except "Game", which lays everything out manually inside this zone anyway) is rendered
    /// across the full width of _content and may overlap it — see ContentSafeWidthBD below, which pages
    /// like ServerLogPage use to limit their width so they don't go under this strip.</remarks>
    public const int BdFrameInnerRightX = BdFrameOffX + 1360;
    /// <summary>Ширина безопасной (без заезда под правую декоративную полосу рамки) зоны контента для
    /// Black Division, считая от начала _content (сразу после сайдбара, SidebarWidthBD).</summary>
    /// <remarks>EN: Width of the safe (not going under the frame's right decorative strip) content zone for
    /// Black Division, counted from the start of _content (right after the sidebar, SidebarWidthBD).</remarks>
    public const int ContentSafeWidthBD = BdFrameInnerRightX - SidebarWidthBD;

    /// <summary>Высота шапки (вкладки/иконка игрока) — после неё начинается _content. Используется
    /// отдельной константой только здесь, для расчёта ContentSafeHeightBD; в остальных местах кода
    /// (MainWindow, GamePage) эта же высота пока задана как литерал 105 — не трогаем, чтобы не
    /// расходиться с их собственными комментариями/расчётами.</summary>
    /// <remarks>EN: Header height (tabs/player icon) — _content starts after it. It's used
    /// as a separate constant only here, to compute ContentSafeHeightBD; elsewhere in the code
    /// (MainWindow, GamePage) the same height is still given as the literal 105 — left as is so it doesn't
    /// diverge from their own comments/calculations.</remarks>
    public const int HeaderHeight = 105;
    /// <summary>Нижняя кромка интерьера рамки (y=690 внутри картинки + отступ BdFrameOffY) в абсолютных
    /// координатах окна — ниже начинается нижняя декоративная полоса рамки с заклёпками, симметрично
    /// правой (см. BdFrameInnerRightX). Те же числа (105+586=691) уже использовались для зоны наведения
    /// дыма (_bdSmokeHotspot) — там это было подобрано и проверено визуально.</summary>
    /// <remarks>EN: The interior's bottom edge of the frame (y=690 inside the image + the BdFrameOffY offset) in absolute
    /// window coordinates — below starts the bottom decorative strip of the frame with rivets, symmetric to
    /// the right one (see BdFrameInnerRightX). The same numbers (105+586=691) were already used for the smoke
    /// hover zone (_bdSmokeHotspot) — that was tuned and checked visually there.</remarks>
    public const int BdFrameInnerBottomY = BdFrameOffY + 690;
    /// <summary>Верхняя кромка интерьера рамки (y=59 внутри картинки + отступ BdFrameOffY) в абсолютных
    /// координатах окна — выше шапки (HeaderHeight=105): используется для эффектов (дождь/снег), которым
    /// нужна вся видимая площадь картинки целиком, а не только зона под шапкой, где рисуются вкладки/страница.</summary>
    /// <remarks>EN: The interior's top edge of the frame (y=59 inside the image + the BdFrameOffY offset) in
    /// absolute window coordinates — above the header (HeaderHeight=105): used by effects (rain/snow) that
    /// need the whole visible picture area, not just the zone below the header where the tabs/page are drawn.</remarks>
    public const int BdFrameInnerTopY = BdFrameOffY + 59;
    /// <summary>Высота безопасной зоны контента по вертикали для Black Division, считая от верха
    /// _content (сразу под шапкой).</summary>
    /// <remarks>EN: Vertical height of the safe content zone for Black Division, counted from the top of
    /// _content (right below the header).</remarks>
    public const int ContentSafeHeightBD = BdFrameInnerBottomY - HeaderHeight;

    static Bitmap? Load(string name)
    {
        try
        {
            // Сервисный режим: файл с тем же именем в service_mode_overrides подменяет встроенный
            // ресурс (см. AssetOverrides) — проверяем его первым.
            // EN: Service Mode: a file with the same name in service_mode_overrides overrides the
            // embedded resource (see AssetOverrides) — checked first.
            var over = AssetOverrides.Open(name);
            using var s = over ?? Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            return s == null ? null : new Bitmap(s);
        }
        catch (Exception ex) { Log.Error("Asset " + name, ex); return null; }
    }

    /// <summary>Сбрасывает кэш встроенных картинок, чтобы следующее обращение перечитало файл с диска
    /// (используется Сервисным режимом сразу после подмены/сброса картинки, чтобы не ждать перезапуска
    /// лаунчера). name == null — сбросить вообще весь кэш.</summary>
    /// <remarks>EN: Clears the embedded-image cache so the next access re-reads the file from disk (used
    /// by Service Mode right after an image is replaced/reset, so there's no need to restart the
    /// launcher). name == null — clear the entire cache.</remarks>
    public static void InvalidateCache(string? name = null)
    {
        if (name == null) { Cache.Clear(); _logo = _icon = _launcherIcon = _bg = _frameConsole = null; return; }
        Cache.Remove(name);
        switch (name)
        {
            case "logo.png": _logo = null; break;
            case "icon.png": _icon = null; break;
            case "launcher_icon.png": _launcherIcon = null; break;
            case "bg_default.jpg": _bg = null; break;
            case "frame_console.png": _frameConsole = null; break;
        }
    }

    /// <summary>Встроенный текстовый ресурс по имени (заготовки sptSettings-файлов — см. их
    /// EmbeddedResource в csproj и GameSettingsPage). В отличие от Get(...) не кэшируется — нужен
    /// один-два раза за всё время работы, кэш тут не экономит ничего заметного.</summary>
    /// <remarks>EN: An embedded text resource by name (sptSettings-file templates — see their
    /// EmbeddedResource entry in csproj and GameSettingsPage). Unlike Get(...), it isn't cached — it's needed
    /// only once or twice during the whole run, so a cache wouldn't save anything noticeable here.</remarks>
    public static string? GetText(string name)
    {
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (s == null) return null;
            using var r = new StreamReader(s);
            return r.ReadToEnd();
        }
        catch (Exception ex) { Log.Error("Asset " + name, ex); return null; }
    }

    /// <summary>Имя встроенного PresentMon.exe (Intel, ETW-трассировка презентации кадров) — см.
    /// EmbeddedResource в csproj, ExtractTool и FpsMonitor.</summary>
    /// <remarks>EN: Name of the embedded PresentMon.exe (Intel, ETW frame presentation tracing) — see
    /// its EmbeddedResource entry in csproj, ExtractTool and FpsMonitor.</remarks>
    public const string PresentMonExe = "PresentMon-2.6.1-x64.exe";

    /// <summary>Извлекает встроенный бинарник на диск, в папку "tools" рядом с SPT_Launcher.json
    /// (его нужно запускать отдельным процессом, из памяти это сделать нельзя). Переизвлекает только
    /// если файла ещё нет или его размер не совпадает со встроенным — не трогает диск лишний раз при
    /// каждом запуске. Возвращает путь к файлу или null при ошибке.</summary>
    /// <remarks>EN: Extracts the embedded binary to disk, into a "tools" folder next to SPT_Launcher.json
    /// (it needs to be run as a separate process, which can't be done from memory). Re-extracts only
    /// if the file doesn't exist yet or its size doesn't match the embedded one — doesn't touch the disk needlessly on
    /// every launch. Returns the file path or null on error.</remarks>
    public static string? ExtractTool(string resourceName)
    {
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
            if (s == null) return null;
            var dir = Path.Combine(Settings.Dir, "tools");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, resourceName);
            if (!File.Exists(path) || new FileInfo(path).Length != s.Length)
            {
                using var f = File.Create(path);
                s.CopyTo(f);
            }
            return path;
        }
        catch (Exception ex) { Log.Error("Extract tool " + resourceName, ex); return null; }
    }

    static readonly Dictionary<string, Bitmap?> Cache = new();
    /// <summary>Встроенная картинка по имени ресурса (с кэшем).</summary>
    /// <remarks>EN: An embedded image by resource name (cached).</remarks>
    public static Bitmap? Get(string name)
    {
        if (!Cache.TryGetValue(name, out var b)) Cache[name] = b = Load(name);
        return b;
    }

    static Bitmap? _logo, _icon, _launcherIcon, _bg, _frameConsole;
    public static Bitmap? Logo => _logo ??= Load("logo.png");
    /// <summary>Заглушка аватара игрока (когда нет своей иконки профиля в PlayerIcons).</summary>
    /// <remarks>EN: Placeholder player avatar (when there is no own profile icon in PlayerIcons).</remarks>
    public static Bitmap? Icon => _icon ??= Load("icon.png");
    /// <summary>Собственная иконка лаунчера — окно, трей, задача. Отдельно от аватара игрока.</summary>
    /// <remarks>EN: The launcher's own icon — window, tray, taskbar. Separate from the player avatar.</remarks>
    public static Bitmap? LauncherIcon => _launcherIcon ??= Load("launcher_icon.png");
    public static Bitmap? DefaultBackground => _bg ??= Load("bg_default.jpg");
    /// <summary>Декоративная рамка (прислана пользователем), которой обрамлено окно лога сервера
    /// на вкладке «Сервер» — см. ServerLogPage. Прозрачная середина, тонкая окантовка по краям.</summary>
    /// <remarks>EN: A decorative frame (supplied by the user) that borders the server log window
    /// on the "Server" tab — see ServerLogPage. Transparent middle, a thin border around the edges.</remarks>
    public static Bitmap? FrameConsole => _frameConsole ??= Load("frame_console.png");

    public static WindowIcon? WindowIcon() => (LauncherIcon ?? Icon) is { } b ? new WindowIcon(b) : null;
}
