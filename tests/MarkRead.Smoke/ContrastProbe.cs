using Avalonia.Media;
using Avalonia.Styling;
using MarkRead;
using MarkRead.Core;

internal static class ContrastProbe
{
    public static void Check(Action<bool, string> require)
    {
        double minimum = double.MaxValue;
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        foreach (var accent in Enum.GetValues<ReaderAccent>())
        {
            var p = Palette.For(theme, accent);
            foreach (var paper in new[] { p.Paper, p.Wash, p.Card, p.Panel })
            {
                minimum = Math.Min(minimum, Ratio(p.Accent, paper));
                minimum = Math.Min(minimum, Ratio(p.Ink, paper));
            }
            foreach (var state in new[] { p.Primary, p.PrimaryState(.09), p.PrimaryState(.17) })
                minimum = Math.Min(minimum, Ratio(p.OnPrimary, state));
        }
        require(minimum >= 4.5, $"links and buttons exceed 4.5:1 contrast in all ten palettes (minimum {minimum:F2}:1)");
    }

    static double Ratio(IBrush first, IBrush second)
    {
        var a = Luminance(((ISolidColorBrush)first).Color);
        var b = Luminance(((ISolidColorBrush)second).Color);
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
    }

    static double Luminance(Color color)
    {
        static double Linear(byte value)
        {
            double channel = value / 255.0;
            return channel <= .04045 ? channel / 12.92 : Math.Pow((channel + .055) / 1.055, 2.4);
        }
        return .2126 * Linear(color.R) + .7152 * Linear(color.G) + .0722 * Linear(color.B);
    }
}
