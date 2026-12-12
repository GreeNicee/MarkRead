namespace MarkRead.Core;

public static class ReadingWidth
{
    // The old layout was 806 DIP including two 32 DIP margins.
    public const double ComfortableColumn = 742;
    public const double WideFraction = .8;
    public const double MinimumCustomColumn = 360;

    public static double Column(double viewport, ReaderWidth width, int customPercent)
    {
        if (!double.IsFinite(viewport)) return ComfortableColumn;
        if (viewport <= 0) return 0;
        var gutter = Math.Min(viewport / 2, Math.Clamp(viewport * .03, 12, 32));
        var usable = viewport - 2 * gutter;
        var target = width switch
        {
            ReaderWidth.Wide => Math.Max(ComfortableColumn, usable * WideFraction),
            ReaderWidth.Full => usable,
            ReaderWidth.Custom => Math.Max(MinimumCustomColumn, usable * Math.Clamp(customPercent, 30, 100) / 100),
            _ => ComfortableColumn
        };
        return Math.Min(target, usable);
    }
}
