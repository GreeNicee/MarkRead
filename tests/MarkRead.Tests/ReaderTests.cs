using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MarkRead.Core;
using Xunit;

namespace MarkRead.Tests;

public class ReaderTests : IDisposable
{
    readonly string _folder = Directory.CreateDirectory(Path.Combine(
        AppContext.BaseDirectory, "sandbox", Guid.NewGuid().ToString("N"))).FullName;
    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task ParsesMarkdownAndGfmAsData()
    {
        var path = Path.Combine(_folder, "Пример.MD");
        await File.WriteAllTextAsync(path, """
            # Глава

            > Текст **жирный** и ~~старый~~.

            - [x] Список
            - [ ] [Глава](#глава)

            | a | b |
            |---|---|
            | 0 | 1 |

            ~~~cs
            var number = 1;
            ~~~

            ![Схема](./image.png)
            <b>Только текст</b>
            """, TestContext.Current.CancellationToken);
        var doc = (await Document.ReadAsync(path, TestContext.Current.CancellationToken)).Blocks;
        Assert.Equal("глава", doc.Descendants<HeadingBlock>().Single().GetAttributes().Id);
        Assert.Single(doc.Descendants<QuoteBlock>());
        Assert.Contains(doc.Descendants<EmphasisInline>(), item => item.DelimiterChar == '~');
        Assert.Equal(2, doc.Descendants<TaskList>().Count());
        Assert.Single(doc.Descendants<Table>());
        Assert.Single(doc.Descendants<FencedCodeBlock>());
        Assert.Contains(doc.Descendants<LinkInline>(), l => l.IsImage && l.Url == "./image.png");
        Assert.Empty(doc.Descendants<HtmlBlock>());
        Assert.Empty(doc.Descendants<HtmlInline>());
    }

    [Fact]
    public async Task ReadsOnlyRelativeLocalFilesBelowDocument()
    {
        var doc = Document.Parse("", Path.Combine(_folder, "paper.md"));
        var image = Path.Combine(_folder, "my image.png");
        var note = Path.Combine(_folder, "note.md");
        File.WriteAllBytes(image, [1, 2, 3]);
        File.WriteAllText(note, "# text");
        Assert.Equal(image, doc.ResolveLocal("./my%20image.png", true));
        Assert.Equal(note, doc.ResolveLocal("note.md#text", false));
        Assert.Null(doc.ResolveLocal("./my%20image.png", false));
        Assert.Null(doc.ResolveLocal(image, true));
        Assert.Null(doc.ResolveLocal("../note.md", false));
        Assert.Null(doc.ResolveLocal("file:///note.md", false));
        Assert.Null(doc.ResolveLocal("//private/share", true));
        await Assert.ThrowsAsync<InvalidDataException>(() => Document.ReadBytesAsync(image, 2, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void SettingsAreLocalAndPermissionDoesNotPersist()
    {
        var path = Path.Combine(_folder, "settings.json");
        var prefs = new SettingsStore(path);
        Assert.Equal(NetworkMode.Automatic, prefs.Read().Network);
        var changed = new ReaderSettings(ReaderTheme.Dark, NetworkMode.Ask, 21);
        Assert.True(prefs.Save(changed));
        Assert.Equal(changed, prefs.Read());
        Assert.False(prefs.Read().CanFetch(false));
        Assert.True(changed.CanFetch(true));
        Assert.False((changed with { Network = NetworkMode.Offline }).CanFetch(true));
        File.WriteAllText(path, "{");
        Assert.False(prefs.Read().CanFetch(true));
    }

    static readonly Display Primary = new("A", 0, 0, 1920, 1000, 1, true);
    static readonly Display Secondary = new("B", -2560, -180, 2560, 1380, 1.5, false);

    [Fact]
    public void PlacementRestoresPhysicalOriginAndLogicalSize()
    {
        var saved = Placement.Capture(Secondary, -2200, -30, 850, 710, true);
        var restored = Placement.Restore(saved, [Primary, Secondary]);
        Assert.Equal(new Placement(-2200, -30, 850, 710, true), restored);
        var moved = Secondary with { Scale = 1, X = 1920, Y = 0 };
        Assert.Equal(new Placement(2160, 100, 850, 710, true), Placement.Restore(saved, [Primary, moved]));
    }

    [Fact]
    public void DisconnectedOrReducedScreenKeepsTitleBarAndClientVisible()
    {
        var saved = Placement.Capture(Secondary, -560, -1500, 1600, 1300, false);
        var small = Primary with { Width = 1280, Height = 720, Scale = 1.25 };
        var restored = Placement.Restore(saved, [small]);
        Assert.True(restored.X >= 0 && restored.Y >= 0);
        Assert.True(restored.Width * small.Scale + restored.X <= small.Width);
        Assert.True(restored.Height * small.Scale + restored.Y <= small.Height);
        var duplicate = Secondary with { Name = Primary.Name };
        var sameName = Placement.Capture(duplicate, -2400, -100, 840, 620, false);
        Assert.Equal(-2400, Placement.Restore(sameName, [Primary, duplicate]).X);
    }
}
