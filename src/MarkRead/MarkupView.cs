using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Input.Platform;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MarkRead.Core;

namespace MarkRead;

internal sealed record Destination(string Address, string Label, string? Title = null);

internal sealed class MarkupView(ReaderWindow window, Palette palette, ReaderSettings initial, ImageSet images)
{
    readonly Dictionary<string, Control> _anchors = new(StringComparer.OrdinalIgnoreCase);
    public Control? Heading(string fragment) => _anchors.GetValueOrDefault(Uri.UnescapeDataString(fragment));

    readonly List<(TextBlock Text, double Scale, bool Heading)> _type = [];
    readonly List<(Run Run, double Scale)> _inlineCode = [];
    readonly List<(SelectableTextBlock Text, ScrollViewer Scroll, CodeGutter Gutter)> _code = [];
    ReaderSettings _format = initial;
    ReadingPage? _page;

    public Control Render(Document document)
    {
        var column = Blocks(document.Blocks);
        column.Name = "ReaderColumn";
        _page = new ReadingPage { Name = "ReaderPage", Child = column, ClipToBounds = true };
        _page.SetWidth(_format.WidthMode, _format.CustomWidthPercent);
        return _page;
    }

    public void ApplyAppearance(ReaderSettings next)
    {
        var previous = _format;
        _format = next;
        _page?.SetWidth(next.WidthMode, next.CustomWidthPercent);
        if (previous.FontSize != next.FontSize || previous.LineHeightPercent != next.LineHeightPercent)
        {
            foreach (var (text, scale, heading) in _type) SetType(text, scale, heading);
            foreach (var (run, scale) in _inlineCode) run.FontSize = next.FontSize * scale;
        }
        foreach (var (text, scroll, gutter) in _code)
        {
            if (previous.WrapCode != next.WrapCode) Wrap(text, scroll);
            if (previous.CodeLineNumbers != next.CodeLineNumbers) gutter.IsVisible = next.CodeLineNumbers;
            if (previous.FontSize != next.FontSize) gutter.InvalidateMeasure();
        }
    }

    void TrackType(TextBlock text, double scale = 1, bool heading = false)
    {
        _type.Add((text, scale, heading));
        SetType(text, scale, heading);
    }

    void SetType(TextBlock text, double scale, bool heading)
    {
        text.FontSize = _format.FontSize * scale;
        // Keep multi-line headings a little tighter than normal text.
        double multiplier = heading ? Math.Max(1.10, _format.LineHeightPercent / 100.0 - .27)
                                    : _format.LineHeightPercent / 100.0;
        text.LineHeight = text.FontSize * multiplier;
    }

    void Wrap(SelectableTextBlock text, ScrollViewer scroll)
    {
        text.TextWrapping = _format.WrapCode ? TextWrapping.Wrap : TextWrapping.NoWrap;
        scroll.HorizontalScrollBarVisibility = _format.WrapCode ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
    }

    StackPanel Blocks(ContainerBlock group, bool compact = false)
    {
        var stack = new StackPanel();
        foreach (var block in group)
        {
            switch (block)
            {
                case HeadingBlock h:
                    var (scale, upper, lower) = h.Level switch
                    {
                        1 => (2.05, 27, 16), 2 => (1.55, 24, 13), 3 => (1.27, 20, 10),
                        4 => (1.13, 16, 8), 5 => (1.02, 13, 7), _ => (.95, 10, 6)
                    };
                    var heading = Paragraph(h, scale, heading: true);
                    heading.Margin = new(0, stack.Children.Count == 0 ? 6 : upper, 0, lower);
                    if (h.GetAttributes().Id is { } anchor) _anchors[anchor] = heading;
                    stack.Children.Add(heading);
                    break;
                case ParagraphBlock paragraph:
                    var text = Paragraph(paragraph, 1);
                    text.Margin = new(0, 0, 0, compact ? 3 : 15);
                    stack.Children.Add(text);
                    break;
                case CodeBlock code:
                    stack.Children.Add(Code(code));
                    break;
                case QuoteBlock quote:
                    stack.Children.Add(new Border
                    {
                        Child = Blocks(quote, true), BorderBrush = palette.Accent, BorderThickness = new(3, 0, 0, 0),
                        Background = palette.Wash, CornerRadius = new(0, 7, 7, 0),
                        Padding = new(17, 13, 16, 10), Margin = new(0, 3, 0, 18)
                    });
                    break;
                case ListBlock list:
                    stack.Children.Add(List(list));
                    break;
                case Table table:
                    stack.Children.Add(MarkdownTable.Create(table, palette, (value, header, align) => Paragraph(value, .9, header, align)));
                    break;
                case ThematicBreakBlock:
                    stack.Children.Add(new Border { Background = palette.Line, Height = 1, Margin = new(0, 11, 0, 21) });
                    break;
                case ContainerBlock children:
                    stack.Children.Add(Blocks(children));
                    break;
            }
        }
        return stack;
    }

    Control List(ListBlock list)
    {
        var items = new StackPanel { Margin = new(0, 0, 0, 13) };
        if (!int.TryParse(list.OrderedStart, out var index)) index = 1;
        foreach (var item in list.OfType<ListItemBlock>())
        {
            var task = (item.FirstOrDefault() as ParagraphBlock)?.Inline?.FirstChild as TaskList;
            var mark = task is not null ? (task.Checked ? "☑" : "☐") : list.IsOrdered ? $"{index++}." : "•";
            var bullet = palette.Label(mark, color: palette.Accent);
            bullet.MinWidth = 25;
            TrackType(bullet);
            bullet.Margin = new(3, 0, 3, 0);
            bullet.VerticalAlignment = VerticalAlignment.Top;
            var row = new Grid { ColumnDefinitions = new("Auto,*") };
            var body = Blocks(item, !list.IsLoose);
            Grid.SetColumn(body, 1);
            row.Children.Add(bullet);
            row.Children.Add(body);
            items.Children.Add(row);
        }
        return items;
    }

    Control Code(CodeBlock block)
    {
        var source = block.Lines.ToString().TrimEnd('\r', '\n');
        var text = new SelectableTextBlock
        {
            Text = source, Foreground = palette.Ink, FontFamily = Palette.Mono,
            Margin = new(0, 3, 0, 8)
        };
        TrackType(text, .85);
        var scroll = Horizontal(text);
        Wrap(text, scroll);
        var gutter = new CodeGutter(text, source, palette.Muted) { IsVisible = _format.CodeLineNumbers };
        Grid.SetColumn(scroll, 1);
        var codeBody = new Grid { ColumnDefinitions = new("Auto,*"), Children = { gutter, scroll } };
        _code.Add((text, scroll, gutter));
        var label = palette.Label((block as FencedCodeBlock)?.Info ?? "", 12, palette.Muted);
        label.FontFamily = Palette.Mono;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        var copy = palette.Button("Копировать", "Скопировать код", async () =>
        {
            try
            {
                if (window.Clipboard is not { } clipboard) return;
                await clipboard.SetTextAsync(source);
                window.Notify("Код скопирован");
            }
            catch (Exception) { window.Notify("Буфер обмена недоступен"); }
        });
        copy.FontSize = 12;
        copy.Foreground = palette.Muted;
        Grid.SetColumn(copy, 1);
        return new Border
        {
            Background = palette.Panel, BorderBrush = palette.Line, BorderThickness = new(1),
            CornerRadius = new(9), Margin = new(0, 0, 0, 18), Padding = new(17, 5, 11, 8),
            Child = new StackPanel
            {
                Spacing = 3,
                Children =
                {
                    new Grid { ColumnDefinitions = new("*,Auto"), Children = { label, copy } },
                    new Border { Background = palette.Line, Height = 1 },
                    codeBody
                }
            }
        };
    }

    static ScrollViewer Horizontal(Control content) => new()
    {
        Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
    };

    readonly record struct Style(bool Bold, bool Italic = false, bool Strike = false, bool Code = false, Destination? Link = null);

    Control Paragraph(LeafBlock leaf, double scale, bool heading = false, TextAlignment align = TextAlignment.Left)
    {
        var stack = new StackPanel();
        SelectableTextBlock? line = null;
        List<(int Start, int End, Destination Link)> links = [];
        int length = 0;

        void Write(string content, Style style)
        {
            if (content.Length == 0) return;
            if (line is null)
            {
                line = new SelectableTextBlock
                {
                    TextWrapping = TextWrapping.Wrap, TextAlignment = align,
                    Foreground = heading
                        ? leaf is HeadingBlock { Level: 6 } ? palette.Muted : palette.Title
                        : palette.Ink,
                    Inlines = new InlineCollection()
                };
                TrackType(line, scale, heading);
                links = [];
                length = 0;
                stack.Children.Add(line);
            }

            var run = new Run(content)
            {
                FontWeight = style.Bold ? FontWeight.SemiBold : FontWeight.Normal,
                FontStyle = style.Italic ? FontStyle.Italic : FontStyle.Normal
            };
            if (style.Code)
            {
                run.Foreground = palette.Code;
                run.Background = palette.Panel;
                run.FontFamily = Palette.Mono;
                run.FontSize = _format.FontSize * scale * .89;
                _inlineCode.Add((run, scale * .89));
            }
            if (style.Link is { } destination)
            {
                run.TextDecorations = TextDecorations.Underline;
                run.Foreground = palette.Accent;
                if (links.Count == 0) BindLinks(line, links);
                links.Add((length, length + content.Length, destination));
            }
            else if (style.Strike) run.TextDecorations = TextDecorations.Strikethrough;
            line.Inlines!.Add(run);
            length += content.Length;
        }

        void Visit(ContainerInline? container, Style style)
        {
            if (container is null) return;
            foreach (var part in container)
            {
                switch (part)
                {
                    case LiteralInline literal:
                        Write(literal.Content.ToString(), style);
                        break;
                    case CodeInline code:
                        Write(code.Content, style with { Code = true });
                        break;
                    case EmphasisInline em:
                        Visit(em, em.DelimiterChar == '~' ? style with { Strike = true }
                            : em.DelimiterCount > 1 ? style with { Bold = true } : style with { Italic = true });
                        break;
                    case LinkInline { IsImage: true } image:
                        var picture = images.Create(image.Url ?? "", Plain(image), palette);
                        if (style.Link is { } link)
                        {
                            picture.Cursor = new(StandardCursorType.Hand);
                            picture.PointerReleased += (_, e) =>
                            {
                                if (e.InitialPressMouseButton == MouseButton.Left) window.Follow(link, picture);
                            };
                        }
                        line = null;
                        stack.Children.Add(picture);
                        break;
                    case LinkInline linkInline:
                        var destination = new Destination(linkInline.Url ?? "", Plain(linkInline), linkInline.Title);
                        Visit(linkInline, style with { Link = destination });
                        break;
                    case AutolinkInline auto:
                        Write(auto.Url, auto.IsEmail ? style : style with { Link = new(auto.Url, auto.Url) });
                        break;
                    case HtmlEntityInline entity:
                        Write(entity.Transcoded.ToString(), style);
                        break;
                    case LineBreakInline br:
                        Write(br.IsHard ? "\n" : " ", style);
                        break;
                    case ContainerInline nested:
                        Visit(nested, style);
                        break;
                }
            }
        }

        Visit(leaf.Inline, new(heading));
        return stack;
    }

    static string Plain(ContainerInline inline) =>
        string.Concat(inline.Descendants<LiteralInline>().Select(item => item.Content.ToString()));

    void BindLinks(SelectableTextBlock text, List<(int Start, int End, Destination Link)> links)
    {
        Destination? At(Point point)
        {
            var hit = text.TextLayout.HitTestPoint(point);
            if (!hit.IsInside) return null;
            int index = hit.CharacterHit.FirstCharacterIndex;
            return links.FirstOrDefault(l => index >= l.Start && index < l.End).Link;
        }

        Destination? press = null;
        var hand = new Cursor(StandardCursorType.Hand);
        text.PointerMoved += (_, args) =>
        {
            var link = At(args.GetPosition(text));
            text.Cursor = link is null ? Cursor.Default : hand;
            window.Hover(link, args.GetPosition(window));
        };
        text.PointerExited += (_, _) => window.HideCard();
        text.AddHandler(InputElement.PointerPressedEvent, (_, args) => press =
            args.GetCurrentPoint(text).Properties.IsLeftButtonPressed ? At(args.GetPosition(text)) : null,
            Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        text.AddHandler(InputElement.PointerReleasedEvent, (_, args) =>
        {
            if (press is not null && press == At(args.GetPosition(text)) && text.SelectionStart == text.SelectionEnd)
                window.Follow(press, text);
            press = null;
        }, Avalonia.Interactivity.RoutingStrategies.Bubble, true);
    }
}
