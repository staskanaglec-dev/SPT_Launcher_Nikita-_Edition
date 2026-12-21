using System.Reflection;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace SptLauncher;

/// <summary>Встроенные картинки: логотип, иконка, фон по умолчанию.</summary>
public static class Assets
{
    /// <summary>Окно 1426×757 минус левая планка 228 px = область фона 1198×757.</summary>
    public const int WindowWidth = 1426, WindowHeight = 757, SidebarWidth = 228;
    public const int BgWidth = WindowWidth - SidebarWidth, BgHeight = WindowHeight;

    /// <summary>Black Division, 3-я присланная версия рамки — картинка уже сделана пользователем размером
    /// почти точно под окно (1420×756 из 1426×757), поэтому используется БЕЗ масштабирования, 1:1, с
    /// небольшим центрирующим отступом (3,1). Внутри неё уже есть своя непрозрачная панель слева (под
    /// «Серверы/Профили») и прозрачная зона справа (под бойца/баннеры) — границы замерены по пикселям
    /// присланного файла (frame_bd_soldier.png): панель → прозрачная зона на x=274, правая кромка рамки
    /// (где начинается прозрачная зона внутри) на x=1360, верх интерьера на y=59, низ — на y=690.</summary>
    public const int BdFrameW = 1420, BdFrameH = 756;
    public const int BdFrameOffX = 3, BdFrameOffY = 1;
    public const int SidebarWidthBD = BdFrameOffX + 274;
    /// <summary>Правая кромка рамки (x=1360 внутри картинки + отступ BdFrameOffX) в абсолютных
    /// координатах окна — дальше вправо начинается непрозрачная декоративная полоса с заклёпками.
    /// Контент страниц (кроме «Игры», которая и так всё размечает вручную внутри этой зоны) рисуется
    /// во всю ширину _content и может на неё залезать — см. ContentSafeWidthBD ниже, которым страницы
    /// вроде ServerLogPage ограничивают свою ширину, чтобы не заезжать под эту полосу.</summary>
    public const int BdFrameInnerRightX = BdFrameOffX + 1360;
    /// <summary>Ширина безопасной (без заезда под правую декоративную полосу рамки) зоны контента для
    /// Black Division, считая от начала _content (сразу после сайдбара, SidebarWidthBD).</summary>
    public const int ContentSafeWidthBD = BdFrameInnerRightX - SidebarWidthBD;

    /// <summary>Высота шапки (вкладки/иконка игрока) — после неё начинается _content. Используется
    /// отдельной константой только здесь, для расчёта ContentSafeHeightBD; в остальных местах кода
    /// (MainWindow, GamePage) эта же высота пока задана как литерал 105 — не трогаем, чтобы не
    /// расходиться с их собственными комментариями/расчётами.</summary>
    public const int HeaderHeight = 105;
    /// <summary>Нижняя кромка интерьера рамки (y=690 внутри картинки + отступ BdFrameOffY) в абсолютных
    /// координатах окна — ниже начинается нижняя декоративная полоса рамки с заклёпками, симметрично
    /// правой (см. BdFrameInnerRightX). Те же числа (105+586=691) уже использовались для зоны наведения
    /// дыма (_bdSmokeHotspot) — там это было подобрано и проверено визуально.</summary>
    public const int BdFrameInnerBottomY = BdFrameOffY + 690;
    /// <summary>Высота безопасной зоны контента по вертикали для Black Division, считая от верха
    /// _content (сразу под шапкой).</summary>
    public const int ContentSafeHeightBD = BdFrameInnerBottomY - HeaderHeight;

    static Bitmap? Load(string name)
    {
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            return s == null ? null : new Bitmap(s);
        }
        catch (Exception ex) { Log.Error("Asset " + name, ex); return null; }
    }

    /// <summary>Встроенный текстовый ресурс по имени (заготовки sptSettings-файлов — см. их
    /// EmbeddedResource в csproj и GameSettingsPage). В отличие от Get(...) не кэшируется — нужен
    /// один-два раза за всё время работы, кэш тут не экономит ничего заметного.</summary>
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
    public const string PresentMonExe = "PresentMon-2.6.1-x64.exe";

    /// <summary>Извлекает встроенный бинарник на диск, в папку "tools" рядом с SPT_Launcher.json
    /// (его нужно запускать отдельным процессом, из памяти это сделать нельзя). Переизвлекает только
    /// если файла ещё нет или его размер не совпадает со встроенным — не трогает диск лишний раз при
    /// каждом запуске. Возвращает путь к файлу или null при ошибке.</summary>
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
    public static Bitmap? Get(string name)
    {
        if (!Cache.TryGetValue(name, out var b)) Cache[name] = b = Load(name);
        return b;
    }

    static Bitmap? _logo, _icon, _launcherIcon, _bg, _frameConsole;
    public static Bitmap? Logo => _logo ??= Load("logo.png");
    /// <summary>Заглушка аватара игрока (когда нет своей иконки профиля в PlayerIcons).</summary>
    public static Bitmap? Icon => _icon ??= Load("icon.png");
    /// <summary>Собственная иконка лаунчера — окно, трей, задача. Отдельно от аватара игрока.</summary>
    public static Bitmap? LauncherIcon => _launcherIcon ??= Load("launcher_icon.png");
    public static Bitmap? DefaultBackground => _bg ??= Load("bg_default.jpg");
    /// <summary>Декоративная рамка (прислана пользователем), которой обрамлено окно лога сервера
    /// на вкладке «Сервер» — см. ServerLogPage. Прозрачная середина, тонкая окантовка по краям.</summary>
    public static Bitmap? FrameConsole => _frameConsole ??= Load("frame_console.png");

    public static WindowIcon? WindowIcon() => (LauncherIcon ?? Icon) is { } b ? new WindowIcon(b) : null;
}
