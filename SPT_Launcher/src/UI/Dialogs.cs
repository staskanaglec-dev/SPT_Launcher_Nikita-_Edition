using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace SptLauncher;

public static class Dialogs
{
    /// <summary>Модальная форма: тело + кнопки OK/Отмена. validate возвращает текст ошибки или null.</summary>
    /// <remarks>EN: A modal form: body + OK/Cancel buttons. validate returns an error text or null.</remarks>
    public static async Task<bool> Form(Window owner, string title, Control body, string ok, string cancel,
        Func<string?>? validate = null, bool danger = false, bool singleButton = false)
    {
        var dlg = new Window
        {
            Title = title,
            Width = 440,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Ui.Bg,
            ShowInTaskbar = false,
            FontFamily = owner.FontFamily,
        };
        var err = Ui.Txt("", 12, (AppTheme.Cur.Light ? Ui.B("#b3261e") : Ui.B("#ff8a80")), wrap: true);
        err.IsVisible = false;

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        if (!singleButton) buttons.Children.Add(Ui.Btn(cancel, () => dlg.Close(false)));
        buttons.Children.Add(Ui.Btn(ok, () =>
        {
            var e = validate?.Invoke();
            if (e != null) { err.Text = e; err.IsVisible = true; return; }
            dlg.Close(true);
        }, accent: !danger, danger: danger));

        dlg.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 12,
            Children = { Ui.Txt(title.ToUpperInvariant(), 15, Ui.Accent, bold: true), body, err, buttons },
        };
        return await dlg.ShowDialog<bool>(owner);
    }

    public static Task<bool> Confirm(Window owner, string title, string text, string ok, string cancel, bool danger = false)
        => Form(owner, title, Ui.Txt(text, 14, wrap: true), ok, cancel, danger: danger);

    public static Task Error(Window owner, string text)
        => Form(owner, Loc.T("errTitle"), Ui.Txt(text, 14, wrap: true), Loc.T("close"), "", singleButton: true);

    public static TextBox Input(string watermark, string text = "")
        => new() { Watermark = watermark, Text = text };

    public static StackPanel Labeled(string label, Control c)
        => new() { Spacing = 4, Children = { Ui.Txt(label, 12, Ui.Muted), c } };
}
