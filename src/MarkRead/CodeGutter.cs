using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace MarkRead;

internal sealed class CodeGutter : Control
{
    readonly SelectableTextBlock _code;
    readonly IBrush _ink;
    readonly int[] _starts;
    TextLayout? _painted;

    internal CodeGutter(SelectableTextBlock code, string source, IBrush ink)
    {
        Name = "CodeLineNumbers";
        IsHitTestVisible = false;
        _code = code;
        _ink = ink;
        var starts = new List<int> { 0 };
        for (int i = 0; i < source.Length; i++)
            if (source[i] == '\n') starts.Add(i + 1);
        _starts = starts.ToArray();

        // Resize/zoom/wrapping changes line positions without replacing the gutter.
        code.LayoutUpdated += (_, _) =>
        {
            if (IsVisible && !ReferenceEquals(_painted, code.TextLayout)) InvalidateVisual();
        };
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = Label(new string('0', _starts.Length.ToString(CultureInfo.InvariantCulture).Length)).Width;
        return new Size(Math.Ceiling(width) + 17, 0);
    }

    FormattedText Label(string text) => new(text, CultureInfo.InvariantCulture,
        FlowDirection.LeftToRight, new Typeface(_code.FontFamily), _code.FontSize, _ink);

    // Iterate once over Avalonia's visual lines. Only physical source-line starts get a mark.
    internal IEnumerable<(int Number, double Baseline)> Marks()
    {
        double top = _code.Margin.Top + _code.Padding.Top;
        int index = 0;
        foreach (var line in _code.TextLayout.TextLines)
        {
            if (index >= _starts.Length) yield break;
            if (line.FirstTextSourceIndex == _starts[index])
                yield return (++index, top + line.Baseline);
            top += line.Height;
        }
    }

    public override void Render(DrawingContext context)
    {
        _painted = _code.TextLayout;
        foreach (var (number, baseline) in Marks())
        {
            var label = Label(number.ToString(CultureInfo.InvariantCulture));
            context.DrawText(label, new Point(Bounds.Width - 12 - label.Width, baseline - label.Baseline));
        }
    }
}
