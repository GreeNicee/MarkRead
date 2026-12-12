using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Automation;
using Avalonia.Styling;
using MarkRead.Core;

namespace MarkRead;

internal sealed partial class ReaderWindow
{
    const string Folder = "M3 19V5Q3 4 4 4H9L12 7H20Q21 7 21 8V10H6L3 19H19L22 10H20";
    const string Moon = "M20 15A9 9 0 0 1 9 4A8.8 8.8 0 1 0 20 15Z";
    const string Sun = "M17 12A5 5 0 1 1 7 12A5 5 0 1 1 17 12M12 2V4M12 20V22M2 12H4M20 12H22M5 5L6 6M18 18L19 19M5 19L6 18M18 6L19 5";
    const string Tune = "M3 7H8M13 7H21M3 17H13M18 17H21M13 7A2.5 2.5 0 1 1 8 7A2.5 2.5 0 1 1 13 7M18 17A2.5 2.5 0 1 1 13 17A2.5 2.5 0 1 1 18 17";

    static StackPanel Row(double gap, params Control[] children)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = gap, VerticalAlignment = VerticalAlignment.Center };
        foreach (var child in children) row.Children.Add(child);
        return row;
    }

    Control Toolbar()
    {
        var p = _palette;
        var left = Row(4);
        if (_history.Count > 0)
            left.Children.Add(p.Button(Palette.Icon("M20 12H4M11 5L4 12L11 19", p.Ink), "Назад · Alt+←", async () => await BackAsync()));
        var open = Row(8, Palette.Icon(Folder, p.Ink), p.Label("Открыть"));
        left.Children.Add(p.Button(open, "Открыть файл · Ctrl+O", async () => await PickAsync()));
        var file = p.Label(_document is null ? "" : Path.GetFileName(_document.FilePath) ?? "Пример", 13, p.Muted);
        file.HorizontalAlignment = HorizontalAlignment.Center;
        file.TextTrimming = TextTrimming.CharacterEllipsis;
        file.Margin = new(8, 0);
        var dark = ActualThemeVariant == ThemeVariant.Dark;
        var theme = p.Button(Palette.Icon(dark ? Sun : Moon, p.Ink), dark ? "Светлая тема" : "Тёмная тема", SwitchTheme);
        var shortcut = OperatingSystem.IsMacOS() ? "⌘+," : "Ctrl+,";
        var options = p.Button(Palette.Icon(Tune, p.Ink), "Настройки · " + shortcut, () => ShowPreferences(ShowActivated));
        options.Name = "OpenPreferences";
        AutomationProperties.SetAutomationId(options, "OpenPreferences");
        var right = Row(4, theme, options);
        var bar = new Grid { ColumnDefinitions = new("Auto,*,Auto"), Margin = new(12, 9) };
        Grid.SetColumn(file, 1);
        Grid.SetColumn(right, 2);
        bar.Children.Add(left);
        bar.Children.Add(file);
        bar.Children.Add(right);
        var group = new StackPanel { Children = { bar } };
        if (_document is not null && _settings.Network == NetworkMode.Ask && !_allowed)
        {
            var action = p.Button("Разрешить", "Разрешить только до закрытия или смены файла",
                () => Update(_settings, true));
            action.Foreground = p.Accent;
            action.FontWeight = FontWeight.SemiBold;
            var hint = p.Label("Сеть для этого файла отключена", 13, p.Muted);
            hint.TextWrapping = TextWrapping.Wrap;
            Grid.SetColumn(action, 1);
            group.Children.Add(new Border
            {
                Padding = new(20, 2), Background = p.Wash,
                Child = new Grid { ColumnDefinitions = new("*,Auto"), Children = { hint, action } }
            });
        }
        return new Border { Child = group, BorderBrush = p.Line, BorderThickness = new(0, 0, 0, 1) };
    }

    internal SettingsWindow ShowPreferences(bool activate = true)
    {
        if (_preferences is { } existing)
        {
            if (activate) existing.Activate();
            return existing;
        }

        var dialog = new SettingsWindow(_settings, _palette, updated => Update(updated))
        {
            ShowActivated = activate,
            Icon = Icon
        };
        if (!activate)
        {
            dialog.Opacity = 0;
            dialog.TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        }
        _preferences = dialog;
        dialog.Closed += (_, _) =>
        {
            _preferences = null;
            if (_save.IsEnabled) Persist();
        };

        // Keep the left part of the document in view while tweaking its typography.
        if (Screens.ScreenFromWindow(this) is { } screen)
        {
            var area = screen.WorkingArea;
            var scale = screen.Scaling;
            var desiredWidth = Math.Min(dialog.Width, Math.Max(dialog.MinWidth, area.Width / scale - 36));
            var desiredHeight = Math.Min(dialog.Height, Math.Max(dialog.MinHeight, area.Height / scale - 74));
            var gap = (int)Math.Round(16 * scale);
            var left = (int)(Position.X + (ClientSize.Width - desiredWidth) * scale) - gap;
            var x = Math.Clamp(left, area.X, Math.Max(area.X, area.Right - (int)(desiredWidth * scale) - gap));
            var y = Math.Clamp(Position.Y + gap, area.Y,
                Math.Max(area.Y, area.Bottom - (int)((desiredHeight + 48) * scale)));
            dialog.WindowStartupLocation = WindowStartupLocation.Manual;
            dialog.Position = new PixelPoint(x, y);
            dialog.Width = desiredWidth;
            dialog.Height = desiredHeight;
        }
        dialog.Show(this);
        return dialog;
    }

    Control Welcome()
    {
        var p = _palette;
        var title = p.Label("MarkRead", 38, p.Title);
        title.FontWeight = FontWeight.SemiBold;
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.Margin = new(0, 15, 0, 6);
        var help = p.Label("Перетащите Markdown-файл в окно\nили выберите его на диске.", 16, p.Muted);
        help.LineHeight = 24;
        help.TextAlignment = TextAlignment.Center;
        help.HorizontalAlignment = HorizontalAlignment.Center;
        var open = p.Button(Row(14, p.Label("Открыть файл", 15, p.OnPrimary),
            p.Label(OperatingSystem.IsMacOS() ? "⌘ O" : "Ctrl+O", 13, p.OnPrimary)),
            "Выбрать Markdown-файл", async () => await PickAsync(), true);
        open.Margin = new(0, 26, 0, 10);
        open.HorizontalAlignment = HorizontalAlignment.Center;
        var demo = p.Button("Посмотреть пример", "Открыть встроенный пример Markdown", () => Replace(Document.Parse(Example)));
        demo.Foreground = p.Accent;
        demo.HorizontalAlignment = HorizontalAlignment.Center;
        return new Grid
        {
            Children =
            {
                new StackPanel
                {
                    Margin = new(20, 35, 20, 64), VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children = { Palette.Mark(76), title, help, open, demo }
                }
            }
        };
    }

    const string Example = """
        # Полевые заметки

        Утром у реки ещё прохладно. На деревянном настиле остались следы дождя, а на другом берегу уже слышна **первая электричка**.

        > Возьмите с собой блокнот. Самые интересные детали замечаешь, когда никуда не спешишь.

        ## Маршрут

        | Участок | Время | Ориентир |
        |:--------|------:|:---------|
        | Станция | 08:15 | Старая водонапорная башня |
        | Тропа вдоль реки | 09:00 | Берёзовая роща |
        | Причал | 10:20 | Лодки у воды |

        ## Что взять с собой

        - [x] Блокнот и карандаш
        - [x] Термос с чаем
        - [ ] Плёночный фотоаппарат

        ## После прогулки

        Записи хранятся в файле `notes.md`. В нём можно использовать *курсив*, ~~зачёркивание~~ и блоки кода.

        ~~~csharp
        var route = new[] { "Станция", "Река", "Причал" };
        Console.WriteLine(string.Join(" → ", route));
        ~~~

        [К началу маршрута](#маршрут) · [О синтаксисе Markdown](https://commonmark.org/)
        """;
}
