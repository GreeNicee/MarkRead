using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace MarkRead;

internal static class MarkdownTable
{
    const double MinColumn = 104;
    const double MaxNaturalColumn = 340;

    public static Control Create(Table table, Palette palette, Func<LeafBlock, bool, TextAlignment, Control> paragraph)
    {
        int count = table.ColumnDefinitions.Count;
        if (count is 0 or > 128)
            return palette.Label("Не удалось показать таблицу: недопустимое число столбцов.", 14, palette.Muted);

        var grid = new Grid();
        var rows = table.OfType<TableRow>().ToArray();
        for (int c = 0; c < count; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(MinColumn)));

        for (int r = 0; r < rows.Length; r++)
        {
            var row = rows[r];
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var cells = row.OfType<TableCell>().Take(count).ToArray();
            for (int c = 0; c < count; c++)
            {
                var alignment = table.ColumnDefinitions[c].Alignment switch
                {
                    TableColumnAlign.Center => TextAlignment.Center,
                    TableColumnAlign.Right => TextAlignment.Right,
                    _ => TextAlignment.Left
                };
                var cell = new Border
                {
                    Padding = new(14, 8),
                    Background = row.IsHeader ? palette.Panel : palette.Paper,
                    BorderBrush = palette.Line,
                    BorderThickness = new(0, 0, c + 1 == count ? 0 : 1,
                        r + 1 == rows.Length ? 0 : 1),
                    Child = c < cells.Length && cells[c].FirstOrDefault() is LeafBlock value
                        ? paragraph(value, row.IsHeader, alignment) : null
                };
                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, c);
                grid.Children.Add(cell);
            }
        }

        return new TableViewport(grid)
        {
            Margin = new(0, 2, 0, 18),
            Child = new ScrollViewer
            {
                Name = "MarkdownTable",
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = new Border
                {
                    Child = grid, BorderBrush = palette.Line, BorderThickness = new(1),
                    CornerRadius = new(7), ClipToBounds = true
                }
            }
        };
    }

    // The outer decorator sees the bounded document width before ScrollViewer measures
    // its content with infinite width. Only the inner scroll viewer receives the overflow.
    sealed class TableViewport(Grid grid) : Decorator
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            var natural = new double[grid.ColumnDefinitions.Count];
            Array.Fill(natural, MinColumn);
            var probe = new Size(MaxNaturalColumn, double.PositiveInfinity);
            foreach (var cell in grid.Children)
            {
                cell.Measure(probe);
                int column = Grid.GetColumn(cell);
                natural[column] = Math.Max(natural[column], Math.Min(MaxNaturalColumn, cell.DesiredSize.Width));
            }

            // GFM has no explicit widths; Markdig can infer relative Width values from
            // separator dash counts, which are alignment syntax rather than user sizes.
            var extra = double.IsFinite(availableSize.Width)
                ? Math.Max(0, availableSize.Width - 2 - natural.Sum()) / natural.Length : 0;
            for (int c = 0; c < natural.Length; c++)
            {
                var width = new GridLength(natural[c] + extra);
                if (grid.ColumnDefinitions[c].Width != width) grid.ColumnDefinitions[c].Width = width;
            }
            return base.MeasureOverride(availableSize);
        }
    }
}
