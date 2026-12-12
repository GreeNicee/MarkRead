using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using MarkRead.Core;

namespace MarkRead;

internal sealed class SettingsWindow : Window
{
    readonly Action<ReaderSettings> _changed;
    readonly ComboBox _width = Choices("WidthMode", "Ширина документа",
        "Удобная для чтения", "Широкая · 80%", "По ширине окна", "Свой процент · 30–100%");
    readonly ComboBox _theme = Choices("Theme", "Тема", "Как в системе", "Светлая", "Тёмная");
    readonly ComboBox _accent = Choices("Accent", "Цвет акцента",
        "Бирюзовый", "Синий", "Сливовый", "Янтарный", "Розовый");
    readonly Border _accentSample = Named(new Border
    {
        Width = 25, Height = 25, CornerRadius = new(6), VerticalAlignment = VerticalAlignment.Center
    }, "AccentSample", "Образец акцента");
    readonly CheckBox _codeLineNumbers = Named(new CheckBox { Content = "Номера строк в блоках кода" },
        "CodeLineNumbers", "Номера строк в блоках кода");
    readonly Action _applyPalette;
    readonly ComboBox _network = Choices("Network", "Сетевые изображения и карточки",
        "Загружать автоматически", "Спрашивать для каждого файла", "Никогда · офлайн");
    readonly Slider _percent = Range("CustomWidthPercent", "Ширина документа, процент", 30, 100);
    readonly Slider _size = Range("FontSize", "Размер текста", 14, 32);
    readonly Slider _line = Range("LineHeightPercent", "Межстрочный интервал, процент", 120, 200, 5);
    readonly CheckBox _wrap = Named(new CheckBox { Content = "Переносить длинные строки кода" },
        "WrapCode", "Переносить длинные строки кода");
    readonly TextBlock _percentValue = new(), _sizeValue = new(), _lineValue = new();
    readonly Control _custom;
    ReaderSettings _current;
    bool _refreshing;

    internal SettingsWindow(ReaderSettings initial, Palette palette, Action<ReaderSettings> changed)
    {
        _changed = changed;
        _current = initial;
        Title = "Настройки · MarkRead";
        Width = 480;
        Height = 670;
        MinWidth = 330;
        MinHeight = 225;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        TextBlock Text(string text, double font, bool bold = false, double top = 0) => new()
        {
            Text = text, FontSize = font, TextWrapping = TextWrapping.Wrap, Margin = new(0, top, 0, 0),
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal
        };
        var intro = Text("Настройки", 25, true);
        var help = Text("Изменения сразу видны в документе и сохраняются автоматически.", 13);
        help.Opacity = .75;
        var header = new StackPanel { Margin = new(22, 16, 22, 12), Spacing = 3, Children = { intro, help } };
        _custom = SliderRow("Ширина", _percent, _percentValue);
        var widthHint = Text("Широкий режим занимает 80% доступного места. «По ширине окна» занимает всё место, кроме полей. В узком окне колонка не сожмётся до нескольких слов.", 13);
        widthHint.Opacity = .75;
        var networkHint = Text("Картинки загружаются при открытии, карточки ссылок только при наведении. Сайты видят ваш IP и запрошенный адрес.", 13);
        networkHint.Opacity = .75;
        var resetAccent = Named(new Button { Content = "Сбросить цвет" }, "ResetAccent", "Сбросить цвет");
        resetAccent.Click += (_, _) => Edit(_current with { Accent = ReaderAccent.Teal });
        Grid.SetColumn(_accentSample, 0);
        Grid.SetColumn(_accent, 1);
        Grid.SetColumn(resetAccent, 2);
        var accentRow = new Grid
        {
            ColumnDefinitions = new("Auto,*,Auto"), ColumnSpacing = 9,
            Children = { _accentSample, _accent, resetAccent }
        };
        var form = new StackPanel
        {
            Spacing = 8, Margin = new(22, 1, 22, 19), Children =
            {
                Text("Ширина документа", 15, true), _width, widthHint, _custom,
                Text("Оформление", 15, true, 9), _theme, Text("Цвет акцента", 14), accentRow, SliderRow("Размер текста", _size, _sizeValue),
                SliderRow("Межстрочный интервал", _line, _lineValue), _wrap, _codeLineNumbers,
                Text("Сетевые изображения и карточки", 15, true, 9), _network, networkHint
            }
        };
        if (OperatingSystem.IsWindows())
        {
            var integration = Text("Интеграция с Windows", 15, true, 9);
            var status = Named(Text("", 13), "WindowsIntegrationStatus", "Статус регистрации MarkRead");
            var explanation = Text("Выбор по умолчанию подтверждается в настройках Windows. Если переносите эту папку, сначала уберите эту копию из списка.", 13);
            explanation.Opacity = .75;
            var executable = Environment.ProcessPath;
            var register = Named(new Button { Content = "Добавить в «Открыть с помощью»" },
                "RegisterOpenWith", "Добавить в «Открыть с помощью»");
            var defaults = Named(new Button { Content = Text("Сделать приложением по умолчанию для .md", 14) },
                "OpenDefaultAppsSettings", "Сделать приложением по умолчанию для .md");

            void RefreshIntegration(string? error = null)
            {
                register.IsEnabled = defaults.IsEnabled = false;
                if (executable is null || !Program.IsAppExecutable(executable))
                {
                    status.Text = "Для регистрации запустите MarkRead.exe.";
                    return;
                }
                try
                {
                    var registration = WindowsMarkdownIntegration.GetStatus(executable);
                    var own = registration == MarkdownRegistration.ThisInstallation;
                    register.IsEnabled = defaults.IsEnabled = registration != MarkdownRegistration.AnotherInstallation;
                    string button = own ? "Убрать из «Открыть с помощью»" : "Добавить в «Открыть с помощью»";
                    register.Content = Text(button, 14);
                    AutomationProperties.SetName(register, button);
                    status.Text = error ?? (registration switch
                    {
                        MarkdownRegistration.ThisInstallation => "Эта копия MarkRead добавлена в «Открыть с помощью».",
                        MarkdownRegistration.AnotherInstallation => "Зарегистрирована другая копия MarkRead. Её настройки не изменены.",
                        _ => "MarkRead ещё не добавлен в «Открыть с помощью»."
                    });
                }
                catch (Exception)
                {
                    status.Text = error ?? "Не удалось прочитать статус регистрации в Windows.";
                }
            }

            register.Click += (_, _) =>
            {
                if (!OperatingSystem.IsWindows() || executable is null) return;
                try
                {
                    if (WindowsMarkdownIntegration.GetStatus(executable) == MarkdownRegistration.ThisInstallation)
                        RefreshIntegration(WindowsMarkdownIntegration.UnregisterOpenWith(executable)
                            ? null : "Не удалось убрать эту копию из списка.");
                    else
                        RefreshIntegration(WindowsMarkdownIntegration.RegisterOpenWith(executable) ? null :
                            "Не удалось добавить: зарегистрирована другая копия MarkRead.");
                }
                catch (Exception) { RefreshIntegration("Не удалось добавить MarkRead. Проверьте права доступа Windows."); }
            };
            defaults.Click += (_, _) =>
            {
                if (!OperatingSystem.IsWindows() || executable is null) return;
                try
                {
                    if (!WindowsMarkdownIntegration.RegisterOpenWith(executable))
                    {
                        RefreshIntegration("Зарегистрирована другая копия MarkRead.");
                        return;
                    }

                    RefreshIntegration(WindowsMarkdownIntegration.OpenDefaultAppsSettings()
                        ? "Выберите MarkRead для .md в настройках Windows." : "Не удалось открыть настройки Windows.");
                }
                catch (Exception) { RefreshIntegration("Не удалось открыть настройки Windows."); }
            };
            foreach (var control in new Control[] { integration, status, register, defaults, explanation })
                form.Children.Add(control);
            Activated += (_, _) => RefreshIntegration();
            RefreshIntegration();
        }
        var done = Named(palette.Button("Готово", "Закрыть настройки", Close, primary: true),
            "SettingsDone", "Закрыть настройки");
        done.HorizontalAlignment = HorizontalAlignment.Right;
        var footer = new Border
        {
            Padding = new(22, 10, 22, 13), BorderThickness = new(0, 1, 0, 0), Child = done
        };
        var scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = form
        };
        Grid.SetRow(scroll, 1);
        Grid.SetRow(footer, 2);
        var root = new Grid { RowDefinitions = new("Auto,*,Auto"), Children = { header, scroll, footer } };
        Content = root;

        void ApplyPalette(Palette current)
        {
            Background = root.Background = current.Paper;
            Foreground = current.Ink;
            foreach (var hint in new[] { help, widthHint, networkHint }) hint.Foreground = current.Muted;
            intro.Foreground = current.Title;
            footer.BorderBrush = current.Line;
            _accentSample.Background = current.Accent;
            resetAccent.Foreground = current.Accent;
            current.ColorPrimary(done);
        }
        _applyPalette = () => ApplyPalette(Palette.For(ActualThemeVariant, _current.Accent));
        ActualThemeVariantChanged += (_, _) => _applyPalette();
        ApplyPalette(palette);

        _width.SelectionChanged += (_, _) => { if (_width.SelectedIndex >= 0) Edit(_current with { WidthMode = (ReaderWidth)_width.SelectedIndex }); };
        _theme.SelectionChanged += (_, _) => { if (_theme.SelectedIndex >= 0) Edit(_current with { Theme = (ReaderTheme)_theme.SelectedIndex }); };
        _accent.SelectionChanged += (_, _) => { if (_accent.SelectedIndex >= 0) Edit(_current with { Accent = (ReaderAccent)_accent.SelectedIndex }); };
        _codeLineNumbers.IsCheckedChanged += (_, _) => Edit(_current with { CodeLineNumbers = _codeLineNumbers.IsChecked == true });
        _network.SelectionChanged += (_, _) => { if (_network.SelectedIndex >= 0) Edit(_current with { Network = (NetworkMode)_network.SelectedIndex }); };
        _percent.ValueChanged += (_, _) => Edit(_current with { CustomWidthPercent = (int)Math.Round(_percent.Value) });
        _size.ValueChanged += (_, _) => Edit(_current with { FontSize = (int)Math.Round(_size.Value) });
        _line.ValueChanged += (_, _) => Edit(_current with { LineHeightPercent = (int)Math.Round(_line.Value) });
        _wrap.IsCheckedChanged += (_, _) => Edit(_current with { WrapCode = _wrap.IsChecked == true });
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        Refresh(initial);
    }

    internal void Refresh(ReaderSettings current)
    {
        _refreshing = true;
        try
        {
            _current = current;
            RequestedThemeVariant = current.Theme switch
            {
                ReaderTheme.Light => ThemeVariant.Light, ReaderTheme.Dark => ThemeVariant.Dark, _ => ThemeVariant.Default
            };
            _width.SelectedIndex = (int)current.WidthMode;
            _theme.SelectedIndex = (int)current.Theme;
            _network.SelectedIndex = (int)current.Network;
            _custom.IsVisible = current.WidthMode == ReaderWidth.Custom;
            _percent.Value = current.CustomWidthPercent;
            _percentValue.Text = $"{current.CustomWidthPercent}%";
            _size.Value = current.FontSize;
            _sizeValue.Text = current.FontSize.ToString();
            _line.Value = current.LineHeightPercent;
            _lineValue.Text = $"{current.LineHeightPercent}%";
            _wrap.IsChecked = current.WrapCode;
            _accent.SelectedIndex = (int)current.Accent;
            _codeLineNumbers.IsChecked = current.CodeLineNumbers;
            _applyPalette();
        }
        finally { _refreshing = false; }
    }

    void Edit(ReaderSettings value)
    {
        if (_refreshing || value == _current) return;
        Refresh(value);
        _changed(value);
    }

    static T Named<T>(T control, string id, string name) where T : Control
    {
        control.Name = id;
        AutomationProperties.SetAutomationId(control, id);
        AutomationProperties.SetName(control, name);
        return control;
    }

    static ComboBox Choices(string id, string name, params string[] labels) => Named(
        new ComboBox { ItemsSource = labels, HorizontalAlignment = HorizontalAlignment.Stretch }, id, name);

    static Slider Range(string id, string name, int min, int max, int step = 1) => Named(new Slider
    {
        Minimum = min, Maximum = max, TickFrequency = step, SmallChange = step,
        LargeChange = step * 2, IsSnapToTickEnabled = true, HorizontalAlignment = HorizontalAlignment.Stretch
    }, id, name);

    static Grid SliderRow(string text, Slider slider, TextBlock value)
    {
        Grid.SetColumn(slider, 1);
        Grid.SetColumn(value, 2);
        value.VerticalAlignment = VerticalAlignment.Center;
        value.TextAlignment = TextAlignment.Right;
        return new Grid
        {
            ColumnDefinitions = new("142,*,42"), ColumnSpacing = 10,
            Children =
            {
                new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap },
                slider, value
            }
        };
    }
}
