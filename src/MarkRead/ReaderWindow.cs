using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using MarkRead.Core;

namespace MarkRead;

internal sealed partial class ReaderWindow : Window
{
    readonly SettingsStore _store;
    readonly RemoteContent _remote;
    readonly WindowMemory _placement;
    readonly Stack<string> _history = new();
    readonly CancellationTokenSource _lifetime = new();
    readonly ContentControl _top = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
    readonly ScrollViewer _scroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    readonly Canvas _overlay = new() { IsHitTestVisible = false };
    readonly Border _toast = new()
    {
        IsHitTestVisible = false, IsVisible = false, CornerRadius = new(8),
        Padding = new(15, 9), Margin = new(14, 14, 14, 26),
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom
    };
    readonly Border _progress = new() { Height = 2, HorizontalAlignment = HorizontalAlignment.Left };
    readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(250) };
    SettingsWindow? _preferences;
    int _layoutVersion;
    bool _applyingTheme;
    ReaderSettings _settings;
    Palette _palette;
    ImageSet? _images;
    MarkupView? _view;
    Document? _document;
    bool _allowed;
    bool _opening;
    int _toastVersion;
    CancellationTokenSource? _read;

    bool Online => _settings.CanFetch(_allowed);
    internal ReaderSettings Settings => _settings;
    internal Document? Current => _document;

    public ReaderWindow(SettingsStore store, RemoteContent remote, string? initialFile)
    {
        _store = store;
        _remote = remote;
        _settings = store.Read();
        _placement = new WindowMemory(this, _settings.Window);
        MinWidth = 440;
        MinHeight = 320;
        Title = "MarkRead";
        using var icon = typeof(App).Assembly.GetManifestResourceStream("MarkRead.MarkRead.ico");
        if (icon is not null) Icon = new WindowIcon(icon);
        RequestedThemeVariant = ThemeVariantFor(_settings.Theme);
        _palette = Palette.For(ActualThemeVariant, _settings.Accent);

        var root = new Grid { RowDefinitions = new("Auto,2,*") };
        Grid.SetRow(_scroll, 2);
        Grid.SetRow(_progress, 1);
        Grid.SetRowSpan(_toast, 3);
        Grid.SetRowSpan(_overlay, 3);
        root.Children.Add(_top);
        root.Children.Add(_progress);
        root.Children.Add(_scroll);
        root.Children.Add(_overlay);
        root.Children.Add(_toast);
        Content = root;

        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        });
        AddHandler(DragDrop.DropEvent, async (_, e) =>
        {
            if (e.DataTransfer.TryGetFiles()?.OfType<IStorageFile>().FirstOrDefault()?.TryGetLocalPath() is { } path)
                await OpenAsync(path);
            e.Handled = true;
        });
        AddHandler(KeyDownEvent, OnKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _scroll.ScrollChanged += (_, e) =>
        {
            if (e.OffsetDelta.Y != 0) HideCard();
            _progress.Width = Math.Max(0, Bounds.Width * Progress);
        };
        SizeChanged += (_, _) => _progress.Width = Math.Max(0, Bounds.Width * Progress);
        ActualThemeVariantChanged += (_, _) =>
        {
            if (!_applyingTheme) Render(Progress);
        };
        _save.Tick += (_, _) => Persist();
        Deactivated += (_, _) => HideCard();
        Closing += (_, _) => Persist();
        Closed += (_, _) =>
        {
            _lifetime.Cancel();
            HideCard();
            _images?.Dispose();
            _remote.Dispose();
            _lifetime.Dispose();
        };
        Opened += async (_, _) =>
        {
            Render();
            if (!string.IsNullOrEmpty(initialFile)) await OpenAsync(initialFile);
        };
    }

    static ThemeVariant ThemeVariantFor(ReaderTheme theme) => theme switch
    {
        ReaderTheme.Light => ThemeVariant.Light,
        ReaderTheme.Dark => ThemeVariant.Dark,
        _ => ThemeVariant.Default
    };

    double Progress => _scroll.Extent.Height > _scroll.Viewport.Height
        ? Math.Clamp(_scroll.Offset.Y / (_scroll.Extent.Height - _scroll.Viewport.Height), 0, 1) : 0;

    void Render(double progress = 0, string? anchor = null)
    {
        _layoutVersion++;
        HideCard();
        _palette = Palette.For(ActualThemeVariant, _settings.Accent);
        Background = _palette.Paper;
        if (Content is Grid root) root.Background = _palette.Paper;
        Foreground = _palette.Ink;
        _progress.Background = _palette.Accent;
        _top.Content = Toolbar();
        if (_document is null)
        {
            _scroll.Content = Welcome();
            return;
        }

        _images ??= new ImageSet(_document, _remote, Online);
        _view = new MarkupView(this, _palette, _settings, _images);
        _scroll.Content = _view.Render(_document);
        _scroll.ScrollToHome();
        RestoreScroll(progress, anchor);
    }

    void RestoreScroll(double progress, string? anchor = null)
    {
        int version = ++_layoutVersion;
        if (progress == 0 && string.IsNullOrEmpty(anchor)) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (version != _layoutVersion) return;
            if (!string.IsNullOrWhiteSpace(anchor)) Jump(anchor);
            else _scroll.Offset = new(0, progress * Math.Max(0, _scroll.Extent.Height - _scroll.Viewport.Height));
        }, DispatcherPriority.Loaded);
    }

    async Task PickAsync()
    {
        if (_opening) return;
        _opening = true;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Открыть Markdown", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("Markdown") { Patterns = Document.Extensions.Select(e => "*" + e).ToArray() }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) await OpenAsync(path);
        }
        catch (Exception) { Notify("Не удалось открыть окно выбора файла"); }
        finally { _opening = false; }
    }

    internal async Task OpenAsync(string path, bool remember = false, string? anchor = null, bool goingBack = false)
    {
        _read?.Cancel();
        var request = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _read = request;
        try
        {
            var doc = await Task.Run(() => Document.ReadAsync(path, request.Token), request.Token);
            if (request.IsCancellationRequested) return;
            if (remember && _document?.FilePath is { } previous) _history.Push(previous);
            if (!remember && !goingBack && path != _document?.FilePath) _history.Clear();
            Replace(doc, anchor);
        }
        catch (OperationCanceledException) { }
        catch (InvalidDataException ex) { Notify(ex.Message); }
        catch (Exception) { Notify("Не удалось прочитать файл. Проверьте путь и доступ."); }
        finally
        {
            if (_read == request) _read = null;
            request.Dispose();
        }
    }

    void Replace(Document doc, string? anchor = null)
    {
        _allowed = false;
        _cards.Clear();
        _images?.Dispose();
        _images = null;
        _document = doc;
        Title = (Path.GetFileName(doc.FilePath) ?? "Пример") + " · MarkRead";
        Render(anchor: anchor);
    }

    internal void Update(ReaderSettings next, bool allow = false)
    {
        var before = Online;
        var progress = Progress;
        var previous = _settings;
        next = next.Normalize() with { Window = previous.Window };
        if (previous.Network != next.Network) _allowed = false;
        if (allow && next.Network == NetworkMode.Ask) _allowed = true;
        if (before == next.CanFetch(_allowed) && previous == next) return;
        _settings = next;
        bool reload = before != Online;
        if (reload)
        {
            _images?.Dispose();
            _images = null;
            _cards.Clear();
        }

        bool themeChanged = previous.Theme != next.Theme;
        if (themeChanged)
        {
            _applyingTheme = true;
            try { RequestedThemeVariant = ThemeVariantFor(next.Theme); }
            finally { _applyingTheme = false; }
        }

        if (themeChanged || previous.Accent != next.Accent || reload || _view is null)
            Render(progress);
        else
        {
            HideCard();
            if (previous.Network != next.Network) _top.Content = Toolbar();
            _view.ApplyAppearance(next);
            RestoreScroll(progress);
        }
        _preferences?.Refresh(next);
        _save.Stop();
        _save.Start();
    }

    void Persist()
    {
        _save.Stop();
        _settings = _settings with { Window = _placement.Capture() };
        if (!_store.Save(_settings)) Notify("Не удалось сохранить настройки");
    }

    void Font(int delta) => Update(_settings with
    {
        FontSize = delta == 0 ? ReaderSettings.DefaultFontSize : _settings.FontSize + delta
    });

    void SwitchTheme() => Update(_settings with
    {
        Theme = ActualThemeVariant == ThemeVariant.Dark ? ReaderTheme.Light : ReaderTheme.Dark
    });

    void Jump(string anchor)
    {
        if (anchor.Length == 0) _scroll.ScrollToHome();
        else if (_view?.Heading(anchor) is { } heading && heading.TranslatePoint(default, _scroll) is { } point)
            _scroll.Offset = new(0, Math.Max(0, _scroll.Offset.Y + point.Y - 20));
        else Notify("Заголовок не найден");
    }

    async void OnKey(object? sender, KeyEventArgs e)
    {
        bool ctrl = (e.KeyModifiers & (OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control)) != 0;
        switch (e.Key)
        {
            case Key.O when ctrl: await PickAsync(); break;
            case Key.OemComma when ctrl: ShowPreferences(ShowActivated); break;
            case Key.Add or Key.OemPlus when ctrl: Font(1); break;
            case Key.Subtract or Key.OemMinus when ctrl: Font(-1); break;
            case Key.D0 or Key.NumPad0 when ctrl: Font(0); break;
            case Key.F5 when _document?.FilePath is { } path: await OpenAsync(path); break;
            case Key.Left when e.KeyModifiers == KeyModifiers.Alt && _history.Count > 0:
                await BackAsync(); break;
            case Key.Home: _scroll.ScrollToHome(); break;
            case Key.End: _scroll.ScrollToEnd(); break;
            case Key.PageDown: _scroll.PageDown(); break;
            case Key.PageUp: _scroll.PageUp(); break;
            case Key.Escape: HideCard(); _toast.IsVisible = false; break;
            default: return;
        }
        e.Handled = true;
    }

    async Task BackAsync()
    {
        if (_history.TryPop(out var previous)) await OpenAsync(previous, goingBack: true);
    }

    internal async void Notify(string message)
    {
        var label = _palette.Label(message, 14, _palette.Paper);
        label.TextWrapping = TextWrapping.Wrap;
        _toast.Background = _palette.Ink;
        _toast.Child = label;
        _toast.IsVisible = true;
        var version = ++_toastVersion;
        await Task.Delay(3500);
        if (_toastVersion == version) _toast.IsVisible = false;
    }
}
