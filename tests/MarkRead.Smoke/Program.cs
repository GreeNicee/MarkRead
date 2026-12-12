using System.Net;
using System.Net.Http.Headers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MarkRead;
using MarkRead.Core;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args) =>
        AppBuilder.Configure<Smoke>().UsePlatformDetect()
            .StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
}

// Native window, not a headless backend. Only renders the reader's own content; no desktop capture.
internal sealed class Smoke : Application
{
    readonly string _out = Path.GetFullPath(Path.Combine("artifacts", "smoke"));
    readonly string _run = Path.GetFullPath(Path.Combine("artifacts", "smoke", Guid.NewGuid().ToString("N")));
    SettingsStore _settings = null!;
    string _file = null!;
    byte[] _image = [];
    int _images, _pages;

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        Dispatcher.UIThread.Post(Run);
    }

    async void Run()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;
        try
        {
            Directory.CreateDirectory(_run);
            ContrastProbe.Check(Require);
            if (OperatingSystem.IsWindows()) IntegrationProbe.Check(_run, Require);
            _settings = new(Path.Combine(_run, "settings.json"));
            _settings.Save(new ReaderSettings(Theme: ReaderTheme.Light));
            _file = Path.Combine(_run, "Чтение.md");
            await File.WriteAllTextAsync(_file, """
                # Станция у моря

                Мы вышли из поезда на рассвете. На платформе остались только **следы дождя**, а в окнах вокзала уже отражалось *солнце*.

                > Линия горизонта меняет цвет раньше, чем небо.

                ## В пути

                | День | Станция | Время |
                |:-----|:--------|------:|
                | Пн | Южная | 07:10 |
                | Вт | Берег | 08:15 |

                На полях: [Записки о побережье](https://travel.example.org/notes) и `route.md`.

                ![Локальный значок](mark.png)

                ![Сетевой значок](https://travel.example.org/mark.png)

                - [x] Сверить расписание
                - [ ] Позвонить на станцию

                ~~~csharp
                var stations = new[] { "Южная", "Берег" };
                ~~~
                """);

            var first = Open(null);
            await Task.Delay(350);
            Snapshot(first, "welcome");
            RenderIcon();
            var displays = first.Screens.All;
            Console.WriteLine($"Native screens: {displays.Count}, OS: {Environment.OSVersion.Version}");
            foreach (var s in displays)
                Console.WriteLine($"screen primary={s.IsPrimary}, work={s.WorkingArea}, scale={s.Scaling}");
            var extra = displays.FirstOrDefault(d => !d.IsPrimary);
            var target = extra ?? first.Screens.Primary!;
            first.Position = new PixelPoint(target.WorkingArea.X + 32, target.WorkingArea.Y + 40);
            await Task.Delay(320);
            first.Width = Math.Min(805, target.WorkingArea.Width / target.Scaling - 110);
            first.Height = Math.Min(738, target.WorkingArea.Height / target.Scaling - 120);
            first.Position = new PixelPoint(target.WorkingArea.X + 32, target.WorkingArea.Y + 40);
            await Task.Delay(350);
            var pos = first.Position;
            var size = first.ClientSize;
            Require(first.Screens.ScreenFromWindow(first) == target, "move to target display");
            Require(!first.IsActive, "does not steal focus");
            Console.WriteLine($"First: {pos} / {size}");
            first.Close();

            var mark = Palette.Mark(76);
            mark.Measure(new Size(76, 76)); mark.Arrange(new Rect(0, 0, 76, 76));
            using (var picture = new RenderTargetBitmap(new PixelSize(76, 76)))
            {
                picture.Render(mark);
                using var buffer = new MemoryStream();
                picture.Save(buffer, PngBitmapEncoderOptions.Default);
                _image = buffer.ToArray();
                await File.WriteAllBytesAsync(Path.Combine(_run, "mark.png"), _image);
            }

            var win = Open(_file);
            await WaitFor(() => win.Current is not null && Images(win) == 2, "opened document and two decoded images");
            await Task.Delay(300);
            Console.WriteLine($"Reopened: {win.Position} / {win.ClientSize}");
            Require(win.Screens.ScreenFromWindow(win) == target, "reopen same display");
            Require(Math.Abs(win.Position.X - pos.X) <= 8 && Math.Abs(win.Position.Y - pos.Y) <= 8, "position restored");
            Require(Math.Abs(win.ClientSize.Width - size.Width) <= 2 && Math.Abs(win.ClientSize.Height - size.Height) <= 2,
                "client size restored");
            Require(_images == 1 && _pages == 0, "automatic image, no link prefetch");
            if (extra == null) Console.WriteLine("SKIP secondary display: none connected");
            win.Position = new(70, 70);
            await Task.Delay(320);
            win.Width = 925; win.Height = 905;
            await Task.Delay(300);
            Snapshot(win, "reading");

            var link = new Destination("https://travel.example.org/notes", "Записки о побережье");
            var linkText = win.GetVisualDescendants().OfType<SelectableTextBlock>()
                .First(t => t.Inlines?.Text?.Contains("Записки о побережье") == true);
            var position = linkText.TextLayout.HitTestTextPosition(13).Center;
            var point = linkText.TranslatePoint(position, win)!.Value;
            var pointer = new Pointer(42, PointerType.Mouse, true);
            void Hover() => linkText.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent,
                linkText, pointer, win, point, 1, new PointerPointProperties(), KeyModifiers.None));
            Hover(); win.HideCard();
            await Task.Delay(550);
            Require(_pages == 0, "fast hover canceled");
            Hover();
            await WaitFor(() => _pages == 1, "delayed hover");
            await Task.Delay(150);
            Snapshot(win, "hover");
            win.HideCard();
            win.Update(win.Settings with { Theme = ReaderTheme.Dark });
            await Task.Delay(200);
            Snapshot(win, "dark");
            var scroll = win.GetVisualDescendants().OfType<ScrollViewer>().First();
            scroll.ScrollToEnd();
            await Task.Delay(200);
            Snapshot(win, "lower");

            win.Update(win.Settings with { Network = NetworkMode.Offline });
            await WaitFor(() => Images(win) == 1, "offline still shows local image");
            win.Hover(link, new Point(230, 475));
            await Task.Delay(550);
            Require(_images == 1 && _pages == 1, "offline no new fetches");
            win.Update(win.Settings with { Network = NetworkMode.Ask });
            await WaitFor(() => Images(win) == 1, "ask first");
            await Task.Delay(260);
            Snapshot(win, "permission");
            win.Update(win.Settings, allow: true);
            await WaitFor(() => Images(win) == 2, "per-file approval");
            await win.OpenAsync(_file);
            await WaitFor(() => Images(win) == 1, "reopen drops permission");
            Require(_images == 2 && _pages == 1, "no automatic fetch after reopen in ask mode");

            win.WindowState = WindowState.Maximized;
            await Task.Delay(350);
            win.Close();
            var again = Open(_file);
            await Task.Delay(450);
            Require(again.WindowState == WindowState.Maximized, "maximized state restored");
            Require(again.Settings.Theme == ReaderTheme.Dark && again.Settings.Network == NetworkMode.Ask,
                "preferences persisted");
            again.Close();
            await CheckReaderStyle();
            await CheckReaderLayout();
            Console.WriteLine("All native checks passed.");
            desktop.Shutdown(0);
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); desktop.Shutdown(1); }
    }

    ReaderWindow Open(string? file)
    {
        var win = new ReaderWindow(_settings, new RemoteContent(new Fixture(this)), file)
        {
            ShowInTaskbar = false, ShowActivated = false, Opacity = 0,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent]
        };
        win.Show();
        return win;
    }

    async Task CheckReaderStyle()
    {
        var path = Path.Combine(_run, "style-notes.md");
        await File.WriteAllTextAsync(path, """
            # Field notes

            An ordinary paragraph and a [reading link](#details).

            ## Details

            > A short quotation from the day's notebook.

            ### Timing

            #### Equipment

            ##### Notebook

            ###### Final check

            | Item | Count | Status |
            |:-----|------:|:-------|
            | Notes | 2 | Ready |
            | Map | 1 | Packed |

            ~~~text
            first
            second
            ~~~
            """);

        Require(_settings.Save(new ReaderSettings(Theme: ReaderTheme.Light, Network: NetworkMode.Offline)),
            "save a clean isolated style profile");
        var win = Open(null);
        await Task.Delay(230);
        var tealButton = PrimaryButtonColor(win);
        win.WindowState = WindowState.Maximized;
        await Task.Delay(300);
        var prefs = win.ShowPreferences(activate: false);
        var modes = Named<ComboBox>(prefs, "WidthMode");
        await win.OpenAsync(path);
        await Task.Delay(220);
        var tealLink = LinkColor(win);
        AssertCompactTable(win, "comfortable");
        Require(HeadingSizes(win).SequenceEqual(HeadingSizes(win).OrderDescending()),
            "six rendered heading sizes do not grow down the hierarchy");
        Require(!win.GetVisualDescendants().OfType<CodeGutter>().Any(x => x.IsVisible),
            "source line numbers are off by default");

        Named<ComboBox>(prefs, "Accent").SelectedIndex = (int)ReaderAccent.Plum;
        Named<CheckBox>(prefs, "CodeLineNumbers").IsChecked = true;
        modes.SelectedIndex = (int)ReaderWidth.Full;
        await Task.Delay(230);
        var plumLink = LinkColor(win);
        AssertCompactTable(win, "full");
        Require(plumLink != tealLink, "plum changes the actual light theme link color");
        Require(Numbers(win).SequenceEqual(["1", "2"]), "code shows two source line numbers");
        Snapshot(win, "accent-plum-light");
        Snapshot(prefs, "accent-settings-light");
        prefs.Close();
        win.Close();

        win = Open(null);
        await Task.Delay(230);
        Require(PrimaryButtonColor(win) != tealButton, "plum changes the actual light theme primary button");
        await win.OpenAsync(path);
        await Task.Delay(220);
        Require(win.Settings.Accent == ReaderAccent.Plum && win.Settings.WidthMode == ReaderWidth.Full
            && LinkColor(win) == plumLink && Numbers(win).Length == 2, "first reopen restores accent, width and numbers");

        prefs = win.ShowPreferences(activate: false);
        Named<ComboBox>(prefs, "Theme").SelectedIndex = (int)ReaderTheme.Dark;
        await Task.Delay(220);
        var darkPlumLink = LinkColor(win);
        Snapshot(win, "accent-plum-dark");
        prefs.Close();
        win.Close();

        win = Open(null);
        await Task.Delay(230);
        Require(win.Settings.Accent == ReaderAccent.Plum && win.Settings.Theme == ReaderTheme.Dark
            && win.Settings.CodeLineNumbers, "second reopen restores accent, theme and numbers");
        var darkPlumButton = PrimaryButtonColor(win);
        prefs = win.ShowPreferences(activate: false);
        Named<Button>(prefs, "ResetAccent").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(230);
        Require(win.Settings.Accent == ReaderAccent.Teal && PrimaryButtonColor(win) != darkPlumButton,
            "reset restores default button accent in dark theme");
        await win.OpenAsync(path);
        await Task.Delay(220);
        Require(LinkColor(win) != darkPlumLink && win.Settings.Theme == ReaderTheme.Dark
            && win.Settings.WidthMode == ReaderWidth.Full && Numbers(win).Length == 2,
            "reset changes actual dark link color and preserves other preferences");
        prefs.Close();
        win.Close();
        var last = Open(path);
        await WaitFor(() => last.Current is not null, "reopen after accent reset");
        Require(last.Settings.Accent == ReaderAccent.Teal, "reset persists across reopen");
        last.Close();
    }

    static void AssertCompactTable(ReaderWindow window, string mode)
    {
        var table = Named<ScrollViewer>(window, "MarkdownTable");
        var columnWidth = Named<StackPanel>(window, "ReaderColumn").Bounds.Width;
        var grid = table.GetVisualDescendants().OfType<Grid>()
            .First(g => g.ColumnDefinitions.Count == 3 && g.RowDefinitions.Count == 3);
        Require(Math.Abs(table.Bounds.Width - columnWidth) <= 3 && Math.Abs(grid.Bounds.Width - columnWidth) <= 5
            && table.Extent.Width <= table.Viewport.Width + 2, $"three-column table fills the column without scrolling ({mode})");
    }

    static double[] HeadingSizes(ReaderWindow window)
    {
        var names = new[] { "Field notes", "Details", "Timing", "Equipment", "Notebook", "Final check" };
        var body = Named<StackPanel>(window, "ReaderColumn").GetVisualDescendants().OfType<SelectableTextBlock>().ToArray();
        return names.Select(name => body.Single(t => t.Inlines?.Text == name || t.Text == name).FontSize).ToArray();
    }

    static string[] Numbers(ReaderWindow window) =>
        Named<CodeGutter>(window, "CodeLineNumbers").Marks().Select(mark => mark.Number.ToString()).ToArray();

    static Avalonia.Media.Color LinkColor(ReaderWindow win) =>
        ((Avalonia.Media.ISolidColorBrush)win.GetVisualDescendants().OfType<SelectableTextBlock>()
            .Where(t => t.Inlines is not null).SelectMany(t => t.Inlines!)
            .OfType<Avalonia.Controls.Documents.Run>().Single(t => t.Text == "reading link").Foreground!).Color;

    static Avalonia.Media.Color PrimaryButtonColor(ReaderWindow win) =>
        ((Avalonia.Media.ISolidColorBrush)win.GetVisualDescendants().OfType<Button>()
            .Single(t => Avalonia.Automation.AutomationProperties.GetName(t) == "Выбрать Markdown-файл").Background!).Color;

    async Task CheckReaderLayout()
    {
        var path = Path.Combine(_run, "wide.md");
        var prose = string.Concat(Enumerable.Repeat("Long paragraphs should wrap inside the reader column. ", 32));
        var code = new string('x', 400) + "\nshort second line\nshort third line";
        var headers = string.Join(" | ", Enumerable.Range(1, 36).Select(i => "Column " + i));
        var rule = string.Join(" | ", Enumerable.Repeat("---", 36));
        await File.WriteAllTextAsync(path, $"# Display test\n\n{prose}\n\n| {headers} |\n| {rule} |\n| {headers} |\n\n~~~text\n{code}\n~~~\n\n![Fixture](mark.png)");

        Require(_settings.Save(new ReaderSettings(Theme: ReaderTheme.Light, Network: NetworkMode.Offline)),
            "save a clean isolated display profile");
        var win = Open(path);
        await WaitFor(() => win.Current is not null && Images(win) == 1, "opened display test");
        var primary = win.Screens.Primary!;
        win.Position = new PixelPoint(primary.WorkingArea.X + 32, primary.WorkingArea.Y + 32);
        win.WindowState = WindowState.Maximized;
        await Task.Delay(400);
        var baseline = Measure(win, "comfortable / previous default");
        if (primary.WorkingArea.Width >= 3300)
            Require(baseline.View * win.RenderScaling >= 3300, "native ultrawide viewport");
        else
            Console.WriteLine("SKIP native ultrawide: primary below 3300 physical pixels");
        Require(Math.Abs(baseline.Width - Math.Min(742, baseline.View)) <= 16, "comfortable uses the previous reading width");

        Named<Button>(win, "OpenPreferences").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var prefs = win.OwnedWindows.OfType<SettingsWindow>().Single();
        Named<Button>(win, "OpenPreferences").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(win.OwnedWindows.OfType<SettingsWindow>().Single() == prefs, "one settings window per reader");
        await Task.Delay(260);
        Require(prefs != (Window)win && prefs.Owner == win && prefs.IsVisible && !prefs.IsActive,
            "a separate owner-linked preferences window without focus stealing");
        Snapshot(prefs, "settings");
        var modes = Named<ComboBox>(prefs, "WidthMode");
        modes.SelectedIndex = (int)ReaderWidth.Wide;
        await Task.Delay(220);
        var wide = Measure(win, "wide");
        if (baseline.View >= 1350)
            Require(wide.Width / wide.View >= .75 && wide.Width / wide.View < .85, "wide uses about 80% without the old cap");

        modes.SelectedIndex = (int)ReaderWidth.Full;
        await Task.Delay(220);
        var full = Measure(win, "full");
        Require(full.Width / full.View > .9 && full.Width < full.View, "full leaves small gutters and no hidden cap");
        Snapshot(win, "ultrawide");

        modes.SelectedIndex = (int)ReaderWidth.Custom;
        Named<Slider>(prefs, "CustomWidthPercent").Value = 65;
        await Task.Delay(220);
        var custom = Measure(win, "custom 65%");
        if (baseline.View >= 1350)
            Require(Math.Abs(custom.Width / custom.View - .65) < .05, "custom width reacts immediately");

        double paragraphSize() => Paragraph(win).FontSize;
        double beforeFont = paragraphSize();
        Named<Slider>(prefs, "FontSize").Value = 23;
        Named<Slider>(prefs, "LineHeightPercent").Value = 180;
        await Task.Delay(230);
        Require(beforeFont < paragraphSize() && paragraphSize() == 23
            && Math.Abs(Paragraph(win).LineHeight / paragraphSize() - 1.8) < .01,
            "font zoom and line height update the rendered paragraph");
        win.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.Add,
            KeyModifiers = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control
        });
        await Task.Delay(180);
        Require(paragraphSize() == 24 && Named<Slider>(prefs, "FontSize").Value == 24,
            "keyboard zoom updates the document and its separate settings window");
        Named<Slider>(prefs, "FontSize").Value = 23;
        Named<ComboBox>(prefs, "Theme").SelectedIndex = (int)ReaderTheme.Dark;
        Named<ComboBox>(prefs, "Network").SelectedIndex = (int)NetworkMode.Ask;
        await Task.Delay(180);
        Require(win.Settings.Theme == ReaderTheme.Dark && win.Settings.Network == NetworkMode.Ask
            && win.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark, "theme and network controls are live");
        Named<ComboBox>(prefs, "Network").SelectedIndex = (int)NetworkMode.Offline;
        Named<CheckBox>(prefs, "CodeLineNumbers").IsChecked = true;
        var wrap = Named<CheckBox>(prefs, "WrapCode");
        var unwrapped = Code(win).Bounds.Height;
        wrap.IsChecked = true;
        await Task.Delay(240);
        Require(win.Settings.WrapCode && Code(win).Bounds.Height > unwrapped,
            "wrapping long code changes the inner code layout");
        Require(ReaderScroll(win).Extent.Width <= ReaderScroll(win).Viewport.Width + 1,
            "wide tables and long lines do not widen the reading viewport");

        Require(Numbers(win).SequenceEqual(["1", "2", "3"]), "wrapping does not create source line numbers");
        Require(Named<ScrollViewer>(win, "MarkdownTable").Extent.Width > Named<ScrollViewer>(win, "MarkdownTable").Viewport.Width + 20,
            "large table retains internal horizontal scrolling");
        prefs.Close();
        win.Close();
        var reopened = Open(path);
        await WaitFor(() => reopened.Current is not null && Images(reopened) == 1, "reopened isolated display profile");
        await Task.Delay(300);
        var restored = Measure(reopened, "custom after restart");
        Require(Math.Abs(restored.Width - custom.Width) <= 3 && reopened.Settings.WidthMode == ReaderWidth.Custom
            && reopened.Settings.CustomWidthPercent == 65 && reopened.Settings.FontSize == 23
            && reopened.Settings.LineHeightPercent == 180 && reopened.Settings.WrapCode,
            "settings and measured custom width persist across reopen");

        var dense = reopened.Screens.All.FirstOrDefault(d => !d.IsPrimary && d.Scaling >= 2.9);
        if (dense is not null)
        {
            reopened.WindowState = WindowState.Normal;
            reopened.Position = new PixelPoint(dense.WorkingArea.X + 32, dense.WorkingArea.Y + 38);
            await Task.Delay(320);
            reopened.Width = 560;
            reopened.Height = 520;
            await Task.Delay(320);
            var narrow = Measure(reopened, "custom on narrow high-DPI window");
            Require(reopened.Screens.ScreenFromWindow(reopened) == dense && reopened.RenderScaling >= 2.9,
                "narrow real secondary at 300% scaling");
            Require(narrow.Width > Math.Min(315, narrow.View * .6) && narrow.Width <= narrow.View
                && ReaderScroll(reopened).Extent.Width < narrow.View + 1 && Images(reopened) == 1,
                "narrow high-DPI reader does not overflow; image stays available");
            var narrowTable = Named<ScrollViewer>(reopened, "MarkdownTable");
            Require(narrowTable.Extent.Width > narrowTable.Viewport.Width + 20 && Code(reopened).Bounds.Width <= narrow.Width + 1
                && Numbers(reopened).Length == 3, "wide table and wrapped code remain contained with correct line numbers at 300%");
            var narrowPrefs = reopened.ShowPreferences(activate: false);
            await Task.Delay(200);
            Require(narrowPrefs.IsVisible && narrowPrefs.GetVisualDescendants().OfType<ScrollViewer>().Any(),
                "settings can scroll on a smaller display");
            narrowPrefs.Close();
        }
        else Console.WriteLine("SKIP native 300% display: no matching secondary");
        reopened.Close();
    }

    static T Named<T>(Visual root, string name) where T : Control =>
        root.GetVisualDescendants().OfType<T>().Single(x => x.Name == name);

    static ScrollViewer ReaderScroll(ReaderWindow window) =>
        window.GetVisualDescendants().OfType<ScrollViewer>().First();

    static SelectableTextBlock Paragraph(ReaderWindow window) =>
        Named<StackPanel>(window, "ReaderColumn").GetVisualDescendants().OfType<SelectableTextBlock>()
            .First(x => x.Inlines?.Text?.StartsWith("Long paragraphs") == true);

    static SelectableTextBlock Code(ReaderWindow window) =>
        Named<StackPanel>(window, "ReaderColumn").GetVisualDescendants().OfType<SelectableTextBlock>()
            .First(x => x.Text?.StartsWith("xxxxxxxx") == true);

    static (double Width, double View) Measure(ReaderWindow window, string label)
    {
        var width = Named<StackPanel>(window, "ReaderColumn").Bounds.Width;
        var viewport = ReaderScroll(window).Viewport.Width;
        Console.WriteLine($"{label}: column={width:0.0} / viewport={viewport:0.0} DIP, " +
            $"{width * window.RenderScaling:0} / {viewport * window.RenderScaling:0} px, {width / viewport:P1}");
        return (width, viewport);
    }

    void RenderIcon()
    {
        var sizes = new[] { 16, 24, 32, 48, 64, 128, 256 };
        using var ico = new BinaryWriter(File.Create(Path.Combine(_out, "MarkRead.ico")));
        ico.Write((short)0); ico.Write((short)1); ico.Write((short)sizes.Length);
        using var png = new MemoryStream();
        foreach (var size in sizes)
        {
            var art = Palette.Mark(size);
            art.Measure(new Size(size, size)); art.Arrange(new Rect(0, 0, size, size));
            using var picture = new RenderTargetBitmap(new PixelSize(size, size));
            picture.Render(art);
            long start = png.Length;
            picture.Save(png, PngBitmapEncoderOptions.Default);
            ico.Write((byte)size); ico.Write((byte)size);
            ico.Write((short)0); ico.Write((short)1); ico.Write((short)32);
            ico.Write((int)(png.Length - start)); ico.Write((int)start + 6 + 16 * sizes.Length);
        }
        ico.Write(png.ToArray());
    }

    static int Images(ReaderWindow window) =>
        window.GetVisualDescendants().OfType<Image>().Count(i => i.Source is Bitmap);

    static async Task WaitFor(Func<bool> done, string check)
    {
        for (int i = 0; i < 80 && !done(); i++) await Task.Delay(80);
        Require(done(), check);
    }

    static void Require(bool ok, string check)
    {
        if (!ok) throw new InvalidOperationException("Failed: " + check);
        Console.WriteLine("PASS " + check);
    }

    void Snapshot(Window window, string name)
    {
        var root = (Control)window.Content!;
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)root.Bounds.Width, (int)root.Bounds.Height));
        bitmap.Render(root);
        bitmap.Save(Path.Combine(_out, name + ".png"), PngBitmapEncoderOptions.Default);
    }

    sealed class Fixture(Smoke owner) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith(".png"))
            {
                Interlocked.Increment(ref owner._images);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(owner._image)
                    { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } }
                });
            }
            Interlocked.Increment(ref owner._pages);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    <head><title>Записки о побережье</title>
                    <meta name="description" content="Три станции на берегу моря. Путевые заметки, карта маршрута и летнее расписание поездов."></head>
                    """, System.Text.Encoding.UTF8, "text/html")
            });
        }
    }
}
