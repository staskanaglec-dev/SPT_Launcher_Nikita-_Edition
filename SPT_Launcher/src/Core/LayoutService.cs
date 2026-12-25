using Avalonia.Controls;
using Avalonia.Media;

namespace SptLauncher;

/// <summary>Сервисный режим: хранит и применяет смещение/масштаб зарегистрированных элементов
/// интерфейса, не трогая их обычную раскладку (Grid/StackPanel) — сдвиг/масштаб накладываются поверх
/// неё через RenderTransform, поэтому пока Сервисный режим выключен (и ничего не было сохранено),
/// поведение лаунчера ничем не отличается от обычного.</summary>
/// <remarks>EN: Service Mode: stores and applies the offset/scale of registered UI elements, without
/// touching their normal layout (Grid/StackPanel) — the shift/scale is applied on top of it via
/// RenderTransform, so while Service Mode is off (and nothing has been saved), the launcher's behavior
/// is no different from usual.</remarks>
public sealed class LayoutService
{
    public static LayoutService I { get; } = new();

    public ServiceModeData Data { get; private set; } = ServiceModeData.Load();

    sealed class Entry
    {
        public required string Id;
        public required Control Control;
        public string? AssetResource;
        public readonly TranslateTransform Translate = new();
        public readonly ScaleTransform Scale = new();
    }

    readonly List<Entry> _entries = new();

    /// <summary>Регистрирует элемент под уникальным id — сразу накладывает сохранённое смещение/масштаб,
    /// если оно уже было сохранено раньше. assetResource — имя встроенного ресурса (например "logo.png"),
    /// который можно заменить своим файлом через оверлей Сервисного режима; null — у элемента нет
    /// подменяемого файла, доступно только перемещение/масштаб.</summary>
    /// <remarks>EN: Registers an element under a unique id — immediately applies the saved offset/scale,
    /// if one was already saved before. assetResource — the name of an embedded resource (e.g.
    /// "logo.png") that can be replaced with the user's own file via the Service Mode overlay; null — the
    /// element has no replaceable file, only move/scale is available.</remarks>
    public void Register(string id, Control c, string? assetResource = null)
    {
        _entries.RemoveAll(e => e.Id == id);
        var e = new Entry { Id = id, Control = c, AssetResource = assetResource };
        var group = new TransformGroup();
        group.Children.Add(e.Scale);
        group.Children.Add(e.Translate);
        c.RenderTransform = group;
        c.RenderTransformOrigin = new Avalonia.RelativePoint(0.5, 0.5, Avalonia.RelativeUnit.Relative);
        _entries.Add(e);
        Apply(id);
    }

    public void Unregister(string id) => _entries.RemoveAll(x => x.Id == id);

    /// <summary>Снимок всех сейчас зарегистрированных элементов — читает оверлей Сервисного режима,
    /// чтобы отрисовать рамки-ручки поверх них.</summary>
    /// <remarks>EN: A snapshot of all currently registered elements — read by the Service Mode overlay to
    /// draw handle outlines over them.</remarks>
    public IReadOnlyList<(string Id, Control Control, string? AssetResource)> Snapshot()
        => _entries.Select(e => (e.Id, e.Control, e.AssetResource)).ToList();

    public ElementLayout Get(string id)
    {
        if (!Data.Elements.TryGetValue(id, out var l)) { l = new ElementLayout(); Data.Elements[id] = l; }
        return l;
    }

    public void Apply(string id)
    {
        if (!Data.Elements.TryGetValue(id, out var l)) return;
        foreach (var e in _entries.Where(x => x.Id == id))
        {
            e.Translate.X = l.OffsetX; e.Translate.Y = l.OffsetY;
            e.Scale.ScaleX = e.Scale.ScaleY = l.Scale <= 0.1 ? 1.0 : l.Scale;
        }
    }

    public void ApplyAll() { foreach (var id in _entries.Select(e => e.Id).Distinct().ToList()) Apply(id); }

    public void SetOffset(string id, double x, double y) { var l = Get(id); l.OffsetX = x; l.OffsetY = y; Apply(id); }
    public void SetScale(string id, double scale) { var l = Get(id); l.Scale = Math.Clamp(scale, 0.3, 3.0); Apply(id); }

    public void ResetOne(string id)
    {
        Data.Elements.Remove(id);
        foreach (var e in _entries.Where(x => x.Id == id)) { e.Translate.X = 0; e.Translate.Y = 0; e.Scale.ScaleX = e.Scale.ScaleY = 1.0; }
    }

    public void ResetAll()
    {
        Data.Elements.Clear();
        foreach (var e in _entries) { e.Translate.X = 0; e.Translate.Y = 0; e.Scale.ScaleX = e.Scale.ScaleY = 1.0; }
    }

    public void Save() => Data.Save();

    // ---------- порядок разделов (например, секций на странице «Настройки») ----------
    // EN: ---------- section order (e.g. the sections on the Settings page) ----------
    /// <summary>Сохранённый порядок ключей для списка listId, если он есть и набор ключей в точности
    /// совпадает с defaultOrder (иначе, например после обновления лаунчера с новым разделом, старый
    /// сохранённый порядок не подходит и используется порядок по умолчанию).</summary>
    /// <remarks>EN: The saved key order for listId, if any, and only if its set of keys exactly matches
    /// defaultOrder (otherwise — e.g. after a launcher update adds a new section — the old saved order
    /// doesn't fit and the default order is used instead).</remarks>
    public List<string> GetSectionOrder(string listId, IReadOnlyList<string> defaultOrder)
    {
        if (Data.SectionOrders.TryGetValue(listId, out var saved) && new HashSet<string>(saved).SetEquals(defaultOrder))
            return saved;
        return defaultOrder.ToList();
    }

    public void SetSectionOrder(string listId, List<string> order)
    {
        Data.SectionOrders[listId] = order;
        Data.Save();
    }
}
