using Avalonia;
using Avalonia.Controls;
using MarkRead.Core;

namespace MarkRead;

internal sealed class ReadingPage : Decorator
{
    const double Top = 29;
    const double Bottom = 84;
    ReaderWidth _mode;
    int _percent;

    public void SetWidth(ReaderWidth mode, int percent)
    {
        if (_mode == mode && _percent == percent) return;
        _mode = mode;
        _percent = percent;
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = ReadingWidth.Column(availableSize.Width, _mode, _percent);
        Child?.Measure(new Size(width, Math.Max(0, availableSize.Height - Top - Bottom)));
        return new Size(double.IsFinite(availableSize.Width) ? availableSize.Width : width,
            (Child?.DesiredSize.Height ?? 0) + Top + Bottom);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var width = ReadingWidth.Column(finalSize.Width, _mode, _percent);
        Child?.Arrange(new Rect(Math.Max(0, (finalSize.Width - width) / 2), Top,
            width, Math.Max(0, finalSize.Height - Top - Bottom)));
        return finalSize;
    }
}
