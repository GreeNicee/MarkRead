using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Controls.Shapes;
using Avalonia.Styling;
using MarkRead.Core;

namespace MarkRead;

internal sealed class Palette(bool dark, ReaderAccent accent)
{
    public static Palette For(ThemeVariant theme, ReaderAccent accent = ReaderAccent.Teal) =>
        new(theme == ThemeVariant.Dark, accent);

    // Independent roles for links, buttons and tinted surfaces keep contrast when a color changes.
    readonly record struct AccentTones(string Text, string Button, string Wash);
    static AccentTones AccentFor(ReaderAccent accent, bool dark) => (accent, dark) switch
    {
        (ReaderAccent.Blue, false) => new("#235AA4", "#275690", "#EAF1FD"),
        (ReaderAccent.Blue, true)  => new("#A4CAFF", "#A4CAFF", "#222F46"),
        (ReaderAccent.Plum, false) => new("#74418F", "#64387D", "#F2EBF6"),
        (ReaderAccent.Plum, true)  => new("#DDB1F3", "#DDB1F3", "#372940"),
        (ReaderAccent.Amber, false) => new("#875419", "#79480C", "#FAEFE3"),
        (ReaderAccent.Amber, true)  => new("#F2BE75", "#F2BE75", "#3B3023"),
        (ReaderAccent.Rose, false) => new("#91405C", "#853951", "#F9EBEF"),
        (ReaderAccent.Rose, true)  => new("#F3B1C6", "#F3B1C6", "#3D2B33"),
        (_, true)  => new("#86D4C1", "#86D4C1", "#223833"),
        (_, false) => new("#0A7064", "#116E61", "#E7F2ED")
    };

    public IBrush Paper { get; } = Brush.Parse(dark ? "#1B1E21" : "#FCFBF8");
    public IBrush Ink { get; } = Brush.Parse(dark ? "#E3E5E5" : "#30353A");
    public IBrush Title { get; } = Brush.Parse(dark ? "#F6F5EE" : "#1C2928");
    public IBrush Muted { get; } = Brush.Parse(dark ? "#A6B0B5" : "#626E70");
    public IBrush Accent { get; } = Brush.Parse(AccentFor(accent, dark).Text);
    public IBrush Wash { get; } = Brush.Parse(AccentFor(accent, dark).Wash);
    public ISolidColorBrush Primary { get; } = new SolidColorBrush(Color.Parse(AccentFor(accent, dark).Button));
    public IBrush OnPrimary { get; } = dark ? Brush.Parse("#172320") : Brushes.White;
    public IBrush Panel { get; } = Brush.Parse(dark ? "#24282D" : "#F2F1ED");
    public IBrush Line { get; } = Brush.Parse(dark ? "#393F42" : "#DFE1DC");
    public IBrush Card { get; } = Brush.Parse(dark ? "#292F31" : "#FFFFFF");
    public IBrush Code { get; } = Brush.Parse(dark ? "#E9B58D" : "#8A462C");
    public static FontFamily Mono { get; } = new("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace");

    public TextBlock Label(string text, double size = 14, IBrush? color = null) =>
        new() { Text = text, Foreground = color ?? Ink, FontSize = size, VerticalAlignment = VerticalAlignment.Center };

    internal IBrush PrimaryState(double amount)
    {
        byte Shift(byte channel) =>
            (byte)Math.Round(channel + ((dark ? 255 : 0) - channel) * amount);
        var c = Primary.Color;
        return new SolidColorBrush(Color.FromRgb(Shift(c.R), Shift(c.G), Shift(c.B)));
    }

    public void ColorPrimary(Button button)
    {
        button.Classes.Add("accent");
        button.Background = Primary;
        button.Foreground = OnPrimary;
        button.Resources["AccentButtonBackground"] = Primary;
        button.Resources["AccentButtonBackgroundPointerOver"] = PrimaryState(.09);
        button.Resources["AccentButtonBackgroundPressed"] = PrimaryState(.17);
        button.Resources["AccentButtonForeground"] = OnPrimary;
        button.Resources["AccentButtonForegroundPointerOver"] = OnPrimary;
        button.Resources["AccentButtonForegroundPressed"] = OnPrimary;
    }

    public Button Button(object label, string hint, Action action, bool primary = false)
    {
        var b = new Button
        {
            Content = label, FontSize = 14, Foreground = Ink,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(7),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, Cursor = new(Avalonia.Input.StandardCursorType.Hand),
            Padding = primary ? new Thickness(20, 12) : new Thickness(10, 7)
        };
        if (primary) ColorPrimary(b);
        ToolTip.SetTip(b, hint);
        Avalonia.Automation.AutomationProperties.SetName(b, hint);
        b.Click += (_, _) => action();
        return b;
    }

    public static Control Icon(string path, IBrush stroke, double size = 19) =>
        new Viewbox
        {
            Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center,
            Child = new Canvas
            {
                Width = 24, Height = 24,
                Children =
                {
                    new Avalonia.Controls.Shapes.Path
                    {
                        Data = Geometry.Parse(path), Stroke = stroke, StrokeThickness = 1.8,
                        StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round
                    }
                }
            }
        };

    public static Control Mark(double size) => new Viewbox
    {
        Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center,
        Child = new Canvas
        {
            Width = 80, Height = 80,
            Children =
            {
                new Rectangle { Width = 80, Height = 80, RadiusX = 21, RadiusY = 21, Fill = Brush.Parse("#126D60") },
                new Avalonia.Controls.Shapes.Path
                {
                    Data = Geometry.Parse("M22 18 L58 18 Q61 18 61 21 L61 59 Q61 62 58 62 L22 62 Q19 62 19 59 L19 21 Q19 18 22 18Z"),
                    Fill = Brush.Parse("#FFFDF3")
                },
                new Avalonia.Controls.Shapes.Path
                {
                    Data = Geometry.Parse("M27 33 H39 M27 42 H53 M27 51 H46"),
                    Stroke = Brush.Parse("#126D60"), StrokeThickness = 3.5, StrokeLineCap = PenLineCap.Round
                },
                new Avalonia.Controls.Shapes.Path
                {
                    Data = Geometry.Parse("M44 17 H55 V35 L49.5 31 L44 35 Z"),
                    Fill = Brush.Parse("#E79A52")
                }
            }
        }
    };
}
